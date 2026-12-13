using System;
using System.Threading;
using System.Threading.Tasks;
using GGFramework.GGClient.Startup;
using GGFramework.GGUser;
using GGFramework.GGUser.Auth;
using GGFramework.GGUser.Startup;
using NUnit.Framework;

public class GameServerStartupTests
{
    private static readonly Uri Server = new("https://startup.example/");
    private static readonly GameServerHttpResponse Accepted = new(200,
        "{\"platformUid\":\"player\",\"platformToken\":\"access\",\"refreshToken\":\"refresh\"}");

    private sealed class FixtureTransport : IGameServerTransport
    {
        public Func<Task<GameServerHttpResponse>> Login = () => Task.FromResult(Accepted);

        public Task<GameServerHttpResponse> PostAsync(Uri uri, string json, string bearerToken, CancellationToken token) =>
            uri.AbsolutePath == "/ggaccount/token" ? Login() :
                Task.FromResult(new GameServerHttpResponse(bearerToken == "access" ? 200 : 401, "{}"));
    }

    private static Task<LoginResult> Ticket(CancellationToken _) => Task.FromResult(new LoginResult
    {
        success = true, channel = "fixture", channelUid = "local-user", channelToken = "ticket"
    });

    [Test]
    public async Task SuccessfulHandoffKeepsSessionUsableUntilOwnerDisposesIt()
    {
        GameServerSession received = null;
        using var flow = new StartupFlow(new[] { GameServerStartup.CreateStage(Ticket,
            _ => new GameServerSession(Server, new FixtureTransport()), session => received = session) });
        var status = await flow.RunAsync();
        Assert.That(status.State, Is.EqualTo(StartupState.Succeeded));
        Assert.That(flow.TryTakeHandoff(status, out var handoff), Is.True);
        using (handoff)
        {
            flow.Dispose();
            Assert.That(received.UserId, Is.EqualTo("player"));
            Assert.That((await received.PostAuthorizedAsync("/profile", "{}")).IsSuccess, Is.True);
        }
        Assert.That(received.State, Is.EqualTo(GameServerSessionState.SignedOut));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task RejectedLoginOrLaterFailureClearsTheAttempt(bool rejectLogin)
    {
        var transport = new FixtureTransport();
        if (rejectLogin) transport.Login = () => Task.FromResult(new GameServerHttpResponse(401, "{}"));
        GameServerSession created = null;
        GameServerSession received = null;
        using var flow = new StartupFlow(new[]
        {
            GameServerStartup.CreateStage(Ticket, _ => created = new GameServerSession(Server, transport),
                session => received = session),
            new StartupStage("Initialize", _ => Task.FromException(new InvalidOperationException("Initialization failed")))
        });
        var status = await flow.RunAsync();
        Assert.That(status.State, Is.EqualTo(StartupState.Failed));
        Assert.That(status.Stage, Is.EqualTo(rejectLogin ? "Authenticate game server" : "Initialize"));
        Assert.That(flow.TryTakeHandoff(status, out _), Is.False);
        Assert.That(created.State, Is.EqualTo(GameServerSessionState.SignedOut));
        Assert.That(created.UserId, Is.Null);
        if (rejectLogin) Assert.That(received, Is.Null);
        else Assert.That(received, Is.SameAs(created));
    }

    [Test]
    public async Task CancelledTicketProviderCannotCreateASessionLate()
    {
        var held = new TaskCompletionSource<LoginResult>();
        int created = 0;
        using var flow = new StartupFlow(new[] { GameServerStartup.CreateStage(_ => held.Task,
            _ => { created++; return new GameServerSession(Server, new FixtureTransport()); }, _ => { }) });
        var attempt = flow.RunAsync();
        flow.Cancel();
        held.SetResult(await Ticket(default));
        Assert.That((await attempt).State, Is.EqualTo(StartupState.Cancelled));
        Assert.That(created, Is.Zero);
    }

    [Test]
    public async Task LateLoginSuccessAfterCancelCannotPublishIntoRetry()
    {
        var held = new TaskCompletionSource<GameServerHttpResponse>();
        GameServerSession old = null;
        GameServerSession received = null;
        int launches = 0;
        using var flow = new StartupFlow(new[] { GameServerStartup.CreateStage(Ticket, _ =>
        {
            if (++launches == 1)
                return old = new GameServerSession(Server, new FixtureTransport { Login = () => held.Task });
            return new GameServerSession(Server, new FixtureTransport());
        }, session => received = session) });

        var attempt = flow.RunAsync();
        flow.Cancel();
        var retry = await flow.RunAsync();
        held.SetResult(Accepted);
        Assert.That((await attempt).State, Is.EqualTo(StartupState.Cancelled));
        Assert.That(old.State, Is.EqualTo(GameServerSessionState.SignedOut));
        Assert.That(old.UserId, Is.Null);
        Assert.That(received, Is.Not.SameAs(old));
        Assert.That(received.State, Is.EqualTo(GameServerSessionState.SignedIn));
        Assert.That(flow.TryTakeHandoff(retry, out var handoff), Is.True);
        handoff.Dispose();
    }
}
