using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GGFramework.GGNetwork.Transport;

namespace GGFramework.GGUser.Auth
{
    /// <summary>Game-server HTTP adapter built on the GGNetwork raw client.</summary>
    public sealed class GGNetworkGameServerTransport : IGameServerTransport, IDisposable
    {
        private readonly RawHttpClient client;
        private readonly int timeoutSeconds;

        // Construct on Unity's main thread. Dispose after the last session using this adapter.
        public GGNetworkGameServerTransport(int timeoutSeconds = 10)
        {
            if (timeoutSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
            this.timeoutSeconds = timeoutSeconds;
            client = new RawHttpClient();
        }

        public async Task<GameServerHttpResponse> PostAsync(Uri uri, string json, string bearerToken,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var headers = new Dictionary<string, string> { ["Content-Type"] = "application/json; charset=utf-8" };
            if (bearerToken != null) headers["Authorization"] = "Bearer " + bearerToken;

            using var exchange = client.Create(new RawHttpRequest(uri.AbsoluteUri, "POST",
                Encoding.UTF8.GetBytes(json), headers, timeoutSeconds, redirectLimit: 0));
            var reply = await exchange.SendAsync(cancellationToken).ConfigureAwait(false);
            if (reply.StatusCode <= 0)
                throw new IOException("No HTTP response was received from the game server.");
            return new GameServerHttpResponse((int)reply.StatusCode, reply.Text);
        }

        public void Dispose() => client.Dispose();
    }
}
