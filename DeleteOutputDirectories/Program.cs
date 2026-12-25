// Standalone convenience wrapper around DeleteOutputDirectoriesCommand for double-click /
// shortcut use. The same command is available interactively (and with parameters) through
// ConsoleREPLApp via "CleanUp | <path>"; keep this exe parameterless and dead simple.
// It operates on the CURRENT WORKING DIRECTORY — run it from the folder you want cleaned.
using DevEnv.CommandLib;
using Microsoft.Extensions.Logging;

// Setup logger (console logger for demonstration)
using var loggerFactory = LoggerFactory.Create(builder =>
{
    builder
        .AddFilter("DevEnv.CommandLib.Commands", LogLevel.Information)
        .AddSimpleConsole(c => { c.IncludeScopes = false; c.SingleLine = true; });
});
var logger = loggerFactory.CreateLogger(String.Empty);

using var command = new DeleteOutputDirectoriesCommand(logger);
await command.ExecuteAsync();
Console.WriteLine("Press any key to exit...");
Console.ReadKey();
