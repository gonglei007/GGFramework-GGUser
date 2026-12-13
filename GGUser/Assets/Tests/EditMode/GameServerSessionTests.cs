using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GGFramework.GGUser.Auth;
using NUnit.Framework;
using SimpleJson;

namespace GGFramework.GGUser.Tests
{
    public sealed class GameServerSessionTests
    {
        private sealed class Transport : IGameServerTransport
        {
            public readonly Queue<Func<Task<GameServerHttpResponse>>> Replies = new Queue<Func<Task<GameServerHttpResponse>>>();
            public readonly List<(string path, string body, string bearer)> Requests =
                new List<(string path, string body, string bearer)>();

            public Task<GameServerHttpResponse> PostAsync(Uri uri, string json, string bearerToken, CancellationToken token)
            {
                Func<Task<GameServerHttpResponse>> reply;
                lock (Requests)
                {
                    Requests.Add((uri.AbsolutePath, json, bearerToken));
                    reply = Replies.Dequeue();
                }
                return reply();
            }

            public void Reply(int status, string body = "{}") =>
                Replies.Enqueue(() => Task.FromResult(new GameServerHttpResponse(status, body)));
        }

        private static LoginResult Ticket() => new LoginResult
        {
            success = true, channel = "demo", channelUid = "local", channelToken = "local-ticket"
        };

        private static string Tokens(string access, string refresh, string uid = "player") => new JsonObject
        {
            ["platformUid"] = uid, ["platformToken"] = access, ["refreshToken"] = refresh
        }.ToString();

        private static GameServerSession Session(Transport transport) =>
            new GameServerSession(new Uri("http://127.0.0.1:5600/"), transport);

        [Test]
        public async Task UnauthorizedRequestRefreshesOnceAndRetriesWithRotatedToken()
        {
            var transport = new Transport();
            using var session = Session(transport);
            transport.Reply(200, Tokens("old-access", "old-refresh"));
            Assert.That(await session.LoginAsync(Ticket()), Is.True);
            transport.Reply(401);
            transport.Reply(200, Tokens("new-access", "new-refresh"));
            transport.Reply(200, "{\"coins\":128}");
            var response = await session.PostAuthorizedAsync("/profile", "{\"detail\":true}");
            Assert.That(response.Body, Is.EqualTo("{\"coins\":128}"));
            Assert.That(transport.Requests[0].path, Is.EqualTo("/ggaccount/token"));
            Assert.That(transport.Requests[0].body, Does.Contain("local-ticket"));
            Assert.That(transport.Requests[1].bearer, Is.EqualTo("old-access"));
            Assert.That(transport.Requests[2].path, Is.EqualTo("/ggaccount/refresh"));
            Assert.That(transport.Requests[2].body, Does.Contain("old-refresh"));
            Assert.That(transport.Requests[2].bearer, Is.Null);
            Assert.That(transport.Requests[3], Is.EqualTo(("/profile", "{\"detail\":true}", "new-access")));
            Assert.That(session.UserId, Is.EqualTo("player"));
        }

        [TestCase(401, "{}")]
        [TestCase(200, "{\"platformUid\":\"other\",\"platformToken\":\"a\",\"refreshToken\":\"b\"}")]
        [TestCase(200, "{\"platformUid\":\"player\"}")]
        [TestCase(200, "{\"platformUid\":123,\"platformToken\":\"token\",\"refreshToken\":\"refresh\"}")]
        [TestCase(200, "{malformed")]
        public async Task FailedRefreshClearsCredentialsAndAllowsFreshLogin(int status, string body)
        {
            var transport = new Transport();
            using var session = Session(transport);
            transport.Reply(200, Tokens("old", "first"));
            await session.LoginAsync(Ticket());
            transport.Reply(401);
            transport.Reply(status, body);
            Assert.That((await session.PostAuthorizedAsync("/profile", "{}")).StatusCode, Is.EqualTo(401));
            Assert.That(session.State, Is.EqualTo(GameServerSessionState.ReauthenticationRequired));
            Assert.That(session.UserId, Is.Null);
            Assert.That(transport.Requests, Has.Count.EqualTo(3));
            Assert.ThrowsAsync<InvalidOperationException>(async () => await session.PostAuthorizedAsync("/profile", "{}"));
            transport.Reply(200, Tokens("fresh", "second"));
            Assert.That(await session.LoginAsync(Ticket()), Is.True);
            transport.Reply(204);
            Assert.That(await session.LogoutAsync(), Is.True);
            Assert.That(transport.Requests[4].body, Does.Contain("second"));
            Assert.That(session.State, Is.EqualTo(GameServerSessionState.SignedOut));
        }

