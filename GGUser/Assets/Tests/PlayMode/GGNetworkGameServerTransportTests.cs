using System;
using System.Collections;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GGFramework.GGUser.Auth;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GGFramework.GGUser.Tests
{
    public sealed class GGNetworkGameServerTransportTests
    {
        [UnityTest]
        public IEnumerator LoopbackPreserves401RotatesBearerAndRevokesSession()
        {
            using var fixture = new Fixture();
            using var transport = new GGNetworkGameServerTransport();
            using var session = new GameServerSession(fixture.Address, transport);
            var login = session.LoginAsync(new LoginResult
            {
                success = true, channel = "demo", channelUid = "player", channelToken = "ticket"
            });
            yield return Complete(login);
            Assert.That(login.Result, Is.True);
            var profile = session.PostAuthorizedAsync("/profile", "{}");
            yield return Complete(profile);
            Assert.That(profile.Result.StatusCode, Is.EqualTo(200));
            Assert.That(profile.Result.Body, Is.EqualTo("{\"ok\":true}"));
            var logout = session.LogoutAsync();
            yield return Complete(logout);
            Assert.That(logout.Result, Is.True);
            Assert.That(session.State, Is.EqualTo(GameServerSessionState.SignedOut));
            Assert.That(fixture.Requests.ToArray(), Is.EqualTo(new[]
            {
                "POST /ggaccount/token HTTP/1.1|",
                "POST /profile HTTP/1.1|Bearer old",
                "POST /ggaccount/refresh HTTP/1.1|",
                "POST /profile HTTP/1.1|Bearer new",
                "POST /ggaccount/logout HTTP/1.1|"
            }));
        }

        private static IEnumerator Complete(Task task)
        {
            float deadline = Time.realtimeSinceStartup + 12f;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(task.IsCompleted, Is.True, "Loopback request timed out.");
            task.GetAwaiter().GetResult();
        }

        private sealed class Fixture : IDisposable
        {
            private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            private readonly Thread worker;
            internal readonly ConcurrentQueue<string> Requests = new ConcurrentQueue<string>();
            internal Uri Address { get; }

            internal Fixture()
            {
                listener.Start();
                Address = new Uri("http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port);
                worker = new Thread(Run) { IsBackground = true };
                worker.Start();
            }

            private void Run()
            {
                try
                {
                    for (int i = 0; i < 5; i++)
                    {
                        using var peer = listener.AcceptTcpClient();
                        peer.ReceiveTimeout = 2000;
                        using var stream = peer.GetStream();
                        using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true);
                        string route = reader.ReadLine();
                        string authorization = "";
                        int length = 0;
                        string line;
                        while (!string.IsNullOrEmpty(line = reader.ReadLine()))
                        {
                            if (line.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase))
                                authorization = line.Substring(14).Trim();
                            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                                int.TryParse(line.Substring(15).Trim(), out length);
                        }
                        var payload = new char[length];
                        reader.ReadBlock(payload, 0, length);
                        Requests.Enqueue(route + "|" + authorization);
                        string status = i == 1 ? "401 Unauthorized" : "200 OK";
                        string json = i == 0 ? Tokens("old", "first") : i == 2 ? Tokens("new", "second") : "{\"ok\":true}";
                        var bytes = Encoding.UTF8.GetBytes(json);
                        var header = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: application/json\r\nContent-Length: " +
                            bytes.Length + "\r\nConnection: close\r\n\r\n");
                        stream.Write(header, 0, header.Length);
                        stream.Write(bytes, 0, bytes.Length);
                    }
                }
                catch (Exception error) when (error is SocketException || error is IOException || error is ObjectDisposedException) { }
            }

            private static string Tokens(string access, string refresh) =>
                "{\"platformUid\":\"player\",\"platformToken\":\"" + access + "\",\"refreshToken\":\"" + refresh + "\"}";

            public void Dispose()
            {
                listener.Stop();
                worker.Join(2500);
            }
        }
    }
}
