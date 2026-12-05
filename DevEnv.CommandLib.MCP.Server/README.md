# DevEnv.CommandLib MCP Server

This executable is a line-oriented JSON-RPC/MCP server using standard input and output. It is a separate host from the command library and does not provide authorization or a security boundary.

## Current status

No `IMcpToolHandler` implementations are present or registered in `Program.cs`. As configured, `tools/list` returns an empty tool list and `tools/call` cannot invoke a command. The Odessa tool names previously listed here are not implemented in this repository; do not configure clients expecting those tools.

Registered handlers are disabled by default; `DEVENV_MCP_ALLOWED_TOOLS` is a comma-separated, case-sensitive exact-name allowlist required to advertise and call them. An allowlist is not caller authentication or per-tool authorization.

## Build and run

From the repository root with the .NET 11 SDK:

```powershell
dotnet build .\DevEnv.CommandLib.MCP.Server\DevEnv.CommandLib.MCP.Server.csproj --configuration Release
dotnet run --project .\DevEnv.CommandLib.MCP.Server\DevEnv.CommandLib.MCP.Server.csproj
```

The process reads one JSON message per input line and writes responses to standard output. Ctrl+C and parent-process exit trigger orderly cancellation and cleanup rather than an abrupt process exit. Its file logger writes to the system temporary directory by default; `DEVENV_MCP_LOG_PATH` overrides the log path. Request and response payloads are not written to the log because they may contain sensitive arguments or results. Log-file write failures are reported to standard error.

To enable an already-registered handler by exact tool name, set `DEVENV_MCP_ALLOWED_TOOLS` in the server process environment (for example, `safe_status,inspect_project`). Only enable handlers whose input validation, side effects, allowed roots/databases, and authorization have been reviewed. The variable controls exposure, not which local process can connect to this stdio server.

## Implementation notes

- The server targets `net11.0` and uses `Microsoft.Extensions.Hosting`, `Microsoft.Extensions.Logging`, and `System.Text.Json`.
- Tool metadata and response models are in `Models\McpModels.cs`; handler abstractions are in `Handlers\IMcpToolHandler.cs` and `Handlers\ToolHandlerBase.cs`.
- The current process monitor uses platform-specific parent-process lookup. macOS parent lookup is not implemented; cross-platform deployment should be validated on each target OS.
- Do not pass untrusted input to destructive commands. The MCP transport itself does not provide command sandboxing, confirmation, or database/file-system scope restrictions.
