# DevEnv.CommandLib.Core

`DevEnv.CommandLib.Core` is a .NET command-execution library for applications that need to define an operation once and invoke it from a console, REPL, desktop UI, service, automation host, or tool adapter. It provides command lifecycle and composition primitives so hosts can reuse parameter handling, validation, execution state, logging, and cleanup.

## The problem this library solves

Application operations are often wired directly to a user interface, a string-based console parser, or a specific automation host. That coupling makes an operation difficult to reuse, compose, test, cancel, report on, or expose safely to a different client. A command framework helps put the operation behind a typed, explicit execution boundary:

- **One operation, multiple hosts:** command behavior is implemented in a .NET class; a host can invoke its typed API or adapt validated input into a `CommandStringContext`.
- **A consistent lifecycle:** commands expose `CanExecute`, synchronous and asynchronous execution, an execution-state guard, and a human-readable `Hint`. The current API does not expose a structured execution-result object.
- **Composable workflows:** queue, stack, and composite commands let applications combine operations with sequential, parallel, and stop-on-error options.
- **Host/UI integration without requiring a UI:** the command contracts are presentation-agnostic, while the library's `ICommand` also implements `System.Windows.Input.ICommand` for UI binding compatibility.
- **Explicit ownership:** commands and composites support synchronous and asynchronous disposal; logging can be supplied through `Microsoft.Extensions.Logging`.

This library is an execution building block, not a workflow server, authorization system, sandbox, LLM, or automatic command discovery/registration framework. The consuming application owns command registration, identity and authorization, input schemas, confirmation policy, and host protocol (including MCP, if used).

Included developer-environment commands cover output-directory cleanup, local NuGet cache cleanup, and SQL script execution. They perform real file-system, package-cache, or database operations. Expose them only to trusted callers with an explicit scope, validation, and appropriate permissions; an LLM-generated request is untrusted input.

## Projects, frameworks, and installation

The repository defines two packable library projects with separate compatibility scopes:

| Package / project | Target | Intended use |
| --- | --- | --- |
| `DevEnv.CommandLib.Core` (`DevEnv.CommandLib.Core` project) | `netstandard2.0` | Portable command abstractions, lifecycle, builders, context types, and shared utilities. No SQL, PowerShell, or platform-specific integration dependency. |
| `DevEnv.CommandLib` (`DevEnv.CommandLib` project) | `net11.0` | Included file-cleanup, NuGet-cache cleanup, and SQL script commands. Requires .NET 11 and references the portable core. |

.NET Standard is an API contract, not a runtime. `netstandard2.0` makes the core consumable by .NET 5+ and other implementations that support .NET Standard 2.0; it does not mean every runtime is still supported by Microsoft. .NET 5 itself is out of support. The integration package remains .NET 11-specific because of its current target and dependency set.

After the packages are published to NuGet.org, install just the portable core:

```powershell
dotnet add package DevEnv.CommandLib.Core
```

Install the integration package as well only if you need its included commands:

```powershell
dotnet add package DevEnv.CommandLib
```

Pin an exact package version in production. For example:

```xml
<PackageReference Include="DevEnv.CommandLib.Core" Version="0.1.0" />
```

The `DevEnv.CommandLib` package references `DevEnv.CommandLib.Core`. NuGet resolves the core dependency automatically when the integration package is installed. The project files define package metadata; verify package publication and the selected version before depending on a package from NuGet.org. Avoid floating versions for reproducible builds.

## Quick start

Create a typed command by deriving from `CommandBase<T>`, parse input from `CommandStringContext`, and implement the command's core operation:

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

Execute the command asynchronously, with optional cancellation:

```csharp
using var command = new GreetCommand();
await command.ExecuteAsync("Ada");
Console.WriteLine(command.Hint);
```

For hosts that receive delimited command text, invoke the context-based entry point through `IDisposableCommand`:

```csharp
using var contextCommand = new GreetCommand();
await ((IDisposableCommand)contextCommand)
    .ExecuteAsync(new CommandStringContext("greet | Ada"));
```

