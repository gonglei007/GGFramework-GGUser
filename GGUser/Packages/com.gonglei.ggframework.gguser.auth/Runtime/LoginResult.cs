namespace GGFramework.GGUser
{
    /// <summary>渠道登录结果与可选的平台凭据。</summary>
    public class LoginResult
    {
        public bool success;
        public string channel;
        public string channelUid;
        public string channelToken;
        public string platformUid;
        public string platformToken;
        public string message;
    }
}
