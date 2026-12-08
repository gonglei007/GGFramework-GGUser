using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GGFramework.GGUser.Channels.Tests
{
    public sealed class ChannelSdkSessionTests
    {
        [Test]
        public void FailedInitializationCanBeRetriedThroughLogin()
        {
            var sdk = new FixtureSdk();
            using var session = new ChannelSdkSession(sdk);
            var events = new List<ChannelSdkEvent>();
            session.Changed += events.Add;
            Assert.That(session.Login(), Is.True);
            Assert.That(session.Login(), Is.False);
            sdk.OnInitialized(false, "unavailable");
            Assert.That(session.State, Is.EqualTo(ChannelSdkState.Uninitialized));
            Assert.That(events[0].Kind, Is.EqualTo(ChannelSdkEventKind.InitializationFailed));

            Assert.That(session.Login(), Is.True);
            sdk.OnInitialized(true, "ready");
            Assert.That(session.State, Is.EqualTo(ChannelSdkState.LoggingIn));
            sdk.OnLogin(new ChannelIdentity("retry"), null);
            Assert.That(session.Identity.UserId, Is.EqualTo("retry"));
        }

        [Test]
        public void LoginRequestedByInitializationSubscriberIsNotDispatchedTwice()
        {
            var sdk = new FixtureSdk();
            using var session = new ChannelSdkSession(sdk);
            session.Changed += result =>
            {
                if (result.Kind != ChannelSdkEventKind.Initialized) return;
                Assert.That(session.Login(), Is.True);
                sdk.OnLogin(null, "failed synchronously");
            };

            session.Login();
            sdk.OnInitialized(true, null);
            Assert.That(session.State, Is.EqualTo(ChannelSdkState.Ready));
            Assert.That(sdk.LoginCalls, Is.EqualTo(1));
        }

        [Test]
        public void FailedLoginCanRetryAndIgnoresThePreviousCompletion()
        {
            var sdk = new FixtureSdk();
            using var session = new ChannelSdkSession(sdk);
            var events = new List<ChannelSdkEvent>();
            session.Changed += events.Add;

            session.Login();
            sdk.OnInitialized(true, null);
            var first = sdk.OnLogin;
            first(null, "first attempt failed");
            Assert.That(session.State, Is.EqualTo(ChannelSdkState.Ready));
            Assert.That(session.Identity, Is.Null);

            Assert.That(session.Login(), Is.True);
            first(new ChannelIdentity("stale"), null);
            Assert.That(session.State, Is.EqualTo(ChannelSdkState.LoggingIn));
            sdk.OnLogin(new ChannelIdentity("current"), null);
            Assert.That(session.Identity.UserId, Is.EqualTo("current"));
            Assert.That(events.Count, Is.EqualTo(3));
            Assert.That(events[1].Kind, Is.EqualTo(ChannelSdkEventKind.LoginFailed));
            Assert.That(events[2].Kind, Is.EqualTo(ChannelSdkEventKind.LoginSucceeded));
        }

        [TestCase(ChannelPaymentStatus.Succeeded, ChannelSdkEventKind.PaymentSucceeded)]
        [TestCase(ChannelPaymentStatus.Failed, ChannelSdkEventKind.PaymentFailed)]
        [TestCase(ChannelPaymentStatus.Canceled, ChannelSdkEventKind.PaymentCanceled)]
        public void EachPaymentOutcomePublishesOnce(ChannelPaymentStatus status, ChannelSdkEventKind kind)
        {
            var sdk = new FixtureSdk();
            using var session = new ChannelSdkSession(sdk);
            Login(session, sdk);
            var events = new List<ChannelSdkEvent>();
            session.Changed += events.Add;

            Assert.That(session.Pay(new ChannelPaymentOrder("first", "coins", 0)), Is.True);
            Assert.That(session.Pay(new ChannelPaymentOrder("ignored", "coins", 0)), Is.False);
            var first = sdk.OnPayment;
            first(status, "first result");
            first(ChannelPaymentStatus.Succeeded, "duplicate");
            Assert.That(session.Pay(new ChannelPaymentOrder("second", "coins", 0)), Is.True);
            first(status, "late first result");
            sdk.OnPayment(status, "second result");

            Assert.That(events.Count, Is.EqualTo(2));
            Assert.That(events[0].Kind, Is.EqualTo(kind));
            Assert.That(events[0].OrderId, Is.EqualTo("first"));
            Assert.That(events[1].Kind, Is.EqualTo(kind));
            Assert.That(events[1].OrderId, Is.EqualTo("second"));
        }

        [Test]
        public void LogoutClearsIdentityAndClosedSessionCannotAffectAReopenedOwner()
        {
            var sdk = new FixtureSdk();
            using var session = new ChannelSdkSession(sdk);
            Login(session, sdk);
            var events = new List<ChannelSdkEvent>();
            session.Changed += events.Add;

            Assert.That(session.Logout(), Is.True);
            sdk.OnLogout(true, "signed out");
            sdk.OnLogout(true, "duplicate");
            Assert.That(session.Identity, Is.Null);
            Assert.That(session.State, Is.EqualTo(ChannelSdkState.Ready));
            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(events[0].State, Is.EqualTo(ChannelSdkState.Ready));
            Assert.That(events[0].Kind, Is.EqualTo(ChannelSdkEventKind.LogoutSucceeded));

            Assert.That(session.Login(), Is.True);
            var late = sdk.OnLogin;
            session.Dispose();
            session.Dispose();
            Assert.That(sdk.DisposeCount, Is.EqualTo(1));

            var freshSdk = new FixtureSdk();
            using var reopened = new ChannelSdkSession(freshSdk);
            late(new ChannelIdentity("late"), null);
            Assert.That(session.State, Is.EqualTo(ChannelSdkState.Closed));
            Assert.That(session.Identity, Is.Null);
            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(reopened.Identity, Is.Null);
            Login(reopened, freshSdk);
            Assert.That(reopened.Identity.UserId, Is.EqualTo("account"));
        }

        private static void Login(ChannelSdkSession session, FixtureSdk sdk)
        {
            Assert.That(session.Login(), Is.True);
            sdk.OnInitialized(true, null);
            sdk.OnLogin(new ChannelIdentity("account"), null);
        }

        private sealed class FixtureSdk : IChannelSdk
        {
            internal Action<bool, string> OnInitialized;
            internal Action<ChannelIdentity, string> OnLogin;
            internal Action<bool, string> OnLogout;
            internal Action<ChannelPaymentStatus, string> OnPayment;
            internal int DisposeCount;
            internal int LoginCalls;

            public void Initialize(Action<bool, string> completed) => OnInitialized = completed;
            public void Login(Action<ChannelIdentity, string> completed)
            {
                LoginCalls++;
                OnLogin = completed;
            }
            public void Logout(Action<bool, string> completed) => OnLogout = completed;
            public void Pay(ChannelPaymentOrder order, Action<ChannelPaymentStatus, string> completed) => OnPayment = completed;
            public void Dispose() => DisposeCount++;
        }
    }
}
