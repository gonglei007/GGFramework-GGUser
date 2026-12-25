# GGUser ClientStartup Adapter

`com.gonglei.ggframework.gguser.startup` 是可选的 Unity 6000.7 UPM 开发预览包。单机宿主只需安装 Core 与 ClientStartup。联机宿主可额外安装本包、`GGUser Game Server Auth`，以及自己的认证传输实现。

```mermaid
flowchart LR
    Offline["单机宿主"] --> Startup["GGClient ClientStartup"]
    Online["联机宿主"] --> Startup
    Online --> Adapter["GGUser 启动适配包"]
    Adapter --> Startup
    Adapter --> Session["GGUser GameServerSession"]
    Startup --> Core
```

## 安装与挂载

先按 [ClientStartup 指南](https://github.com/gonglei007/GGFramework-GGClient/tree/7c3f47e9ca44938930c9030b869ed7c4409cc77c/ClientStartup)安装 Core 和 ClientStartup `0.1.0-preview.2`，再安装 [Game Server Auth `0.1.0-preview.2`](../GGUser/Packages/com.gonglei.ggframework.gguser.auth/README.md)。使用 `https://github.com/gonglei007/GGFramework-GGUser.git?path=/Startup#startup-v0.1.0-preview.2` 安装本适配包。使用 GGNetwork 时，另选 [GGNetwork 认证传输](../GGUser/Packages/com.gonglei.ggframework.gguser.auth.ggnetwork/README.md)。

宿主显式选择是否把认证阶段加入启动流程。在 Unity 主线程调用下面的 API。

```csharp
if (onlineMode)
{
    stages.Add(GameServerStartup.CreateStage(
        token => channel.GetTicketAsync(token),
        context => new GameServerSession(gameServerUri, sharedTransport),
        session => request.AuthenticatedSession = session));
}
```

`GetTicketAsync` 是宿主的票据提供方法，可从 `ChannelSdkSession` 或其他登录入口取得成功的 `LoginResult`。`createSession` 每次返回一个新会话。共享传输由宿主维持到所有消费者退出。若传输随尝试创建，先用 `context.TryOwn(transport, transferOnSuccess: true)` 登记，清理时先释放会话再释放传输。

认证阶段把已登录会话交给当前请求。其后继续执行宿主配置的数据加载或初始化阶段。整个启动成功后，宿主检查请求归属，调用 `TryTakeHandoff` 领取资源，再把会话与 `StartupHandoff` 一起交给大厅。大厅卸载时释放交接资源。认证被拒、后续阶段失败或取消会释放本次会话，迟到的登录结果不会恢复它。

`Dispose` 清除本地凭据并取消本地请求。需要向服务器撤销令牌时，宿主先显式调用 `LogoutAsync`。[游戏服会话 API](../documents/game-server-session.md)

## 测试

在宿主 `testables` 加入 `com.gonglei.ggframework.gguser.startup` 后运行 Edit Mode。覆盖成功交接及受保护请求、认证拒绝、后续阶段失败、取消后迟到票据和服务端迟到成功响应。
