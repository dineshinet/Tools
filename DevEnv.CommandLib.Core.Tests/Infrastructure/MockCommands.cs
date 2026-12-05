using DevEnv.CommandLib.Core;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Tests.Infrastructure
{
    /// <summary>
    /// Mock command implementation for testing purposes.
    /// </summary>
    public class MockCommand : CommandBase<string?>
    {
        public bool WasExecuted { get; private set; }
        public string? LastParameter { get; private set; }
        public bool ShouldThrow { get; set; }
        public bool ShouldFailCanExecute { get; set; } // New flag to control CanExecute behavior separately
        public Exception? ExceptionToThrow { get; set; }
        public TimeSpan ExecutionDelay { get; set; } = TimeSpan.Zero;

        public MockCommand(string hint = "Mock command for testing", ILogger? logger = null)
            : base(hint, true, logger)
        {
        }

        protected override async Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default)
        {
            if (ExecutionDelay > TimeSpan.Zero)
            {
                await Task.Delay(ExecutionDelay, cancellationToken);
            }

            if (ShouldThrow)
            {
                throw ExceptionToThrow ?? new InvalidOperationException("Mock command configured to throw");
            }

            WasExecuted = true;
            LastParameter = parameter;
            Hint = $"Mock command executed successfully with parameter: {parameter ?? "null"}";
        }

        public override string? InitializeAndGetParameter(CommandStringContext? commandContext)
        {
            if (commandContext?.CommandParameters?.Any() == true)
            {
                return string.Join(" ", commandContext.CommandParameters);
            }
            return null;
        }

        protected override bool CanCoreExecute(string? parameter)
        {
            // Use ShouldFailCanExecute to control CanExecute behavior independently from execution behavior
            if (ShouldFailCanExecute)
            {
                return false;
            }

            return base.CanCoreExecute(parameter);
        }

        public void Reset()
        {
            WasExecuted = false;
            LastParameter = null;
            ShouldThrow = false;
            ShouldFailCanExecute = false;
            ExceptionToThrow = null;
            ExecutionDelay = TimeSpan.Zero;
        }
    }

    /// <summary>
    /// Mock command that always fails execution for testing error scenarios.
    /// </summary>
    public class FailingMockCommand : CommandBase<string?>
    {
        public bool WasExecuted { get; private set; }
        public string ErrorMessage { get; }

        public FailingMockCommand(string errorMessage = "Mock command failure", ILogger? logger = null)
            : base("Failing mock command for testing", true, logger)
        {
            ErrorMessage = errorMessage;
        }

        protected override Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default)
        {
            WasExecuted = true;
            throw new InvalidOperationException(ErrorMessage);
        }

        public override string? InitializeAndGetParameter(CommandStringContext? commandContext)
        {
            return commandContext?.CommandParameters?.FirstOrDefault();
        }

        protected override bool CanCoreExecute(string? parameter)
        {
            return base.CanCoreExecute(parameter);
        }
    }

    /// <summary>
    /// Mock command that takes a long time to execute for testing async and cancellation scenarios.
    /// </summary>
    public class SlowMockCommand : CommandBase<string?>
    {
        public bool WasExecuted { get; private set; }
        public bool WasCancelled { get; private set; }
        public TimeSpan ExecutionTime { get; set; } = TimeSpan.FromSeconds(1);

        public SlowMockCommand(TimeSpan? executionTime = null, ILogger? logger = null)
            : base("Slow mock command for testing", true, logger)
        {
            ExecutionTime = executionTime ?? TimeSpan.FromSeconds(1);
        }

        protected override async Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default)
        {
            try
            {
                await Task.Delay(ExecutionTime, cancellationToken);
                WasExecuted = true;
                Hint = "Slow command completed";
            }
            catch (OperationCanceledException)
            {
                WasCancelled = true;
                Hint = "Slow command was cancelled";
                throw;
            }
        }

        public override string? InitializeAndGetParameter(CommandStringContext? commandContext)
        {
            return commandContext?.CommandParameters?.FirstOrDefault();
        }

        public void Reset()
        {
            WasExecuted = false;
            WasCancelled = false;
        }
    }
}
