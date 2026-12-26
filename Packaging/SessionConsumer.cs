using System;
using GGFramework.GGUser.Channels;
using GGFramework.GGUser.Hosting;

// This binary must not be rebuilt between the legacy and split installations.
public sealed class SessionConsumer : IChannelSdk
{
    private int logins;
    public void Initialize(Action<bool, string> done) => done(true, null);
    public void Login(Action<ChannelIdentity, string> done) =>
        done(new ChannelIdentity(++logins == 1 ? "alice" : "bob"), null);
    public void Logout(Action<bool, string> done) => done(true, null);
    public void Pay(ChannelPaymentOrder order, Action<ChannelPaymentStatus, string> done) =>
        throw new NotSupportedException();
    public void Dispose() { }

    public static void Verify(string owner)
    {
        if (typeof(SessionLifecycle<>).Assembly.GetName().Name != owner ||
            typeof(SessionOperation).Assembly.GetName().Name != owner)
            throw new Exception("Wrong owner for forwarded session types");
        using (var session = new SessionLifecycle<int>())
        using (var op = session.Begin("probe"))
        {
            if (!op.IsCurrent || !op.Complete() || session.ActiveCount != 0)
                throw new Exception("Session operation did not finish");
        }
        using (var login = new ChannelSdkSession(new SessionConsumer()))
        {
            if (!login.Login() || login.Identity.UserId != "alice" ||
                !login.Logout() || login.Identity != null ||
                !login.Login() || login.Identity.UserId != "bob" ||
                login.State != ChannelSdkState.LoggedIn || !login.Logout())
                throw new Exception("Channel account switch failed");
        }
    }
}