`CommandStringContext` splits a command string on the library's `|` parameter delimiter. The example command reads the first parameter (`Ada`); the first token (`greet`) is available as `UserFriendlyCommand`. A `CommandStringContext` is a lightweight delimiter-based context, not a general shell parser or a security boundary. Do not pass an untrusted command string directly into a destructive command.

## Execution model and host integration

A typical application defines a command by deriving from `CommandBase<T>` (or `CommandBase` when no typed parameter is needed), implements parameter initialization and core behavior, then registers an instance with the host. A host should keep transport concerns outside the command: authenticate the caller, validate a request against its own schema, create the typed parameter value, and call the command. For asynchronous work, prefer `ExecuteAsync` and pass the host's `CancellationToken` through.

`Hint` is human-readable feedback, not a machine protocol. The base class propagates exceptions from core execution, but individual commands may catch and report operational failures without throwing; a command can also refuse execution without throwing. Hosts needing an unambiguous machine-readable outcome must add an application-level result contract rather than parse `Hint`. Dispose commands after their lifetime ends; when hosting async resources, `await using` is available. Disposal waits up to 30 seconds for active execution by default. If that times out, it throws `TimeoutException`, rejects new executions, and leaves resources intact; call dispose again after the active operation completes. Derived commands should release owned resources through `DisposeCommandResources`/`DisposeCommandResourcesAsync`, not override the sealed `Dispose(bool)` lifecycle method.

### Migrating custom command subclasses

`CommandBase.Dispose(bool)` is sealed so derived cleanup cannot run before active command execution has stopped. If a custom subclass previously overrode `Dispose(bool)`, move managed cleanup into `DisposeCommandResources` and call only the base command's public `Dispose`/`DisposeAsync` entry point. For asynchronous resources, override `DisposeCommandResourcesAsync`; if synchronous disposal is also supported, implement the synchronous cleanup hook as well. This is a source-breaking change for subclasses that overrode `Dispose(bool)` and should be treated as an API change in release notes.

The base async implementation runs synchronous command logic on the thread pool. It does not make that work cancellable after it starts. A command must override `CoreExecuteAsync` and observe the supplied token to provide cooperative cancellation or true asynchronous I/O. The included file and SQL commands currently use synchronous I/O. Parallel composites can execute children concurrently; only use them for independent commands whose shared parameters and external resources are safe for concurrent access. Builders are not thread-safe.

A command instance rejects overlapping executions, but that does not make its full object graph thread-safe. Prefer one command instance per request or owner. A composite owns and disposes its children; do not share child instances between composites or other owners.

### Guidance for LLM and tool hosts

The library does not decide which operations an LLM may call. Build a narrow allow-listed tool catalog in the host, with a description and a typed schema for each permitted operation. Map validated arguments to the command's parameter type and invoke the command explicitly. Return a bounded, structured result to the model. In particular:

1. Treat model output as untrusted input. Validate paths, identifiers, connection settings, and operation-specific constraints in the host and command.
2. Do not expose arbitrary shell execution or let a model choose any command type by reflection or unvalidated type name.
3. Require user confirmation or a separate policy check for destructive operations, database writes, and broad file-system changes. Apply least privilege and narrow the allowed root/database scope.
4. Keep secrets such as connection strings and API keys out of prompts, logs, hints, and tool results. Use host-managed secret storage and redact sensitive values.
5. Propagate cancellation and timeouts, handle refusal/failure explicitly, and avoid retrying non-idempotent operations automatically.
6. If adapting to MCP or another protocol, implement protocol registration and authorization in the host. The separate `DevEnv.CommandLib.MCP.Server` project currently registers no tool handlers and therefore advertises no tools. Registered handlers are also disabled unless explicitly named in `DEVENV_MCP_ALLOWED_TOOLS`; that allowlist is not caller authentication or per-tool authorization. See its README before configuring a client.

## Compose commands

Use `CommandQueueBuilder` for FIFO command composition, `CommandStackBuilder` for stack composition, or `StringParameterCommand` to compose commands directly. Builders produce disposable commands; dispose the resulting command when finished:

