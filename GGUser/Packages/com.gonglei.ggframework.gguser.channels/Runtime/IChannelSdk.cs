using System;

namespace GGFramework.GGUser.Channels
{
    /// <summary>A host-supplied channel SDK. Deliver completions on the session's owner thread.</summary>
    public interface IChannelSdk : IDisposable
    {
        void Initialize(Action<bool, string> completed);
        void Login(Action<ChannelIdentity, string> completed);
        void Logout(Action<bool, string> completed);
        void Pay(ChannelPaymentOrder order, Action<ChannelPaymentStatus, string> completed);
    }

    public sealed class ChannelIdentity
    {
        public ChannelIdentity(string userId, string credential = null)
        {
            if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("User ID is required.", nameof(userId));
            UserId = userId;
            Credential = credential;
        }

        public string UserId { get; }
        public string Credential { get; }
    }

    public sealed class ChannelPaymentOrder
    {
        public ChannelPaymentOrder(string id, string productId, decimal amount)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Order ID is required.", nameof(id));
            if (string.IsNullOrWhiteSpace(productId)) throw new ArgumentException("Product ID is required.", nameof(productId));
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Id = id;
            ProductId = productId;
            Amount = amount;
        }

        public string Id { get; }
        public string ProductId { get; }
        public decimal Amount { get; }
    }

    public enum ChannelPaymentStatus { Failed, Succeeded, Canceled }
    public enum ChannelSdkState { Uninitialized, Initializing, Ready, LoggingIn, LoggedIn, LoggingOut, Closed }
    public enum ChannelSdkEventKind
    {
        Initialized, InitializationFailed, LoginSucceeded, LoginFailed, LogoutSucceeded, LogoutFailed,
        PaymentSucceeded, PaymentFailed, PaymentCanceled
    }

    public readonly struct ChannelSdkEvent
    {
        internal ChannelSdkEvent(ChannelSdkState state, ChannelSdkEventKind kind, string message, string orderId)
        {
            State = state;
            Kind = kind;
            Message = message;
            OrderId = orderId;
        }

        public ChannelSdkState State { get; }
        public ChannelSdkEventKind Kind { get; }
        public string Message { get; }
        public string OrderId { get; }
    }
}
