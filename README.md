# Jeek EasyTier Manager

English | [简体中文](README.zh.md)

A Windows GUI manager for **EasyTier mesh networking**: run multiple EasyTier configs as background Windows services, edit every networking option visually or in raw TOML, sync configs across peers, monitor live peer latency and routes, auto-update both the app and EasyTier core, and connect AI agents via a built-in MCP server.

**Download**: [Windows Installer (install.cmd)](https://github.com/tifish/JeekEasytierManager/releases/download/latest/install.cmd) | [Windows Portable (zip)](https://github.com/tifish/JeekEasytierManager/releases/download/latest/JeekEasyTierManager-win-x64.zip)

## Key Features

### Multi-Config Management & Background Windows Services
- **Manage Multiple Networks Together**: Install, start, restart, stop, and uninstall multiple EasyTier `.toml` configs as NSSM-hosted Windows services in batches without keeping terminal windows open.
- **Visual Editor & Raw TOML Access**: Configure virtual IPv4, peers, listeners, subnet proxies (with one-click current subnet detection), RPC portal, latency-first routing, user-space TCP/IP stack (`smoltcp`), KCP/QUIC proxy, P2P / no-TUN / private mode, Magic DNS, and file logging — plus direct raw TOML editing and config testing.

### Peer-to-Peer Config Sync
- **Sync Across Nodes in One Click**: Push configs to other connected nodes protected by a sync password, with optional deletion mirroring so multi-machine mesh configs stay aligned without manual copying.

### Live Peer & Route Diagnostics
- **Clear Mesh Visibility**: Inspect peers and routes for all running services — hostname, latency, packet loss, RX/TX traffic, tunnel type, EasyTier version, proxy CIDRs, next hop, path length, and path latency — with automatic refresh on window activation.

### Dual Auto-Update, Portable Storage & Native MCP
- **App + EasyTier Core Auto-Update**: Check and update both the manager and EasyTier core automatically with CNB/GitHub mirror speed selection and fallback; shipped as a self-contained Native AOT binary requiring no .NET installation.
- **Flexible Storage & Polish**: Switch between default, portable, and custom storage directories with guided migration; supports English/Chinese, light/dark/system themes, and tray controls.
- **Built-in MCP Interface**: Ships with `JeekEasyTierManagerMcp.exe` over Windows named pipes for AI agent diagnostics and service control.

## Development & License

Requires the .NET 10 SDK. Run `Run.cmd` for Debug development or `Build.cmd` for Release Native AOT builds.

License: [Apache-2.0](LICENSE)
