# GGUser

Unity 用户、登录与支付 SDK 管理框架，提供渠道适配、原生平台桥接、事件回调和聚合平台接口，并可在编辑器中使用模拟渠道。

[![Unity 工程 6000.7.0f1](https://img.shields.io/badge/Unity_project-6000.7.0f1-222222?logo=unity)](https://github.com/gonglei007/GGFramework-GGUser/blob/main/GGUser/ProjectSettings/ProjectVersion.txt) [![Auth v0.1.0-preview.2](https://img.shields.io/badge/Auth-v0.1.0--preview.2-2563eb)](https://github.com/gonglei007/GGFramework-GGUser/tree/auth-v0.1.0-preview.2) [![Channels v0.1.0-preview.2](https://img.shields.io/badge/Channels-v0.1.0--preview.2-2563eb)](https://github.com/gonglei007/GGFramework-GGUser/tree/channels-v0.1.0-preview.2)

**[发布状态](https://github.com/gonglei007/GGFramework-Docs/blob/main/roadmap/package-status.md#gguser)**　Auth、认证传输、启动适配器、Channels 和 Session 均为 preview.2。渠道与业务宿主共用同一个 [Hosting 程序集](GGUser/Packages/com.gonglei.ggframework.gguser.session/README.md)。

## 项目导航

[Demo 体验](https://github.com/gonglei007/GGFramework-Demo) · [架构文档](https://github.com/gonglei007/GGFramework-Docs) · [Core](https://github.com/gonglei007/GGFramework-Core) · [GGResource](https://github.com/gonglei007/GGFramework-GGResource) · [GGNetwork](https://github.com/gonglei007/GGFramework-GGNetwork) · [GGUI](https://github.com/gonglei007/GGFramework-GGUI) · **GGUser**

> **先体验整体框架**：[打开独立 Demo](https://github.com/gonglei007/GGFramework-Demo#快速开始)，体验资源、HTTP、UI、用户 SDK 与 Lua 的集成流程。[操作指南](https://github.com/gonglei007/GGFramework-Demo/blob/main/documents/showcase-guide.md) · [验收记录](https://github.com/gonglei007/GGFramework-Demo/blob/main/documents/showcase-verification.md)。

## 模块关系

本工程通过 UPM 固定使用 **Core v0.4.0-preview.3**，状态机也来自 Core。界面与日志通过适配器注入，聚合平台网关由宿主提供传输实现，可组合 GGNetwork / GGUI 或自有实现。Demo 大厅使用 Channel SDK Lifecycle、Game Server Auth 和 GGNetwork 适配包，旧业务场景继续使用兼容源码。

完整依赖图、工程锁定版本和源码副本边界由[架构文档中心](https://github.com/gonglei007/GGFramework-Docs#模块关系)统一维护。 [框架迭代计划与当前任务](https://github.com/gonglei007/GGFramework-Docs/blob/main/roadmap/project-milestone-backlog.md)

## 实例会话生命周期预览

渠道 SDK 可以通过 **GGUser Channel SDK Lifecycle 0.1.0-preview.2** 独立接入。宿主提供渠道适配器，以会话实例管理初始化、登录、登出和支付事件。 [安装与接入说明](GGUser/Packages/com.gonglei.ggframework.gguser.channels/README.md)

宿主需要保留自身账号契约时，可使用 [Hosting 会话生命周期](GGUser/Packages/com.gonglei.ggframework.gguser.session/README.md)。`SessionLifecycle<TState>` 与 `SessionOperation` 管理状态、操作归属、取消及释放，旧 `UserSystem`／`UserManager` 也共用该状态生命周期。完成操作不等于服务器身份已验证，框架不自动开放存档权限。

[独立导出](Packaging/export-session.mjs)只包含托管生命周期；默认模拟渠道、原生桥接和支付不随包导入。Session 依赖 Core 0.4.0-preview.3，Channels 依赖 Session。两包同步升级，禁止将旧 Channels 与新 Session 混装。

## 快速开始

| 目标 | 接入入口 | 第一个可观察结果 |
| --- | --- | --- |
| 渠道 SDK 登录、支付与回调 | [ChannelSdkSession UPM 接入](GGUser/Packages/com.gonglei.ggframework.gguser.channels/README.md) | 模拟 SDK 广播登录成功事件，随后可体验支付回调。 |
| 游戏服认证、Token 刷新与登出 | [GameServerSession 接入](documents/game-server-session.md) · [本机回环体验](https://github.com/gonglei007/GGFramework-Demo/blob/main/documents/game-server-auth-showcase.md) | 渠道票据换取游戏服会话，`State` 进入 `SignedIn` 后可发起受保护请求。 |
| 在联机启动中建立游戏服会话 | [ClientStartup 可选适配包](Startup/README.md) | 挂载认证阶段，通过启动交接把当前会话交给大厅。 |

| 原生桥接与旧完整工程 | [UserSystem / ISDK 接入](documents/quickstart.md) | 使用旧模拟渠道观察初始化、登录和支付事件。 |

### 运行模块示例

在准备存放代码的目录运行：

```powershell
git clone https://github.com/gonglei007/GGFramework-GGUser.git
# 在 Unity Hub 中打开 GGFramework-GGUser/GGUser
```

1. 用 Unity **6000.7.0f1** 打开 `GGUser` 工程并等待依赖解析。
2. 打开 [Assets/Demo/Demo.unity](GGUser/Assets/Demo/Demo.unity) 并播放。场景中的[演示脚本](GGUser/Assets/Demo/Scripts/Demo.cs)会创建 uGUI 面板，使用 `SimulationChannel` 与模拟网关。
3. 依次体验初始化、登录、支付、补单和恢复购买；模拟网关只生成本地结果。真实渠道的凭据、商品映射与服务端校验按[聚合平台设计](documents/aggregation-platform-design.md)配置。
4. 接入传统 SDK 流程见[快速接入指南](documents/quickstart.md)；登录前可用 `UserSystem.Instance.ConfigureSDK(implementation)` 注入自定义 `ISDK`。初始化完成直接广播事件，登出清除 `UserInfo`。
5. 使用 `Window → General → Test Runner` 分别运行 EditMode / PlayMode 回归用例，目录与覆盖范围见[测试](#测试)。

## 简介

GGUser 是一个面向游戏客户端的**用户系统与 SDK 接入管理框架**，用于统一对接各个渠道的账号登录、支付、数据上报等能力。它通过抽象 SDK 接口 + 工厂 + 事件回调，将具体渠道实现与游戏业务解耦，支持方便地切换和接入多个渠道 SDK。

### 架构示意

独立包通过 `ChannelSdkSession` 管理渠道事件、支付和退出，通过 `GameServerSession` 管理游戏服登录、Token 刷新、重登和登出。宿主负责把渠道登录结果中的票据传给游戏服会话。[独立包架构与接线图](documents/game-server-session.md#渠道-sdk-与游戏服认证边界) · [渠道 SDK 接入](GGUser/Packages/com.gonglei.ggframework.gguser.channels/README.md)

下图展示完整工程的旧渠道架构。

![GGUser 旧渠道系统架构分层](documents/diagrams/architecture.svg)

> 图表以 **draw.io** 维护，源文件见 [`documents/diagrams/architecture.drawio`](documents/diagrams/architecture.drawio)。
> 登录 / 支付时序图与状态机图见 **[技术设计文档](documents/technical-design.md)**。

> **依赖倒置**：`UIAdaptor` / `LogAdaptor` 通过委托将界面、上报能力交给宿主注入，GGUser 本身不绑定任何具体 UI / 网络框架。旧宿主升级时请检查 [onDialog](documents/manual.md#111-uiadaptor)。未注入时，确认请求改为拒绝，普通通知仍完成。QuitGame 和 GameQuitDlg 均需用户明确同意才退出。主动登出成功的原流程不变。

## 功能与特性

**用户与 SDK 管理**

- **用户系统**（`UserSystem`）：驱动 SDK 初始化、登录、支付全流程，以内置状态机管理各阶段（初始化 / 登录成功等）
- **业务门面**（`UserManager`）：在用户系统之上提供 `Init` / `Login` / `Pay` / `SubmitData` / `HasLogined` 等高层 API

**多渠道 SDK 接入（策略模式）**

- `ISDK` 抽象接口 + `SDKFactory` 工厂，按 `SDKTarget` 创建对应渠道实现（当前工厂可直接创建 **NativeSDK**（默认）与 **智尚 SDK**）
- 其余实现：**QuickSDK** 需启用 `QUICK_SDK` 宏并在工厂对应分支放开；**InternalSDK** 未纳入 `SDKTarget` 枚举，需手动实例化
- 编辑器内通过 `SIMULATION_MODE_SDK` 宏启用模拟 SDK，无需真机能跑通登录 / 支付流程

**与原生平台桥接**

- `NativeLuaBridge`：Unity（含 Lua）与 Android / iOS 原生代码的双向桥接
  - Android：`AndroidJavaClass` 静态调用原生 SDK 方法
  - iOS：`[DllImport("__Internal")]` 声明原生 C 接口
- 平台接口：`GetDeviceID` 在 Android 真机优先获取 Android ID，缺失时回退到 Unity 的 `SystemInfo.deviceUniqueIdentifier`。`GetDeviceUID` 使用 Unity 的设备标识。iOS 上这两个接口都使用 IDFV。

**可插拔解耦**

- `UIAdaptor`：通过委托注入弹窗 / 本地化 / 等待等 UI 能力，不绑定具体 UI 框架
- `LogAdaptor`：通过委托注入错误 / 网络异常上报
- 事件驱动：以 `Events` 枚举 + 回调对外广播登录、支付等生命周期事件

**数据模型**

- `Order` / `UserData` 数据模型自带 JSON 序列化（`GetJsonString`），便于打包上报与回调解析

## 工程内容

<table>
    <tr><th>目录</th><th>内容</th><th>说明</th></tr>
    <tr>
        <td>GGUser/Assets/Scripts/GGUser</td>
        <td>框架代码</td>
        <td>可以直接复制到目标工程中使用（需另加 GGFramework.Core UPM 依赖，见「依赖」）。</td>
    </tr>
    <tr>
        <td>GGUser/Assets/Demo</td>
        <td>演示工程</td>
        <td>打开 <code>Demo.unity</code> 直接运行：uGUI 面板演示聚合平台初始化 / 登录 / 支付 / 补单全链路。</td>
    </tr>
    <tr>
        <td>GGUser/Assets/Tests</td>
        <td>单元测试</td>
        <td>基于 Unity Test Framework 的 EditMode / PlayMode 用例（详见下方「测试」）。</td>
    </tr>
</table>

## 核心模块

| 模块 | 说明 |
| ---- | ---- |
| `Systems/UserSystem` | 核心用户系统（单例）：SDK 初始化 / 登录 / 支付流程与事件广播 |
| `User/UserManager` | 高层业务门面（单例）：认证 / 登录 / 支付 / 数据上报 API |
| `User/ISDK`、`User/SDKFactory` | SDK 抽象接口与工厂（策略模式） |
| `User/QuickSDK`、`ZhiShangSDK`、`NativeSDK`、`InternalSDK` | 各渠道 SDK 实现 |
| `Platform/NativeLuaBridge`、`PlatformInterfaces`、`AndroidInterfaces` | 原生平台桥接 |
| `Platform/GGPlatform` | 聚合平台门面（MVP）：渠道路由 / 支付全链路 / 登录换 token / 掉单补单 |
| `Channels`、`Models`、`Config` | 聚合平台能力抽象（`ILoginChannel`/`IPayChannel`）、归一化模型、配置驱动（详见[聚合平台设计文档](documents/aggregation-platform-design.md)） |

## 依赖

* **GGFramework.Core** — `Singleton` / `CoroutineUtil` / `StateMachine<TState>` 等基础类的单一源，经 UPM git URL 引用（`#v0.4.0-preview.3`）；工程内原本地 `Singleton.cs` / `CoroutineUtil.cs` 副本及借用的 MonsterLove 状态机已删除
* **SimpleJson** — 轻量 JSON 序列化库（位于 `Assets/LocalPackages`）
* **Unity Test Framework** — `com.unity.test-framework`（单元测试，见下方「测试」）

## 测试

基于 **Unity Test Framework**，用例位于 `GGUser/Assets/Tests/`：

| 类型 | 目录 | 覆盖 |
| ---- | ---- | ---- |
| EditMode | `Tests/EditMode/` | 聚合平台 MVP（纯 C#）：`PlatformConfig` 解析/商品映射、`PayModels` 序列化、`ChannelRegistry` 懒创建与能力探测、`ChannelRouter` 平台硬约束/优先级/去重/回退候选、`GGGatewayClient` 校验与换 token、`SimulationChannel`、`GGPlatform` 支付全链路/fallback/校验未过不结束事务/补单 |
| PlayMode | `Tests/PlayMode/` | 遗留链路：`UserSystem` SDK 回调 → 状态机 → 事件广播、支付事件；`UserManager` 事件订阅、支付委托、登录成功推进 |

**运行**：Unity 菜单 `Window → General → Test Runner`，在 **EditMode** / **PlayMode** 页签运行全部用例。

> 为支持测试程序集引用，工程引入了 Assembly Definition：`SimpleJson`、`GGFramework.GGUser`（`Assets/Scripts`，已引用 `GGFramework.Core.Runtime`），以及测试程序集 `GGFramework.GGUser.Tests.EditMode` / `.PlayMode`（`defineConstraints: UNITY_INCLUDE_TESTS`，不进入正式构建；同样引用 `GGFramework.Core.Runtime`）。`Demo` 仍在预定义的 `Assembly-CSharp`，自动引用上述程序集。

## 设计模式

* **策略模式** — `ISDK` 接口 + 多实现，按渠道切换
* **简单工厂** — `SDKFactory.CreateSDK(target)`
* **单例** — `UserManager` / `UserSystem` / `NativeLuaBridge`（`Singleton<T>` 由 `GGFramework.Core` 提供）
* **状态机** — `GGFramework.Core` 提供的零第三方依赖 `StateMachine<States>` 驱动登录 / 支付流程
* **适配器 / 依赖倒置** — `UIAdaptor` / `LogAdaptor` 委托注入
* **桥接** — `NativeLuaBridge` 实现 Unity ↔ 原生双向通信

## 文档

* [渠道 SDK 快速接入](documents/quickstart.md)
* [游戏服认证与会话](documents/game-server-session.md)
* [技术手册](documents/manual.md)
* [技术设计文档](documents/technical-design.md)（架构 / 登录 / 支付 / 状态机图）
* [聚合平台设计文档](documents/aggregation-platform-design.md)（自建聚合层：AppStore / GooglePlay / 自定义渠道统一接入）

### 架构图表（draw.io）

| 图表 | 预览（SVG） | 可编辑源（drawio） |
| ---- | ---- | ---- |
| 架构分层 | [architecture.svg](documents/diagrams/architecture.svg) | [architecture.drawio](documents/diagrams/architecture.drawio) |
| 登录时序 | [login-sequence.svg](documents/diagrams/login-sequence.svg) | [login-sequence.drawio](documents/diagrams/login-sequence.drawio) |
| 支付时序 | [pay-sequence.svg](documents/diagrams/pay-sequence.svg) | [pay-sequence.drawio](documents/diagrams/pay-sequence.drawio) |
| 状态机 | [state-machine.svg](documents/diagrams/state-machine.svg) | [state-machine.drawio](documents/diagrams/state-machine.drawio) |
| 聚合平台架构 | [aggregation-architecture.svg](documents/diagrams/aggregation-architecture.svg) | [aggregation-architecture.drawio](documents/diagrams/aggregation-architecture.drawio) |
| 聚合支付时序 | [aggregation-pay-sequence.svg](documents/diagrams/aggregation-pay-sequence.svg) | [aggregation-pay-sequence.drawio](documents/diagrams/aggregation-pay-sequence.drawio) |
| 渠道路由 | [channel-routing.svg](documents/diagrams/channel-routing.svg) | [channel-routing.drawio](documents/diagrams/channel-routing.drawio) |

## 进群沟通

| | | |
| --- | -------- | -------- |
| QQ群: | 242500383 | [![GLTOP游戏研发与技术1群](https://pub.idqqimg.com/wpa/images/group.png)](https://qm.qq.com/cgi-bin/qm/qr?k=fy4Z65nE-5Jd1ay8FkJpDc9iPJyW3d38&jump_from=webapi) |

## 聚合平台待办

- 实现 Apple App Store、Google Play、自定义渠道及旧 `ISDK` 到聚合平台的适配器。
- 实现生产服务端网关。当前 `GGGatewayClient` 提供客户端协议，完整工程示例使用模拟网关。[聚合平台设计](documents/aggregation-platform-design.md)

## 更多资料

* [游戏开发图谱](https://github.com/gonglei007/GameDevMind)

## 自动化 Unity 回归与 CI

本仓契约：[ci/unity-regression.json](ci/unity-regression.json)。EditMode 至少 97 项、PlayMode 至少 14 项。测试使用本地模拟渠道和网关，覆盖渠道 SDK 与游戏服会话生命周期。

- 从已审查的 Demo 仓库根目录，按[一次性 Windows runner 使用说明](https://github.com/gonglei007/GGFramework-Demo/blob/main/tools/ci/README.md#ci-触发与-runner-启动)运行 [Start-OneShotRunner.ps1](https://github.com/gonglei007/GGFramework-Demo/blob/main/tools/ci/Start-OneShotRunner.ps1)。先用 `-ShowPaths` 预览 SSD 工作目录和 UPM 缓存，再指定 `-Repository gonglei007/GGFramework-GGUser` 和 `-Commit`（本次运行在目标仓库的完整提交 SHA）。每轮结束后自动注销 runner，不安装服务或上传 Unity 许可证。
- **CI 执行器**固定使用 [Demo `285e4c5`](https://github.com/gonglei007/GGFramework-Demo/tree/285e4c50eb0d8df8690527396999ea7cc7ee8d45/tools/ci)。[本地复现与报告说明](https://github.com/gonglei007/GGFramework-Demo/blob/285e4c50eb0d8df8690527396999ea7cc7ee8d45/tools/ci/README.md)与该版本对应。契约检查通过后，仍需核对目标提交的 Unity 作业及报告。
