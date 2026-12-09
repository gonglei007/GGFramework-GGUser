#if UNITY_EDITOR
#define SIMULATION_MODE_SDK
#endif
using System;
using System.Threading;
using GGFramework.GGUser.Channels;
using UnityEngine;
using SimpleJson;

namespace GGFramework.GGUser
{
    public class NativeSDK : ISDK, IChannelSdk
    {
        private readonly SynchronizationContext ownerContext = SynchronizationContext.Current;
        private readonly int ownerThread = Thread.CurrentThread.ManagedThreadId;
        private Action<bool, string> init;
        private Action<ChannelIdentity, string> login;
        private Action<bool, string> logout;
        private Action<ChannelPaymentStatus, string> payment;
        private bool legacyPaymentPending;
        private bool legacyLogoutPending;
        private bool disposed;
        internal event Action<ChannelPaymentStatus, string> LegacyPayment;
        internal event Action<bool> QuitRequested;

        public NativeSDK()
        {
            NativeLuaBridge.onNativeCallUnity += HandleSDKCallback;
        }

        public void HandleSDKCallback(string methodName, string jsonString)
        {
            if (ownerContext != null && Thread.CurrentThread.ManagedThreadId != ownerThread)
            {
                ownerContext.Post(_ => Dispatch(methodName, jsonString), null);
                return;
            }
            Dispatch(methodName, jsonString);
        }

        private void Dispatch(string method, string json)
        {
            if (disposed) return;
            switch (method)
            {
                case "InitSuccess":
                case "InitFailed":
                    Take(ref init)?.Invoke(method == "InitSuccess", "");
                    break;
                case "LoginSuccess":
                    var complete = Take(ref login);
                    if (complete == null) return;
                    ChannelIdentity identity;
                    try
                    {
                        var data = SimpleJson.SimpleJson.DeserializeObject<JsonObject>(json);
                        identity = new ChannelIdentity(data["accountid"].ToString(), data["token"].ToString());
                    }
                    catch (Exception)
                    {
                        complete(null, "login_parse_error");
                        return;
                    }
                    complete(identity, "");
                    break;
                case "LoginFailed":
                    Take(ref login)?.Invoke(null, "");
                    break;
                case "PaySuccess":
                case "PayFailed":
                case "PayCancel":
                    var status = method == "PaySuccess" ? ChannelPaymentStatus.Succeeded :
                        method == "PayCancel" ? ChannelPaymentStatus.Canceled : ChannelPaymentStatus.Failed;
                    FinishPayment(status, ReadOrderId(json));
                    break;
                case "LogoutSuccess":
                    var loggedOut = Take(ref logout);
                    bool requested = legacyLogoutPending || loggedOut != null;
                    legacyLogoutPending = false;
                    loggedOut?.Invoke(true, "");
                    if (requested) QuitRequested?.Invoke(false);
                    break;
                case "LogoutFailed":
                    legacyLogoutPending = false;
                    Take(ref logout)?.Invoke(false, "");
                    break;
                case "QuitGame":
                    QuitRequested?.Invoke(true);
                    break;
            }
        }

        private static string ReadOrderId(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return "";
            return SimpleJson.SimpleJson.TryDeserializeObject(json, out var value) && value is JsonObject obj &&
                obj.TryGetValue("customorgerid", out var order) ? order?.ToString() ?? "" : "";
        }

        private void FinishPayment(ChannelPaymentStatus status, string message)
        {
            var complete = Take(ref payment);
            if (complete != null)
            {
                complete(status, message);
            }
            else if (legacyPaymentPending)
            {
                legacyPaymentPending = false;
                LegacyPayment?.Invoke(status, message);
            }
        }

