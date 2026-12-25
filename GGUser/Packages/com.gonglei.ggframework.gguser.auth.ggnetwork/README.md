# GGUser Auth for GGNetwork

Add these entries to `Packages/manifest.json` under `dependencies`. Unity resolves the two Git packages declared by the adapter from the host manifest.

```json
{
  "com.gonglei.ggframework.ggnetwork.transport": "https://github.com/gonglei007/GGFramework-GGNetwork.git?path=/Transport#transport-v0.1.0-preview.6",
  "com.gonglei.ggframework.gguser.auth": "https://github.com/gonglei007/GGFramework-GGUser.git?path=/GGUser/Packages/com.gonglei.ggframework.gguser.auth#auth-v0.1.0-preview.2",
  "com.gonglei.ggframework.gguser.auth.ggnetwork": "https://github.com/gonglei007/GGFramework-GGUser.git?path=/GGUser/Packages/com.gonglei.ggframework.gguser.auth.ggnetwork#auth-ggnetwork-v0.1.0-preview.2"
}
```

If the host uses an assembly definition, reference `GGFramework.GGUser.Auth` and `GGFramework.GGUser.Auth.GGNetwork`. Create `GGNetworkGameServerTransport` on Unity's main thread and pass it to `GameServerSession`. The adapter sends requests through `RawHttpClient`, preserves HTTP error responses for the session and disables redirects. Dispose the session and then the adapter when their owner exits.
