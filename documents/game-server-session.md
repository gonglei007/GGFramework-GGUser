# 游戏服认证与会话

`GGFramework.GGUser.Auth.GameServerSession` 为一个玩家持有内存会话。
调用方先通过渠道 SDK 获得 `LoginResult`，再把票据交给游戏服。渠道登录成功并不代表已登录游戏服。
使用 `State` 判断会话能否发起受保护请求，使用 `UserId` 读取服务器确认的身份。

## 登录和 401 恢复流程

```mermaid
sequenceDiagram
    participant App as 应用
    participant Session as GameServerSession
    participant Server as 游戏服
    Note over App: 已从渠道 SDK 取得登录票据
    App->>Session: LoginAsync(ticket)
    Session->>Server: POST /ggaccount/token
    Server-->>Session: 2xx、玩家标识、访问与刷新 Token
    Session-->>App: true，状态 SignedIn
    App->>Session: PostAuthorizedAsync
    Session->>Server: 携带访问 Token 请求业务接口
    Server-->>Session: 401
    Session->>Server: POST /ggaccount/refresh
    alt 刷新成功且玩家标识一致
        Server-->>Session: 新访问与刷新 Token
        Session->>Server: 使用新访问 Token 重试一次
        alt 重试返回 401
            Server-->>Session: 401
            Session-->>App: 清除凭据，状态 ReauthenticationRequired
        else 重试返回其他状态码
            Server-->>Session: 业务响应
            Session-->>App: 返回业务响应，保持 SignedIn
        end
    else 刷新失败或玩家标识不一致
        Server-->>Session: 刷新被拒绝或凭据无效
        Session-->>App: 清除凭据，状态 ReauthenticationRequired
    end
    opt 需要重新认证
        Note over App: 重新取得渠道票据
        App->>Session: LoginAsync(newTicket)
    end
```

图中从一次业务请求收到 401 展开。业务响应为其他状态码时会直接返回。进入 `ReauthenticationRequired` 后，由应用决定何时重新获取渠道票据。

## 接入 GGNetwork

将 [GGNetworkGameServerTransport.cs](../Integrations/GGNetwork/GGNetworkGameServerTransport.cs) 放进同时引用
`GGFramework.GGUser` 和 `GGFramework.GGNetwork` 的应用程序集。在 Unity 主线程、Play Mode 中创建适配器。
该适配器通过 GGNetwork 的 `HttpRequestDriver` 启动 UnityWebRequest，并保留真实 HTTP 状态码。
回环验证使用 [GGNetwork 04c4277](https://github.com/gonglei007/GGFramework-GGNetwork/commit/04c42778329d478e9b88865602e8e453eee75faf) 的驱动。
GGUser 本身只依赖 `IGameServerTransport`。该接口的实现应遵守取消信号，
不得为认证请求自动重试或把凭据转发给其他来源。附带的 GGNetwork 适配器关闭了重定向。

```csharp
using System;
using System.Threading;
using GGFramework.GGUser;
using GGFramework.GGUser.Auth;

// 在组件初始化时创建并持有，在组件退出时 Dispose。
var session = new GameServerSession(
    new Uri("https://game.example/"), new GGNetworkGameServerTransport());

// ticket 来自渠道 SDK，token 由宿主管理。
async System.Threading.Tasks.Task LoadPlayerAsync(LoginResult ticket, CancellationToken token)
{
    if (session.State != GameServerSessionState.SignedIn &&
        !await session.LoginAsync(ticket, token))
    {
        ShowLoginScreen();
        return;
    }

    var response = await session.PostAuthorizedAsync("/profile", "{}", token);
    if (session.State == GameServerSessionState.ReauthenticationRequired)
        ShowLoginScreen();
    else if (response.IsSuccess)
        ShowProfile(response.Body);
}

// 例如在恢复前台时主动轮换 Token。
// bool refreshed = await session.RefreshAsync(token);

// true 表示服务器已确认撤销。本地会话始终先清除。
// bool revoked = await session.LogoutAsync(token);
```

在应用层处理传输异常与调用方取消，避免把网络故障当作游戏业务响应。
API 不暴露 Token，不将 Token 写入磁盘。使用 HTTPS，HTTP 只用于本机回环服务。
正式服务应校验渠道票据、访问权限和过期时间，并安全存储、轮换及撤销凭据。

## 服务器约定

| 默认路由 | 请求 | 成功响应 |
| --- | --- | --- |
| `POST /ggaccount/token` | JSON `channel`、`channelUid`、`channelToken` | 2xx，包含字符串 `platformUid`、`platformToken`、`refreshToken` |
| `POST /ggaccount/refresh` | JSON `refreshToken` | 2xx，同一 `platformUid` 和新的访问及刷新 Token |
| `POST /ggaccount/logout` | JSON `refreshToken` | 2xx 表示撤销确认 |
| 业务 POST | 调用方的 JSON，使用 `Authorization: Bearer` | 保留原始状态码、正文。访问 Token 无效或过期时返回 401 |

构造会话时可以指定同一服务上的其他相对路由。认证刷新以前置鉴权返回的 401 为信号，
不会因 403 或业务错误刷新。业务端应在产生写入等副作用前完成鉴权，
以便会话可以安全地重发一次被拒绝的请求。

同一会话内请求依次处理，后续请求使用已轮换的 Token。刷新失败、身份变更或重试仍收到
401 会清空凭据，状态变为 `ReauthenticationRequired`。此时取得新渠道票据并再次调用
`LoginAsync`。登出使排队和正在进行的会话操作失效，并尝试撤销服务器上已知的刷新 Token。
若刷新与登出重叠且服务器已轮换凭据，或撤销请求本身失败，服务器撤销可能无法确认；
应用可根据 `LogoutAsync` 的返回值或传输异常提示用户。`Dispose` 取消本地工作并清理内存，
需要服务器撤销时应先等待 `LogoutAsync`。

## 验证

GGUser EditMode 的 `GameServerSessionTests` 覆盖刷新、拒绝后重新登录、重复 401、
并发请求及晚到响应。可选适配器的 [回环测试](../Integrations/GGNetwork/Tests/GGNetworkGameServerTransportTests.cs)
可放进同时引用 GGUser、适配器及 Unity Test Runner 的 PlayMode 测试程序集。
该用例发送真实 HTTP 请求，核对 401 被原样传回、重试切换 Bearer Token，以及登出请求送达。