```csharp
using var composite = new CommandQueueBuilder("Developer cleanup")
    .EnqueueCommand(new GreetCommand())
    .Build();

await composite.ExecuteAsync(new CommandStringContext("run | Ada"));
```

The sample's child command receives the shared context, so it reads the first parameter after the delimiter. Use `Build(executeInParallel, stopOnFirstError)` where those execution options are appropriate. Commands in one composite should be configured to accept the parameters and execution semantics supplied by that composite. A composite owns its child commands; dispose the composite to release the child commands too.

## Included commands

- `DeleteOutputDirectoriesCommand` removes recognized output directories (`bin`, `obj`, `DomainAssemblies`, and `TestResults`) beneath a specified root and supports exclusion paths. Always provide and verify the intended root directory. It recursively deletes matched directories; do not use it against an unreviewed root.
- `DeleteUnusedNugetPackagesCommand` reports global NuGet cache versions not directly referenced in the supplied project files; it never deletes cache contents. Its analysis does not evaluate the complete MSBuild dependency graph or usage by other applications, so the results are candidates, not proof that a package is unused. The obsolete `--delete-global-nuget-cache` option is ignored for deletion and explicitly reported; the command remains report-only. The cache path honors `NUGET_PACKAGES`, falling back to the standard user-profile `.nuget\packages` directory.
- `SqlScriptExecuteCommand` runs SQL scripts against a supplied SQL Server connection and can change database contents. Use a least-privilege connection, verify the scripts, and test against a non-production database first. Keep server-certificate validation enabled and use a trusted certificate. Its dry-run mode only checks that files can be read; it does not parse SQL, check for dangerous statements, or predict execution success. Script execution is not automatically retried because a failed script may already have applied some statements. Its command-string entry point accepts a connection string and script root and uses the default transaction mode and timeout; advanced `SqlScriptParameters` are available through the typed API. Its system-path restrictions are OS-specific; validate the current `.sql` discovery behavior on each supported OS. The SQL and NuGet commands enforce the 260-character path limit only on Windows.

## Platform and deployment boundaries

The core targets `netstandard2.0`; the command integrations and MCP executable target `net11.0`. This is not a claim that every integration is portable: file-system behavior, the global NuGet cache location, SQL Server connectivity, and parent-process monitoring are platform-sensitive. The checked-in pipeline has no OS matrix. Validate each intended OS and runtime before deployment; the MCP parent-process lookup currently supports Windows and Linux, not macOS.

Commands expose human-readable status through `Hint`; `CancellationToken` support is cooperative only for implementations that observe it. Commands and composites implement both `IDisposable` and `IAsyncDisposable`.

## Build and test from source

From the repository root:

```powershell
dotnet restore DevEnv.CommandLib.All.sln
dotnet build DevEnv.CommandLib.All.sln --configuration Release
dotnet test DevEnv.CommandLib.All.sln --configuration Release
```

The Azure DevOps pipeline also runs tests with coverage and publishes a NuGet package as a pipeline artifact. It does not push packages to NuGet.org automatically.

## NuGet package contents

`DevEnv.CommandLib.Core` packages the portable assembly at `lib/netstandard2.0/DevEnv.CommandLib.Core.dll`, plus the .NET Standard-compatible logging and async-interface dependencies declared in its project. `DevEnv.CommandLib` packages its integration assembly at `lib/net11.0/DevEnv.CommandLib.dll` and depends on `DevEnv.CommandLib.Core` plus the SQL client/management packages needed by its SQL command. Use NuGet packages rather than copying DLLs manually so NuGet can select compatible assets and resolve dependencies.

Each packable project uses its checked-in `.nuspec` as the package manifest; each package embeds this README. `dotnet pack` builds the project and uses the selected configuration and package version to locate assets and populate version/dependency tokens. Review the resulting `.nuspec` and `.nupkg` contents for every release. The repository URL and license metadata remain unset until the GitHub location and license are chosen; do not claim a license or repository URL that has not been approved.

For a local Release package build, use one identical package version for both projects and pack the core first:

