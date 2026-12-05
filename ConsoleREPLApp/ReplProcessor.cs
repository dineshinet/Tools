using System.Reflection;
using DevEnv.CommandLib;
using DevEnv.CommandLib.Core;
using Microsoft.Extensions.Logging;

namespace ConsoleREPLApp
{
    /// <summary>
    /// Provides the main REPL (Read-Eval-Print Loop) processor for the development tools console application.
    /// Handles command initialization, user input, command execution, and help display.
    /// </summary>
    public class ReplProcessor
    {
        /// <summary>
        /// Dictionary keyed by each friendly name (case-insensitive) pointing to its command type.
        /// Replaces the prior <c>ConcurrentDictionary&lt;IEnumerable&lt;string&gt;, Type&gt;</c> whose
        /// key type had no content-based equality, making every lookup an O(N) linear scan despite
        /// the dictionary abstraction. A separate cache was also required; that is now unnecessary.
        /// </summary>
        private readonly Dictionary<string, Type> _commandByName;

        private readonly ICommandFactory _commandFactory;
        private readonly ILogger _logger;
        private readonly TextReader _input;
        private readonly TextWriter _output;
        private readonly Action _clearConsole;

        /// <summary>
        /// Initializes the processor with the available command types.
        /// </summary>
        /// <param name="logger">Logger used for all REPL output</param>
        /// <param name="commandTypes">Candidate command types discovered by the caller</param>
        /// <param name="commandFactory">Optional factory override; defaults to <see cref="DefaultCommandFactory"/></param>
        /// <param name="input">Optional input source; defaults to <see cref="Console.In"/>. Injectable for tests.</param>
        /// <param name="output">Optional prompt output target; defaults to <see cref="Console.Out"/>. Injectable for tests.</param>
        public ReplProcessor(ILogger logger, IEnumerable<Type> commandTypes, ICommandFactory? commandFactory = null,
            TextReader? input = null, TextWriter? output = null, Action? clearConsole = null)
        {
            _logger = logger;
            _commandFactory = commandFactory ?? new DefaultCommandFactory();
            _input = input ?? Console.In;
            _output = output ?? Console.Out;
            _clearConsole = clearConsole ?? Console.Clear;

            _commandByName = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);
            var registeredCount = 0;
            foreach (var type in commandTypes)
            {
                // Validate the factory contract at discovery time so a malformed command
                // surfaces as a startup warning instead of a runtime failure on first use.
                if (_commandFactory.CanCreate(type) is false)
                {
                    _logger.LogWarning(
                        "Command {CommandType} has no constructor accepting ILogger and was skipped.", type.Name);
                    continue;
                }

                registeredCount++;
                foreach (var name in type.GetAliasNames())
                    _commandByName[name] = type;
            }

            _logger.LogInformation("Loaded {CommandCount} commands ({NameCount} aliases).",
                registeredCount, _commandByName.Count);
        }

        /// <summary>
        /// Entry point for the REPL application. Initializes command mappings and starts the REPL loop.
        /// </summary>
        public static async Task<int> Main(string[] args)
        {
            using var loggerFactory = LoggerFactory.Create(builder =>
                builder.AddSimpleConsole(options =>
                {
                    options.IncludeScopes = false;
                    options.SingleLine = true;
                    options.ColorBehavior = Microsoft.Extensions.Logging.Console.LoggerColorBehavior.Enabled;
                }));

            var logger = loggerFactory.CreateLogger("REPL");

            try
            {              
                var commandTypes = typeof(DevEnv.CommandLib.CommandConsts).Assembly.GetTypes()
                    .Where(t => typeof(IDisposableCommand).IsAssignableFrom(t)
                                && !t.IsAbstract
                                && !t.IsInterface
                                && typeof(StringParameterCommand) != t)
                    .ToList();

                var repl = new ReplProcessor(logger, commandTypes);
                return await repl.RunAsync(args);
            }
            catch (Exception ex)
            {
                if (logger.IsEnabled(LogLevel.Critical))
                    logger.LogCritical("Fatal error during initialization: {ErrorMessage}", ex.Message);
                return 1;
            }
        }

        public async Task<int> RunAsync(string[] args)
        {
            var command = string.Join(DevEnv.CommandLib.Core.CommandConsts.CommandParameterDelimiterChar, args);
            var earlyExit = !string.IsNullOrWhiteSpace(command);

            // Ctrl+C cancels the command currently executing instead of killing the REPL;
            // a fresh source is created per command because a cancelled CTS cannot be reset.
            CancellationTokenSource? executionCts = null;
            void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;
                executionCts?.Cancel();
            }
            Console.CancelKeyPress += OnCancelKeyPress;

