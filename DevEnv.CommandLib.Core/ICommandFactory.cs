using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Core
{
    /// <summary>
    /// Factory for creating command instances. Abstracts instantiation so callers
    /// (REPL, MCP handlers, tests) are not coupled to <see cref="Activator.CreateInstance"/>.
    /// </summary>
    public interface ICommandFactory
    {
        IDisposableCommand Create(Type commandType, ILogger? logger);

        bool CanCreate(Type commandType);
    }

    /// <summary>
    /// Default factory that creates command instances via <see cref="Activator.CreateInstance"/>.
    /// Commands must expose a constructor accepting a single <see cref="ILogger"/>? parameter.
    /// </summary>
    public sealed class DefaultCommandFactory : ICommandFactory
    {
        public IDisposableCommand Create(Type commandType, ILogger? logger)
        {
            if (commandType is null)
                throw new ArgumentNullException(nameof(commandType));

            if (CanCreate(commandType) is false)
            {
                throw new ArgumentException($"Cannot create instance of {commandType.Name}. Ensure the command is a non-abstract class implementing IDisposableCommand and has a constructor accepting ILogger?.", nameof(commandType));
            }

            return Activator.CreateInstance(commandType, logger) as IDisposableCommand
                ?? throw new InvalidOperationException(
                    $"Cannot create instance of {commandType.Name}. " +
                    "Ensure the command has a constructor accepting ILogger?.");
        }

        public bool CanCreate(Type commandType)
        {
            if (commandType is null)
                throw new ArgumentNullException(nameof(commandType));
            if (commandType.IsAbstract || !commandType.IsClass)
                return false;

            return (typeof(IDisposableCommand).IsAssignableFrom(commandType) && commandType.GetConstructor(new[] { typeof(ILogger) }) is not null);
        }
    }
}