        void IChannelSdk.Initialize(Action<bool, string> completed) => Start(ref init, completed, Init);
        void IChannelSdk.Login(Action<ChannelIdentity, string> completed) => Start(ref login, completed, Login);
        void IChannelSdk.Logout(Action<bool, string> completed) => Start(ref logout, completed, SendLogout);
        void IChannelSdk.Pay(ChannelPaymentOrder order, Action<ChannelPaymentStatus, string> completed)
        {
            if (legacyPaymentPending) throw new InvalidOperationException("A native payment is pending.");
            var nativeOrder = new Order { id = order.Id, productID = order.ProductId, price = (float)order.Amount };
            Start(ref payment, completed, () => SendPayment(nativeOrder, null));
        }

        private void Start<T>(ref T slot, T completion, Action send) where T : Delegate
        {
            if (disposed) throw new ObjectDisposedException(nameof(NativeSDK));
            if (slot != null) throw new InvalidOperationException("A native operation is already pending.");
            slot = completion;
            try { send(); }
            catch
            {
                if (ReferenceEquals(slot, completion)) slot = null;
                throw;
            }
        }

        private static T Take<T>(ref T slot) where T : Delegate
        {
            var completion = slot;
            slot = null;
            return completion;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            NativeLuaBridge.onNativeCallUnity -= HandleSDKCallback;
            init = null;
            login = null;
            logout = null;
            payment = null;
            legacyPaymentPending = false;
            legacyLogoutPending = false;
            LegacyPayment = null;
            QuitRequested = null;
        }


        public void Init()
        {
#if SIMULATION_MODE_SDK
            HandleSDKCallback("InitSuccess", "");
#else
        NativeLuaBridge.Instance.UnityCallNative("Init", null);
#endif
        }

        public void Login()
        {
#if SIMULATION_MODE_SDK
            // 编辑器模拟：构造包含必要字段的登录回包，避免 HandleSDKCallback 中因缺少键而抛异常。
            JsonObject msg = new JsonObject();
            msg["accountid"] = "sim_" + UnityEngine.Random.Range(100000, 999999);
            msg["token"] = "sim_token";
            HandleSDKCallback("LoginSuccess", msg.ToString());
#else
        NativeLuaBridge.Instance.UnityCallNative("Login", null);
#endif
        }

        public void Logout()
        {
            if (legacyLogoutPending || logout != null) return;
            legacyLogoutPending = true;
            try { SendLogout(); }
            catch { legacyLogoutPending = false; throw; }
        }

        private void SendLogout()
        {
#if SIMULATION_MODE_SDK
            HandleSDKCallback("LogoutSuccess", "");
#else
            NativeLuaBridge.Instance.UnityCallNative("Logout", null);
#endif
        }

        public void Quit()
        {
#if SIMULATION_MODE_SDK
#else
        NativeLuaBridge.Instance.UnityCallNative("SdkQuit", null);
#endif
        }

        public void Pay(Order order, UserSystem.UserData userData = null)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));
            if (legacyPaymentPending) return;
            legacyPaymentPending = true;
            try { SendPayment(order, userData); }
            catch { legacyPaymentPending = false; throw; }
        }

        private void SendPayment(Order order, UserSystem.UserData userData)
        {
#if SIMULATION_MODE_SDK
            HandleSDKCallback("PaySuccess", "");
#else
        if(userData == null){
            NativeLuaBridge.Instance.UnityCallNative("Pay", order.GetJsonString());
        }
        else{
            JsonObject orderJsonObject = SimpleJson.SimpleJson.DeserializeObject<JsonObject>(order.GetJsonString());
            JsonObject userJsonObject = SimpleJson.SimpleJson.DeserializeObject<JsonObject>(userData.GetJsonString());
            foreach (string jKey in userJsonObject.Keys)
            {
                if (!orderJsonObject.ContainsKey(jKey)) {
                    orderJsonObject[jKey] = userJsonObject[jKey];
                }
            }
            
            NativeLuaBridge.Instance.UnityCallNative("Pay", orderJsonObject.ToString());
        }
#endif
        }

        public void SubmitData(string jsonData)
        {
#if SIMULATION_MODE_SDK
#else
        NativeLuaBridge.Instance.UnityCallNative("SubmitData", jsonData);
#endif
        }
    }
}
