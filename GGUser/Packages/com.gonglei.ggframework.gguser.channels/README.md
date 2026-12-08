# GGUser Channel SDK Lifecycle

在 Unity 6000.3 的 Package Manager 选择 **Install package from git URL**，输入以下地址。

```text
https://github.com/gonglei007/GGFramework-GGUser.git?path=/GGUser/Packages/com.gonglei.ggframework.gguser.channels#channels-v0.1.0-preview.1
```

宿主需要安装 Core 0.2.0 或验证过的兼容版本。自定义程序集引用 `GGFramework.GGUser.Channels`。

```csharp
using GGFramework.GGUser.Channels;

using var session = new ChannelSdkSession(adapter); // adapter 实现 IChannelSdk
session.Changed += result => ShowChannelResult(result.Kind, result.Message);
session.Login(); // 首次登录会先初始化渠道
```

在同一线程创建、调用和释放会话。渠道在其他线程返回时，适配器应先把完成回调投递给会话所属线程。会话接收每个操作的第一次完成结果，并拒绝繁忙期间的重复提交。登录失败后可调用 `Login()` 重试。登录成功后可调用 `Pay(order)` 或 `Logout()`，支付事件携带订单 ID，登出成功时清空 `Identity`。退出页面时释放会话即可解除事件订阅、释放适配器并丢弃迟到结果。

渠道凭证来自宿主适配器。真实交易的票据校验与发货由宿主负责，游戏服认证使用独立的 [GameServerSession](https://github.com/gonglei007/GGFramework-GGUser/blob/main/documents/game-server-session.md)。[Demo 模拟渠道体验](https://github.com/gonglei007/GGFramework-Demo/blob/main/documents/showcase-guide.md#http-与-sdk-的边界)
