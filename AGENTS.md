## Rules

- After finishing a feature or fixing a bug
  - Add any interface it needs for testing to the MCP interface (`DebugMcpServer` / `DebugMcpContract`).
  - Automatically build and launch the program **as Debug** (e.g. `Run.cmd` or `dotnet build` without `-c Release`).
    - Do **not** use root `Build.cmd` for this loop: it is the **Release** Native AOT publish script (outputs to `publish\`). Use it for packaging/deploy, not agent feature testing.
    - If the program from the current worktree is already running, kill only the process whose executable path matches this worktree, then run it again. Leave Debug instances from other worktrees running.
  - Use the current worktree's MCP adapter (`bin\JeekEasyTierManagerMcp.exe`, which forwards stdio to this worktree's named pipe) to test the feature or bug, if anything wrong, try to fix it and test again, until all done.
- When reading code, logs and the Debug MCP are not enough to locate a problem, use a debugger:
  - Use netcoredbg on the Debug build to set breakpoints, step, and inspect variables; feed it a command script via stdin, and drive the program to the breakpoint through the Debug MCP.
  - Use dotnet-dump to analyze hangs and crashes.
  - Only attach to the current worktree's process, run the session with a timeout, and always detach when done.
- Always use rebase and fast-forward for Git, never merge.
- Use English for commit messages, keeping them to a brief sentence or two stating the purpose without elaborating on implementation details.
- Commit and push a submodule before the parent commit that moves its pointer.
- Do not copy runtime files from the source directory; keep and version-control them directly under the bin directory.
- This is an open-source project: use English for code comments as well.
- async void methods must handle exceptions.

## MCP

Agents talk to a running instance over a Windows named pipe, never a TCP port. `bin\<App>Mcp.exe` is the stdio adapter they launch; it derives the pipe name from its own folder, so a worktree's copy only ever reaches that worktree's app, and it reconnects on its own when the app restarts.

- **Single unified AOT-safe surface.** Both Debug and Release builds expose the same MCP tool surface over `JeekEasyTierManager.Mcp` (instance-scoped in Debug, bare pipe name in Release). No reflection-based object-graph tools (`get_value`/`set_value`/`invoke`/`list_members`).
- **Register a tool in two places**: the handler on the host, and its schema in the surface's contract class. A tool missing from the contract is invisible to clients.
- **Secrets are write-only.** No tool returns a password, a passphrase, or an encrypted blob — only `hasPassword`-style booleans. Build responses from an explicit field whitelist, never by serializing a model, so a field added later cannot leak.
- **Anything that needs the user happens in the GUI.** Secrets the user must type are entered there, never as tool arguments; destructive actions are confirmed there. Activate the window and return a status the agent can poll (`awaiting_user`) rather than blocking a tool call indefinitely.
- Tool work that touches UI state runs on the UI thread through the host's invoker.
