# Jeek EasyTier Manager

[English](README.md) | 简体中文

面向 Windows 的 **EasyTier 异地组网图形化管理器**：把多个 EasyTier 配置统一托管为后台 Windows 服务，支持可视化编辑与多节点配置一键同步、实时节点延迟与路由监控、自动更新内核及原生 MCP 接口。

**下载**：[Windows 一键安装 (install.cmd)](https://cnb.cool/tifish-dev/JeekEasytierManager/-/releases/download/latest/install.cmd) | [Windows 便携版 (zip)](https://cnb.cool/tifish-dev/JeekEasytierManager/-/releases/download/latest/JeekEasyTierManager-win-x64.zip)

## 核心特色

### 多配置托管与后台 Windows 服务
- **多网络并行管理**：同时管理多个 EasyTier `.toml` 配置，支持批量安装、重启、停止与卸载 Windows 服务（基于 NSSM），无需常驻控制台窗口。
- **可视化配置 + 原始文件直编**：覆盖虚拟 IPv4、对等节点、监听地址、子网代理（支持一键填入当前子网）、RPC 端口、延迟优先、用户态协议栈（smoltcp）、KCP/QUIC 代理、P2P/无 TUN/私有模式、Magic DNS 等全部核心参数，也支持直接打开原始 `.toml` 编辑与测试配置。

### 跨节点配置同步
- **一键同步到局域网/组网内其他节点**：通过内置同步密码将本地配置同步到已连接的远端节点，支持可选同步删除多余配置，多台机器维护同一套组网无需手工逐台拷贝。

### 实时节点与路由监控
- **一眼看清组网质量**：集中展示每个运行中服务的节点列表与路由表，包含主机名、虚拟地址、延迟、丢包率、收发流量、隧道协议、版本、代理网段及下一跳路径与延迟；支持窗口激活时自动刷新。

### 自动更新、绿色便携与内置 MCP
- **双内核自动更新**：同时支持软件本体与 EasyTier 内核自动/手动检查更新，内置腾讯 CNB 与 GitHub 双源测速回退；Native AOT 独立发布，免装 .NET 运行时。
- **灵活存储位置**：支持默认、便携与自定义配置目录并可一键迁移配置与服务；支持中英文、深色/浅色主题与托盘快捷操作。
- **内置 MCP 接口**：随包提供 `JeekEasyTierManagerMcp.exe`（命名管道通信），支持 AI 客户端查询节点状态与控制服务。

## 开发与许可

需要 .NET 10 SDK，运行根目录 `Run.cmd` 启动 Debug 版，`Build.cmd` 用于 Release Native AOT 发布。

许可证：[Apache-2.0](LICENSE)
