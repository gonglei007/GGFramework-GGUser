# GGUser hosted session lifecycle

[Installation, compatibility and API](../GGUser/Packages/com.gonglei.ggframework.gguser.session/README.md) · [Archive exporter](export-session.mjs)

### 旧 Channels 二进制兼容性

在同一台 Windows 机器安装 .NET SDK 和 Unity 6000.7，先在完整宿主编译 Channels、Hosting 与 Core。运行 `python Packaging/verify-session.py <Unity.exe> <工程/Library/ScriptAssemblies>`。脚本从 channels-v0.1.0-preview.1 取源码，用相同 Core 隔离程序集拆分变量。旧调用方仅编译一次，四次独立 Mono 进程覆盖登录、退出和换号。最后再使用 Hosting 直接引用编译新源码。旧 Channels 自带 Hosting，不得与 Session 混装。新版使用 package.json 声明的配套版本，程序集引用 GGFramework.GGUser.Hosting。
