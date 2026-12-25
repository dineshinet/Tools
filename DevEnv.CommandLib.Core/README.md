# DevEnv.CommandLib.Core

`DevEnv.CommandLib.Core` is a platform-independent .NET library for defining, executing, and composing application thread safe commands with Asynchronous Programming Model (APM). It provides command contracts and lifecycle primitives without tying command implementations to a particular console, REPL, UI, or service host.

## Features

- Typed and untyped command interfaces, including compatibility with `System.Windows.Input.ICommand`.
- `CommandBase` and `CommandBase<T>` base classes with execution-state tracking, `CanExecute`, property-change notifications, and human-readable `Hint` feedback.
- Synchronous and asynchronous execution, with cancellation-token support for implementations that observe cancellation.
- `CommandStringContext` for splitting host-provided command text on the `|` parameter delimiter.
- `CommandQueueBuilder`, `CommandStackBuilder`, and `CommandBuilder` for composing child commands into disposable composites.
- Sequential or parallel composite execution, with configurable stop-on-first-error behavior.
- Optional logging through `Microsoft.Extensions.Logging.Abstractions`.

The core package contains reusable abstractions and builders; it does not provide application-specific commands, command discovery, authorization, input validation, or a host protocol. The consuming application is responsible for those concerns.

## Install

```powershell
dotnet add package DevEnv.CommandLib.Core
```

The package targets `netstandard2.0`, making it usable by compatible .NET implementations. Ensure the application's runtime and dependencies are supported before deployment.

## Quick start

Derive from `CommandBase<T>`, convert an optional command context into the typed parameter, and implement the asynchronous operation:

```csharp
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DevEnv.CommandLib.Core;

public sealed class GreetCommand : CommandBase<string>
{
    public GreetCommand() : base("Writes a greeting") { }

    public override string InitializeAndGetParameter(CommandStringContext? context) =>
        context?.CommandParameters.FirstOrDefault() ?? "world";

    protected override Task CoreExecuteAsync(string name, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Console.WriteLine($"Hello, {name}!");
        return Task.CompletedTask;
    }
}
```

Use the typed API directly:

```csharp
using var command = new GreetCommand();
await command.ExecuteAsync("Ada");
Console.WriteLine(command.Hint);
```

For hosts that receive delimited command text, pass a `CommandStringContext` through the command interface:

```csharp
using var command = new GreetCommand();
await ((IDisposableCommand)command)
    .ExecuteAsync(new CommandStringContext("greet | Ada"));
```

`CommandStringContext` exposes `greet` as `UserFriendlyCommand` and the remaining token (`Ada`) through `CommandParameters`. This delimiter-based context is not a shell parser, input validator, or security boundary. Validate untrusted input in the host and command implementation.

## Compose commands

A builder can combine commands and returns a disposable composite. The composite owns its child commands, so dispose the composite when finished:

```csharp
using var workflow = new CommandQueueBuilder("Greeting workflow")
    .EnqueueCommand(new GreetCommand())
    .Build();

await workflow.ExecuteAsync(new CommandStringContext("greet | Ada"));
```

Use `CommandQueueBuilder` for FIFO ordering, `CommandStackBuilder` for stack ordering, and `CommandBuilder` for list-style ordering. `Build(executeInParallel, stopOnFirstError)` selects execution options; parallel execution is appropriate only when child commands and their shared resources are safe to run concurrently. Builders are not thread-safe.

## Execution and resource ownership

`Hint` is human-readable feedback, not a structured execution result. Exceptions from command execution may propagate to the caller. Add an application-level result contract if a host needs machine-readable success and failure details.

A command instance rejects overlapping executions. This makes the entire command object graph thread-safe; prefer one instance per request or owner. For true asynchronous I/O or cooperative cancellation, override `CoreExecuteAsync` and observe the provided `CancellationToken`.

Commands implement both `IDisposable` and `IAsyncDisposable`. Disposal waits for active execution for up to 30 seconds by default; derived commands should release owned resources through `DisposeCommandResources` or `DisposeCommandResourcesAsync`. Composites dispose their child commands, so do not share child instances between composites or other owners.

## Build and test from source

From the repository root:

```powershell
dotnet build .\DevEnv.CommandLib.Core\DevEnv.CommandLib.Core.csproj --configuration Release
dotnet test .\DevEnv.CommandLib.Core.Tests\DevEnv.CommandLib.Core.Tests.csproj --configuration Release
```