            try
            {
                if (!earlyExit)
                {
                    _logger.LogInformation("=== Development Tools REPL ===");
                    _logger.LogInformation("Type 'Exit' to quit, 'cls' to clear console, 'Help' for available commands. Ctrl+C cancels a running command.");
                }

                while (true)
                {
                    try
                    {
                        if (!earlyExit && !string.IsNullOrWhiteSpace(command)
                            && string.Equals(command, "cls", StringComparison.OrdinalIgnoreCase))
                        {
                            _logger.LogInformation("=== Development Tools REPL ===");
                            _logger.LogInformation("Type 'Exit' to quit, 'cls' to clear console, 'Help' for available commands. Ctrl+C cancels a running command.");
                        }

                        if (!earlyExit)
                        {
                            var next = await GetNextCommandAsync();
                            if (next is null)
                            {
                                // EOF on input (e.g. redirected stdin exhausted) — leave instead of spinning.
                                _logger.LogInformation("Input closed; exiting REPL.");
                                break;
                            }

                            command = next;
                            if (string.IsNullOrWhiteSpace(command))
                                continue;
                        }

                        executionCts = new CancellationTokenSource();
                        ExitCode result;
                        try
                        {
                            result = await ProcessCommandAsync(command, executionCts.Token);
                        }
                        finally
                        {
                            executionCts.Dispose();
                            executionCts = null;
                        }

                        if (result == ExitCode.Exit)
                            break;

                        if (result == ExitCode.Error && earlyExit)
                            return 1;

                        if (earlyExit)
                            break;
                    }
                    catch (OperationCanceledException)
                    {
                        _logger.LogWarning("Command cancelled.");
                        if (earlyExit)
                            return 1;
                    }
                    catch (CommandException ex)
                    {
                        if (_logger.IsEnabled(LogLevel.Error))
                            _logger.LogError("Command Error: {ErrorMessage}", ex.Message);
                        if (earlyExit)
                            return 1;
                    }
                    catch (Exception ex)
                    {
                        if (_logger.IsEnabled(LogLevel.Error))
                        {
                            _logger.LogError("Unexpected error: {ErrorMessage}", ex.Message);
                            _logger.LogError("Stack trace: {StackTrace}", ex.StackTrace);
                        }
                        if (earlyExit)
                            return 1;
                    }
                }
            }
            finally
            {
                Console.CancelKeyPress -= OnCancelKeyPress;
            }

            _logger.LogInformation("REPL session ended.");
            return 0;
        }

        /// <summary>Reads the next command line; null signals end of input.</summary>
        private async Task<string?> GetNextCommandAsync()
        {
            _output.Flush();
            _output.Write("> ");
            _output.Flush();
            return await _input.ReadLineAsync();
        }

        /// <summary>Processes a single command string; exposed for CLI mode and tests.</summary>
        public async Task<ExitCode> ProcessCommandAsync(string commandString, CancellationToken cancellationToken = default)
        {
            var commandContext = new CommandStringContext(commandString);

            // Strip help suffix once here so FindCommandType and the help branch share the same clean name.
            var userCommand = commandContext.UserFriendlyCommand;
            var isHelpRequest = userCommand.EndsWith("/?", StringComparison.Ordinal)
                             || userCommand.EndsWith("-?", StringComparison.Ordinal);
            if (isHelpRequest)
                userCommand = userCommand[..^2].Trim();

            if (_logger.IsEnabled(LogLevel.Information))
                _logger.LogInformation("Processing command: {UserCommand}", userCommand);

            // Built-in commands
            if (string.Equals(userCommand, "Exit", StringComparison.OrdinalIgnoreCase))
                return ExitCode.Exit;

            if (string.Equals(userCommand, "Help", StringComparison.OrdinalIgnoreCase))
            {
                ShowHelp();
                return ExitCode.Success;
            }

            if (string.Equals(userCommand, "cls", StringComparison.OrdinalIgnoreCase))
            {
                try { _clearConsole(); return ExitCode.Success; }
                catch (Exception ex)
                {
                    _logger.LogWarning("Failed to clear console: {Message}", ex.Message);
                    return ExitCode.Error;
                }
            }

            var commandType = FindCommandType(userCommand);
            if (commandType == null)
            {
                _logger.LogWarning("Error: Command '{UserCommand}' not found.", userCommand);
                _logger.LogInformation("Type 'Help' to see available commands and Type '<command>/?' (or) '<command>-?' to get specific command help.");
                return ExitCode.Error;
            }

            if (isHelpRequest)
            {
                if (_logger.IsEnabled(LogLevel.Information))
                    _logger.LogInformation("{Help}", commandType.GetHelp());
                return ExitCode.Success;
            }

            return await ExecuteCommandAsync(commandType, commandContext, cancellationToken);
        }

        private Type? FindCommandType(string cleanName)
        {
            return _commandByName.TryGetValue(cleanName, out var type) ? type : null;
        }

        private async Task<ExitCode> ExecuteCommandAsync(Type commandType, CommandStringContext commandContext, CancellationToken cancellationToken)
        {
            try
            {
                using var command = _commandFactory.Create(commandType, _logger);
                if (command.CanExecute(commandContext))
                {
                    await command.ExecuteAsync(commandContext, cancellationToken);

                    return ExitCode.Success;
                }
                return ExitCode.Error;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError("Command execution failed: {ErrorMessage}", ex.Message);
                throw new CommandException($"Failed to execute command '{commandContext.UserFriendlyCommand}'", ex);
            }
        }

        private void ShowHelp()
        {
            _logger.LogInformation("");
            _logger.LogInformation("=== Available Commands ===");
            _logger.LogInformation("");
            _logger.LogInformation("Built-in Commands : (Case insensitive)");
            _logger.LogInformation("  Exit - Exit the REPL");
            _logger.LogInformation("  Cls - Clear screen");
            _logger.LogInformation("  Help - Show this help message");

            if (_commandByName.Count > 0)
            {
                _logger.LogInformation("Custom Commands : (Case insensitive)");
                foreach (var name in _commandByName.Keys.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n))
                {
                    if (_logger.IsEnabled(LogLevel.Information))
                        _logger.LogInformation("  {CommandName}", name);
                }
            }
            else
            {
                _logger.LogInformation("No custom commands available.");
            }

            _logger.LogInformation("");
            _logger.LogInformation("Usage: <command> | <parameter1> | <parameter2> | ...");
            _logger.LogInformation("Example: CleanUp | C:\\MyProject");
            _logger.LogInformation("");
            _logger.LogInformation("Type <command>/? (or) <command>-? for specific command help.");
            _logger.LogInformation("");
        }
    }
}