```powershell
$packageVersion = "0.1.0"
dotnet build .\DevEnv.CommandLib.All.sln --configuration Release
dotnet pack .\DevEnv.CommandLib.Core\DevEnv.CommandLib.Core.csproj --configuration Release --no-build --no-restore -p:PackageVersion=$packageVersion --output .\artifacts\packages
dotnet pack .\DevEnv.CommandLib\DevEnv.CommandLib.csproj --configuration Release --no-build --no-restore -p:PackageVersion=$packageVersion --output .\artifacts\packages
```

The integration manifest pins `DevEnv.CommandLib.Core` to the same package version, so publish both packages together and with matching versions.

## Versioning and .NET compatibility

Package versions and .NET target framework versions are related but separate:

- **Package version:** use Semantic Versioning 2.0.0 (`MAJOR.MINOR.PATCH[-prerelease]`). `VersionPrefix` in the project is the release baseline; CI overrides it with `0.1.0-ci.<BuildId>` so CI artifacts are unique prereleases and are not stable releases.
- **Pre-1.0 API:** while the package is `0.x`, public APIs may change between minor versions. Increment the patch for compatible fixes, the minor for features or intentional pre-1.0 API changes, and use prerelease labels such as `-alpha.1` or `-rc.1` for evaluation builds. Declare `1.0.0` only when the public API and compatibility policy are ready to be supported.
- **Target framework:** `DevEnv.CommandLib.Core` contains `netstandard2.0` assets; the optional `DevEnv.CommandLib` integration package contains `net11.0` assets. `netstandard2.0` is a broad API compatibility contract, not a guarantee of compatibility with every past or future runtime: the consumer runtime must implement the contract, support the package's dependencies, and remain within its vendor support policy. NuGet versions do not encode runtime versions; NuGet chooses assets by target compatibility. A .NET 5+ application can use the core package, but cannot use the `net11.0` integration package unless its target is compatible.
- **Adding/removing frameworks:** adding a TFM can be a compatible package update when its implementation and dependencies build and pass tests for that TFM. Dropping a previously supported TFM is a compatibility change: communicate it and follow the package's SemVer policy. Keep framework support and dependency compatibility explicit in release notes.
- **Consumer pinning:** pin an exact package version in production (for example, `<PackageReference Include="DevEnv.CommandLib" Version="0.1.0" />`) and update deliberately after reviewing release notes. Do not use wildcard or floating versions for reproducible production builds.

Before making a public release:

1. Create the intended GitHub repository and add its approved URL to the package metadata.
2. Select a license, add its license file, and declare it in the package metadata.
3. Confirm that **Dineshbabu Sengottian** is the author name you want displayed publicly, and ensure the NuGet account that publishes the package is the intended owner.
4. Review the generated `.nuspec`, package contents, dependency list, version, and compatibility. Push the `.nupkg` to NuGet.org using an API key stored securely (for example, in an Azure DevOps secret variable or service connection). Never commit the key.

Pipeline packages are versioned `0.1.0-ci.<BuildId>` as prereleases for CI artifact identification. Both projects share the same package version so the integration package resolves the matching core package. For an evaluation release, choose an explicit version such as `0.1.0-alpha.1`; for a stable release, publish both packages at the intended stable version such as `0.1.0`. Example push command (replace the file name and provide `NUGET_API_KEY` from a secure environment variable):

```powershell
dotnet nuget push .\DevEnv.CommandLib.<version>.nupkg `
  --api-key $env:NUGET_API_KEY `
  --source https://api.nuget.org/v3/index.json
```

## Azure DevOps gated check-in

The repository includes an `azure-pipelines.yml` definition. Configure it as a required build validation on the protected target branch in the hosting service. In Azure Repos, configure this under **Project settings → Repositories → Policies → Build validation** (or the branch's **Branch policies** page), make it required, and set an appropriate expiration policy. The pipeline should pass before a pull request can complete.

If the source is moved to GitHub, configure the Azure Pipelines GitHub connection and require the pipeline's status check in GitHub branch protection/rulesets. YAML `pr:` triggers alone do not configure required checks or branch protection.

## Repository and support

The library project metadata does not currently declare a repository URL or license. Add approved source and support links, and select and declare a license, before publishing. No public support or compatibility policy has been established yet.
