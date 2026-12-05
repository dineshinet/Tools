using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Core
{
    /// <summary>
    /// A composite command that accepts string parameters.
    /// </summary>
    public class StringParameterCommand : CompositeCommandBase<string?>
    {
        public override string? InitializeAndGetParameter(CommandStringContext? commandContext)
        {
            if (commandContext is null || !commandContext.CommandParameters.Any())
            {
                return null;
            }

            return string.Join(" ", commandContext.CommandParameters);
        }

        public StringParameterCommand(string defaultHint, ILogger? logger = null, params CommandBase[] dependentCommands)
            : base(defaultHint, logger: logger, dependentCommands) { }

        public StringParameterCommand(string defaultHint, CommandBase[] dependentCommands, bool executeInParallel, bool stopOnFirstError, ILogger? logger = null)
            : base(defaultHint, dependentCommands, executeInParallel, stopOnFirstError, logger: logger) { }
    }
}
