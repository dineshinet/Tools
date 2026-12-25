using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Core
{
    /// <summary>
    /// Base class for command collection builders, providing common functionality.
    /// Reduces code duplication across Queue, Stack, and List builders.
    /// </summary>
    /// <typeparam name="TBuilder">The concrete builder type for fluent API support.</typeparam>
    public abstract class CommandCollectionBuilderBase<TBuilder> where TBuilder : CommandCollectionBuilderBase<TBuilder>
    {
        protected string DefaultHint { get; }
        protected ILogger? Logger { get; }

        protected CommandCollectionBuilderBase(string defaultHint, ILogger? logger = null)
        {
            DefaultHint = defaultHint ?? throw new ArgumentNullException(nameof(defaultHint));
            Logger = logger;
        }

        /// <summary>
        /// Gets the number of commands currently in the builder.
        /// </summary>
        public abstract int Count { get; }

        /// <summary>
        /// Gets whether the builder is empty.
        /// </summary>
        public bool IsEmpty => Count == 0;

        /// <summary>
        /// Gets a read-only view of the commands in the builder.
        /// </summary>
        public abstract IReadOnlyCollection<CommandBase> Commands { get; }

        /// <summary>
        /// Checks if the specified command exists in the builder.
        /// </summary>
        /// <param name="command">The command to check for. Cannot be null.</param>
        /// <returns>True if the command exists, false otherwise.</returns>
        /// <exception cref="ArgumentNullException">Thrown when command is null.</exception>
        public abstract bool Contains(CommandBase command);

        /// <summary>
        /// Removes all commands from the builder.
        /// </summary>
        /// <returns>The current builder instance for method chaining.</returns>
        public abstract TBuilder Clear();

        /// <summary>
        /// Validates that a command is not null.
        /// </summary>
        /// <param name="command">The command to validate.</param>
        /// <exception cref="ArgumentNullException">Thrown when command is null.</exception>
        protected static void ValidateCommand(CommandBase command)
        {
            if (command is null)
                throw new ArgumentNullException(nameof(command));
        }

        /// <summary>
        /// Validates that a collection of commands is not null and contains no null elements.
        /// Materializes the enumerable to avoid double enumeration.
        /// </summary>
        /// <param name="commands">The commands to validate.</param>
        /// <param name="paramName">The parameter name for exception messages.</param>
        /// <returns>The materialized list of validated commands.</returns>
        /// <exception cref="ArgumentNullException">Thrown when commands is null or contains null elements.</exception>
        protected static IReadOnlyList<CommandBase> ValidateAndMaterialize(IEnumerable<CommandBase> commands, string paramName)
        {
            if (commands is null)
                throw new ArgumentNullException(paramName);

            var materialized = commands as IReadOnlyList<CommandBase> ?? commands.ToList();
            foreach (var command in materialized)
            {
                if (command is null)
                    throw new ArgumentNullException(paramName, "Commands collection cannot contain null elements.");
            }
            return materialized;
        }

        /// <summary>
        /// Builds and returns a new IDisposableCommand that executes all commands.
        /// </summary>
        /// <returns>A new RelatedStringParameterCommand containing all the commands.</returns>
        public virtual IDisposableCommand Build()
        {
            return new StringParameterCommand(DefaultHint, logger: Logger, Commands.ToArray());
        }

        /// <summary>
        /// Builds with execution options and returns a new IDisposableCommand.
        /// </summary>
        /// <param name="executeInParallel">Whether to execute commands in parallel.</param>
        /// <param name="stopOnFirstError">Whether to stop execution on first error.</param>
        /// <returns>A new RelatedStringParameterCommand with specified execution options.</returns>
        public virtual IDisposableCommand Build(bool executeInParallel, bool stopOnFirstError)
        {
            return new StringParameterCommand(DefaultHint, Commands.ToArray(), executeInParallel, stopOnFirstError, logger: Logger);
        }
    }

    /// <summary>
    /// Builder for creating command queues (FIFO execution order).
    /// </summary>
    public class CommandQueueBuilder : CommandCollectionBuilderBase<CommandQueueBuilder>
    {
        private readonly Queue<CommandBase> _commands = new();

        public CommandQueueBuilder(string defaultHint, ILogger? logger = null)
            : base(defaultHint, logger) { }

        /// <inheritdoc />
        public override int Count => _commands.Count;

        /// <inheritdoc />
        public override IReadOnlyCollection<CommandBase> Commands => _commands.ToArray();

        /// <inheritdoc />
        public override bool Contains(CommandBase command)
        {
            ValidateCommand(command);
            return _commands.Contains(command);
        }

        /// <inheritdoc />
        public override CommandQueueBuilder Clear()
        {
            _commands.Clear();
            return this;
        }

        /// <summary>
        /// Enqueues a command to the end of the queue.
        /// </summary>
        /// <param name="command">The command to enqueue. Cannot be null.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandQueueBuilder EnqueueCommand(CommandBase command)
        {
            ValidateCommand(command);
            _commands.Enqueue(command);
            return this;
        }

        /// <summary>
        /// Enqueues multiple commands to the queue in the order they appear.
        /// </summary>
        /// <param name="commands">The commands to enqueue.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandQueueBuilder EnqueueCommands(params CommandBase[] commands)
        {
            var validated = ValidateAndMaterialize(commands, nameof(commands));
            foreach (var command in validated)
            {
                _commands.Enqueue(command);
            }
            return this;
        }

        /// <summary>
        /// Enqueues multiple commands from an enumerable collection.
        /// </summary>
        /// <param name="commands">The commands to enqueue.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandQueueBuilder EnqueueCommands(IEnumerable<CommandBase> commands)
        {
            var validated = ValidateAndMaterialize(commands, nameof(commands));
            foreach (var command in validated)
            {
                _commands.Enqueue(command);
            }
            return this;
        }

        /// <summary>
        /// Dequeues and returns the command at the front of the queue.
        /// </summary>
        /// <returns>The command that was removed from the front of the queue.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the queue is empty.</exception>
        public CommandBase DequeueCommand()
        {
            if (_commands.Count == 0)
                throw new InvalidOperationException("Cannot dequeue from an empty queue.");
            return _commands.Dequeue();
        }

        /// <summary>
        /// Attempts to dequeue a command from the front of the queue.
        /// </summary>
        /// <param name="command">When this method returns, contains the dequeued command if successful; otherwise, null.</param>
        /// <returns>true if a command was successfully dequeued; otherwise, false.</returns>
        public bool TryDequeueCommand(out CommandBase? command)
        {
            if (_commands.Count == 0)
            {
                command = null;
                return false;
            }

            command = _commands.Dequeue();
            return true;
        }

        /// <summary>
        /// Returns the command at the front of the queue without removing it.
        /// </summary>
        /// <returns>The command at the front of the queue.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the queue is empty.</exception>
        public CommandBase PeekCommand()
        {
            if (_commands.Count == 0)
                throw new InvalidOperationException("Cannot peek at an empty queue.");
            return _commands.Peek();
        }

        /// <summary>
        /// Attempts to peek at the command at the front of the queue without removing it.
        /// </summary>
        /// <param name="command">When this method returns, contains the command at the front if successful; otherwise, null.</param>
        /// <returns>true if a command was successfully peeked; otherwise, false.</returns>
        public bool TryPeekCommand(out CommandBase? command)
        {
            if (_commands.Count == 0)
            {
                command = null;
                return false;
            }

            command = _commands.Peek();
            return true;
        }

        /// <summary>
        /// Removes all occurrences of the specified command from the queue.
        /// </summary>
        /// <param name="command">The command to remove. Cannot be null.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandQueueBuilder RemoveCommand(CommandBase command)
        {
            ValidateCommand(command);
            var remaining = _commands.Where(c => !ReferenceEquals(c, command)).ToArray();
            _commands.Clear();
            foreach (var c in remaining)
            {
                _commands.Enqueue(c);
            }
            return this;
        }

        /// <summary>
        /// Creates a copy of this queue builder with the same commands and hint.
        /// </summary>
        /// <returns>A new CommandQueueBuilder with the same commands.</returns>
        public CommandQueueBuilder Clone()
        {
            var clone = new CommandQueueBuilder(DefaultHint, Logger);
            foreach (var command in _commands)
            {
                clone._commands.Enqueue(command);
            }
            return clone;
        }
    }

    /// <summary>
    /// Builder for creating command stacks (LIFO execution order by default).
    /// </summary>
    public class CommandStackBuilder : CommandCollectionBuilderBase<CommandStackBuilder>
    {
        private readonly Stack<CommandBase> _commands = new();

        public CommandStackBuilder(string defaultHint, ILogger? logger = null)
            : base(defaultHint, logger) { }

        /// <inheritdoc />
        public override int Count => _commands.Count;

        /// <inheritdoc />
        public override IReadOnlyCollection<CommandBase> Commands => _commands.ToArray();

        /// <inheritdoc />
        public override bool Contains(CommandBase command)
        {
            ValidateCommand(command);
            return _commands.Contains(command);
        }

        /// <inheritdoc />
        public override CommandStackBuilder Clear()
        {
            _commands.Clear();
            return this;
        }

        /// <summary>
        /// Pushes a command onto the top of the stack.
        /// </summary>
        /// <param name="command">The command to push. Cannot be null.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandStackBuilder PushCommand(CommandBase command)
        {
            ValidateCommand(command);
            _commands.Push(command);
            return this;
        }

        /// <summary>
        /// Pushes multiple commands onto the stack in the order they appear.
        /// The last command in the array will be on top of the stack.
        /// </summary>
        /// <param name="commands">The commands to push.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandStackBuilder PushCommands(params CommandBase[] commands)
        {
            var validated = ValidateAndMaterialize(commands, nameof(commands));
            foreach (var command in validated)
            {
                _commands.Push(command);
            }
            return this;
        }

        /// <summary>
        /// Pushes multiple commands from an enumerable collection onto the stack.
        /// </summary>
        /// <param name="commands">The commands to push.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandStackBuilder PushCommands(IEnumerable<CommandBase> commands)
        {
            var validated = ValidateAndMaterialize(commands, nameof(commands));
            foreach (var command in validated)
            {
                _commands.Push(command);
            }
            return this;
        }

        /// <summary>
        /// Pops and returns the command from the top of the stack.
        /// </summary>
        /// <returns>The command that was removed from the top of the stack.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the stack is empty.</exception>
        public CommandBase PopCommand()
        {
            if (_commands.Count == 0)
                throw new InvalidOperationException("Cannot pop from an empty stack.");
            return _commands.Pop();
        }

        /// <summary>
        /// Attempts to pop a command from the top of the stack.
        /// </summary>
        /// <param name="command">When this method returns, contains the popped command if successful; otherwise, null.</param>
        /// <returns>true if a command was successfully popped; otherwise, false.</returns>
        public bool TryPopCommand(out CommandBase? command)
        {
            if (_commands.Count == 0)
            {
                command = null;
                return false;
            }

            command = _commands.Pop();
            return true;
        }

        /// <summary>
        /// Returns the command at the top of the stack without removing it.
        /// </summary>
        /// <returns>The command at the top of the stack.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the stack is empty.</exception>
        public CommandBase PeekCommand()
        {
            if (_commands.Count == 0)
                throw new InvalidOperationException("Cannot peek at an empty stack.");
            return _commands.Peek();
        }

        /// <summary>
        /// Attempts to peek at the command at the top of the stack without removing it.
        /// </summary>
        /// <param name="command">When this method returns, contains the command at the top if successful; otherwise, null.</param>
        /// <returns>true if a command was successfully peeked; otherwise, false.</returns>
        public bool TryPeekCommand(out CommandBase? command)
        {
            if (_commands.Count == 0)
            {
                command = null;
                return false;
            }

            command = _commands.Peek();
            return true;
        }

        /// <summary>
        /// Removes all occurrences of the specified command from the stack.
        /// </summary>
        /// <param name="command">The command to remove. Cannot be null.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandStackBuilder RemoveCommand(CommandBase command)
        {
            ValidateCommand(command);
            var remaining = _commands.Where(c => !ReferenceEquals(c, command)).Reverse().ToArray();
            _commands.Clear();
            foreach (var c in remaining)
            {
                _commands.Push(c);
            }
            return this;
        }

        /// <summary>
        /// Creates a copy of this stack builder with the same commands and hint.
        /// </summary>
        /// <returns>A new CommandStackBuilder with the same commands in the same order.</returns>
        public CommandStackBuilder Clone()
        {
            var clone = new CommandStackBuilder(DefaultHint, Logger);
            var reversed = _commands.Reverse().ToArray();
            foreach (var command in reversed)
            {
                clone._commands.Push(command);
            }
            return clone;
        }

        /// <summary>
        /// Builds and returns a new IDisposableCommand that executes all commands in FIFO order.
        /// This reverses the natural LIFO order of the stack.
        /// </summary>
        /// <returns>A new RelatedStringParameterCommand containing all the commands in reverse stack order.</returns>
        public IDisposableCommand BuildInFifoOrder()
        {
            return new StringParameterCommand(DefaultHint, logger: Logger, _commands.Reverse().ToArray());
        }

        /// <summary>
        /// Builds with execution options in FIFO order and returns a new IDisposableCommand.
        /// </summary>
        /// <param name="executeInParallel">Whether to execute commands in parallel.</param>
        /// <param name="stopOnFirstError">Whether to stop execution on first error.</param>
        /// <returns>A new RelatedStringParameterCommand with specified execution options in FIFO order.</returns>
        public IDisposableCommand BuildInFifoOrder(bool executeInParallel, bool stopOnFirstError)
        {
            return new StringParameterCommand(DefaultHint, _commands.Reverse().ToArray(), executeInParallel, stopOnFirstError, logger: Logger);
        }
    }

    /// <summary>
    /// Builder for creating command lists with random access capabilities.
    /// </summary>
    public class CommandBuilder : CommandCollectionBuilderBase<CommandBuilder>
    {
        private readonly List<CommandBase> _commands = [];

        public CommandBuilder(string defaultHint, ILogger? logger = null)
            : base(defaultHint, logger) { }

        /// <inheritdoc />
        public override int Count => _commands.Count;

        /// <inheritdoc />
        public override IReadOnlyCollection<CommandBase> Commands => _commands.AsReadOnly();

        /// <summary>
        /// Gets a read-only list view of the commands in the builder.
        /// </summary>
        public IReadOnlyList<CommandBase> CommandsList => _commands.AsReadOnly();

        /// <inheritdoc />
        public override bool Contains(CommandBase command)
        {
            ValidateCommand(command);
            return _commands.Contains(command);
        }

        /// <inheritdoc />
        public override CommandBuilder Clear()
        {
            _commands.Clear();
            return this;
        }

        /// <summary>
        /// Appends a command to the end of the command list.
        /// </summary>
        /// <param name="command">The command to append. Cannot be null.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandBuilder AppendCommand(CommandBase command)
        {
            ValidateCommand(command);
            _commands.Add(command);
            return this;
        }

        /// <summary>
        /// Removes the first occurrence of the specified command from the command list.
        /// </summary>
        /// <param name="command">The command to remove. Cannot be null.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandBuilder RemoveCommand(CommandBase command)
        {
            ValidateCommand(command);
            _commands.Remove(command);
            return this;
        }

        /// <summary>
        /// Inserts a command at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index at which to insert the command.</param>
        /// <param name="command">The command to insert. Cannot be null.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandBuilder InsertCommand(int index, CommandBase command)
        {
            ValidateCommand(command);
            if (index < 0 || index > _commands.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            _commands.Insert(index, command);
            return this;
        }

        /// <summary>
        /// Removes the command at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the command to remove.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandBuilder RemoveAt(int index)
        {
            if (index < 0 || index >= _commands.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            _commands.RemoveAt(index);
            return this;
        }

        /// <summary>
        /// Appends multiple commands to the command list.
        /// </summary>
        /// <param name="commands">The commands to append.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandBuilder AppendCommands(params CommandBase[] commands)
        {
            var validated = ValidateAndMaterialize(commands, nameof(commands));
            _commands.AddRange(validated);
            return this;
        }

        /// <summary>
        /// Appends multiple commands from an enumerable collection.
        /// </summary>
        /// <param name="commands">The commands to append.</param>
        /// <returns>The current builder instance for method chaining.</returns>
        public CommandBuilder AppendCommands(IEnumerable<CommandBase> commands)
        {
            var validated = ValidateAndMaterialize(commands, nameof(commands));
            _commands.AddRange(validated);
            return this;
        }
    }
}
