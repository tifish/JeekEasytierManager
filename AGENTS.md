# AGENTS.md

- JeekEasyTierManager is a Windows desktop manager for EasyTier.

## Project Conventions

- Daily development & launch: run `Run.cmd` (Debug build). Do not use `Build.cmd` for feature testing; it publishes the Release Native AOT package into `publish\`.
- MCP verification: register tools in `DebugMcpServer` and `DebugMcpContract`; connect via `bin\JeekEasyTierManagerMcp.exe` (unified AOT-safe surface over `JeekEasyTierManager.Mcp`).
- Open-source project: use English for code comments.
- `async void` methods must handle exceptions.
