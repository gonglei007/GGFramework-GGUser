using System;
using GGFramework.GGUser.Hosting;

// Existing compiled consumers can still resolve the types from their former assembly.
[assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(SessionLifecycle<>))]
[assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(SessionOperation))]

namespace GGFramework.GGUser.Channels
{
    /// <summary>Owns one SDK instance and its asynchronous operations.</summary>
    public sealed class ChannelSdkSession : IDisposable
    {
        private readonly IChannelSdk sdk;
        private readonly SessionLifecycle<ChannelSdkState> lifecycle;

        public ChannelSdkSession(IChannelSdk sdk)
        {
            this.sdk = sdk ?? throw new ArgumentNullException(nameof(sdk));
            lifecycle = new SessionLifecycle<ChannelSdkState>();
            lifecycle.ChangeState(ChannelSdkState.Uninitialized);
        }

        public ChannelSdkState State => lifecycle.IsDisposed ? ChannelSdkState.Closed : lifecycle.Current;
        public bool IsBusy => lifecycle.ActiveCount != 0;
        public ChannelIdentity Identity { get; private set; }
        public event Action<ChannelSdkEvent> Changed;

        public bool Initialize() => Initialize(loginAfterward: false);

        private bool Initialize(bool loginAfterward)
        {
            if (State != ChannelSdkState.Uninitialized || IsBusy) return false;
            Run<(bool Success, string Message)>(nameof(Initialize), ChannelSdkState.Initializing,
                done => sdk.Initialize((success, message) => done((success, message))),
                result =>
                {
                    lifecycle.ChangeState(result.Success ? ChannelSdkState.Ready : ChannelSdkState.Uninitialized);
                    long revision = lifecycle.Revision;
                    Publish(result.Success ? ChannelSdkEventKind.Initialized : ChannelSdkEventKind.InitializationFailed, result.Message);
                    if (result.Success && loginAfterward && State == ChannelSdkState.Ready && lifecycle.Revision == revision)
                        Login();
                },
                error => (false, error.Message));
            return true;
        }

        public bool Login()
        {
            if (State == ChannelSdkState.Uninitialized) return Initialize(loginAfterward: true);
            if (State != ChannelSdkState.Ready || IsBusy) return false;
            Run<(ChannelIdentity Identity, string Message)>(nameof(Login), ChannelSdkState.LoggingIn,
                done => sdk.Login((identity, message) => done((identity, message))),
                result =>
                {
                    Identity = result.Identity;
                    bool success = Identity != null;
                    lifecycle.ChangeState(success ? ChannelSdkState.LoggedIn : ChannelSdkState.Ready);
                    Publish(success ? ChannelSdkEventKind.LoginSucceeded : ChannelSdkEventKind.LoginFailed, result.Message);
                },
                error => (null, error.Message));
            return true;
        }

        public bool Logout()
        {
            if (State != ChannelSdkState.LoggedIn || IsBusy) return false;
            Run<(bool Success, string Message)>(nameof(Logout), ChannelSdkState.LoggingOut,
                done => sdk.Logout((success, message) => done((success, message))),
                result =>
                {
                    if (result.Success) Identity = null;
                    lifecycle.ChangeState(result.Success ? ChannelSdkState.Ready : ChannelSdkState.LoggedIn);
                    Publish(result.Success ? ChannelSdkEventKind.LogoutSucceeded : ChannelSdkEventKind.LogoutFailed, result.Message);
                },
                error => (false, error.Message));
            return true;
        }

        public bool Pay(ChannelPaymentOrder order)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));
            if (State != ChannelSdkState.LoggedIn || IsBusy) return false;
            Run<(ChannelPaymentStatus Status, string Message)>(nameof(Pay), ChannelSdkState.LoggedIn,
                done => sdk.Pay(order, (status, message) => done((status, message))),
                result =>
                {
                    var kind = result.Status switch
                    {
                        ChannelPaymentStatus.Succeeded => ChannelSdkEventKind.PaymentSucceeded,
                        ChannelPaymentStatus.Canceled => ChannelSdkEventKind.PaymentCanceled,
                        _ => ChannelSdkEventKind.PaymentFailed
                    };
                    Publish(kind, result.Message, order.Id);
                },
                error => (ChannelPaymentStatus.Failed, error.Message));
            return true;
        }

        private void Run<T>(string kind, ChannelSdkState state, Action<Action<T>> invoke,
            Action<T> apply, Func<Exception, T> failure)
        {
            var operation = lifecycle.Begin(kind);
            lifecycle.ChangeState(state);
            void Complete(T result)
            {
                if (operation.Complete()) apply(result);
            }

            try { invoke(Complete); }
            catch (Exception error) when (!operation.IsFinished)
            {
                Complete(failure(error));
            }
        }

        private void Publish(ChannelSdkEventKind kind, string message, string orderId = null) =>
            Changed?.Invoke(new ChannelSdkEvent(State, kind, message, orderId));

        public void Dispose()
        {
            if (lifecycle.IsDisposed) return;
            lifecycle.Dispose();
            Identity = null;
            Changed = null;
            sdk.Dispose();
        }
    }
}
