using System;
using System.Threading;
using System.Threading.Tasks;
using GGFramework.GGClient.Startup;
using GGFramework.GGUser.Auth;

namespace GGFramework.GGUser.Startup
{
    /// <summary>Creates an optional authentication stage from host-supplied tickets and sessions.</summary>
    public static class GameServerStartup
    {
        /// <summary>
        /// Create a fresh session for each attempt. The stage owns it until the successful handoff.
        /// The host stores the authenticated session with its current request and claims the handoff after startup.
        /// </summary>
        public static StartupStage CreateStage(Func<CancellationToken, Task<LoginResult>> getTicket,
            Func<StartupContext, GameServerSession> createSession, Action<GameServerSession> receiveSession,
            string name = "Authenticate game server")
        {
            if (getTicket == null) throw new ArgumentNullException(nameof(getTicket));
            if (createSession == null) throw new ArgumentNullException(nameof(createSession));
            if (receiveSession == null) throw new ArgumentNullException(nameof(receiveSession));

            return new StartupStage(name, async context =>
            {
                var ticket = await getTicket(context.CancellationToken);
                if (!context.IsCurrent) return;

                var session = createSession(context) ?? throw new InvalidOperationException("No game-server session was created.");
                if (!context.TryOwn(session, transferOnSuccess: true)) return;

                bool signedIn = await session.LoginAsync(ticket, context.CancellationToken);
                if (!context.IsCurrent) return;
                if (!signedIn) throw new InvalidOperationException("The game server rejected startup authentication.");
                receiveSession(session);
            });
        }
    }
}