        [TestCase("other", 401)]
        [TestCase("player", 401)]
        [TestCase("other", 200)]
        [TestCase("player", 200)]
        public async Task FreshLoginInvalidatesEarlierRequestsEvenForSamePlayer(string nextPlayer, int lateStatus)
        {
            var transport = new Transport();
            using var session = Session(transport);
            transport.Reply(200, Tokens("old", "first"));
            await session.LoginAsync(Ticket());
            var held = new TaskCompletionSource<GameServerHttpResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
            transport.Replies.Enqueue(() => held.Task);
            var pending = session.PostAuthorizedAsync("/claim", "{}");
            transport.Reply(401);
            transport.Reply(401);
            Assert.That((await session.PostAuthorizedAsync("/profile", "{}")).StatusCode, Is.EqualTo(401));
            Assert.That(session.State, Is.EqualTo(GameServerSessionState.ReauthenticationRequired));

            transport.Reply(200, Tokens("new", "second", nextPlayer));
            Assert.That(await session.LoginAsync(Ticket()), Is.True);
            transport.Reply(200);
            held.SetResult(new GameServerHttpResponse(lateStatus, "{}"));
            try { await pending; Assert.Fail("The previous login returned a business result."); }
            catch (OperationCanceledException) { }
            Assert.That(transport.Requests.FindAll(r => r.path == "/claim"), Has.Count.EqualTo(1));
            Assert.That(session.UserId, Is.EqualTo(nextPlayer));
            Assert.That((await session.PostAuthorizedAsync("/profile", "{}")).IsSuccess, Is.True);
            Assert.That(transport.Requests[5].bearer, Is.EqualTo("new"));
        }

        [Test]
        public async Task RejectedRetryDoesNotRefreshAgain()
        {
            var transport = new Transport();
            using var session = Session(transport);
            transport.Reply(200, Tokens("old", "first"));
            await session.LoginAsync(Ticket());
            transport.Reply(401);
            transport.Reply(200, Tokens("fresh", "second"));
            transport.Reply(401);
            Assert.That((await session.PostAuthorizedAsync("/profile", "{}")).StatusCode, Is.EqualTo(401));
            Assert.That(transport.Requests, Has.Count.EqualTo(4));
            Assert.That(session.State, Is.EqualTo(GameServerSessionState.ReauthenticationRequired));
        }

        [Test]
        public async Task ConcurrentProtectedRequestsReuseTheRefresh()
        {
            var transport = new Transport();
            using var session = Session(transport);
            transport.Reply(200, Tokens("old", "first"));
            await session.LoginAsync(Ticket());
            var refresh = new TaskCompletionSource<GameServerHttpResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
            transport.Reply(401);
            transport.Replies.Enqueue(() => refresh.Task);
            transport.Reply(401);
            transport.Reply(200);
            transport.Reply(200);
            var first = session.PostAuthorizedAsync("/one", "{}");
            var second = session.PostAuthorizedAsync("/two", "{}");
            Assert.That(transport.Requests, Has.Count.EqualTo(4));
            Assert.That(transport.Requests[3], Is.EqualTo(("/two", "{}", "old")));
            refresh.SetResult(new GameServerHttpResponse(200, Tokens("new", "next")));
            var replies = await Task.WhenAll(first, second);
            Assert.That(replies[0].IsSuccess && replies[1].IsSuccess, Is.True);
            Assert.That(transport.Requests.FindAll(request => request.path == "/ggaccount/refresh"), Has.Count.EqualTo(1));
            CollectionAssert.AreEquivalent(new[] { ("/one", "{}", "new"), ("/two", "{}", "new") },
                transport.Requests.GetRange(4, 2));
        }

        [Test]
        public async Task LogoutClearsStateBeforeCompletionAndIgnoresLateRefresh()
        {
            var transport = new Transport();
            using var session = Session(transport);
            transport.Reply(200, Tokens("old", "first"));
            await session.LoginAsync(Ticket());
            var refresh = new TaskCompletionSource<GameServerHttpResponse>();
            transport.Reply(401);
            transport.Replies.Enqueue(() => refresh.Task);
            transport.Reply(503);
            var pending = session.PostAuthorizedAsync("/profile", "{}");
            var logout = session.LogoutAsync();
            Assert.That(session.State, Is.EqualTo(GameServerSessionState.SignedOut));
            Assert.That(session.UserId, Is.Null);
            Assert.That(await logout, Is.False, "Logout completes while the previous refresh response is still held.");
            refresh.SetResult(new GameServerHttpResponse(200, Tokens("late", "late-refresh")));
            try { await pending; Assert.Fail("A late success restored an invalidated session."); }
            catch (OperationCanceledException) { }
            Assert.That(transport.Requests[3].path, Is.EqualTo("/ggaccount/logout"));
            Assert.That(session.State, Is.EqualTo(GameServerSessionState.SignedOut));
        }

        [Test]
        public void RefusesCrossOriginRoutesBeforeCallingTheTransport()
        {
            var transport = new Transport();
            using var session = Session(transport);
            Assert.Throws<ArgumentException>(() => session.PostAuthorizedAsync("//other.invalid/path", "{}"));
            Assert.Throws<ArgumentException>(() => session.PostAuthorizedAsync("https://other.invalid/path", "{}"));
            Assert.Throws<ArgumentException>(() => session.PostAuthorizedAsync("/ggaccount/refresh", "{}"));
            Assert.That(transport.Requests, Is.Empty);
        }
    }
}
