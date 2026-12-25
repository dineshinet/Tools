namespace DevEnv.CommandLib.Core
{
    /// <summary>
    /// Context for parsing and holding command string and parameters.
    /// Parameters are cached at construction time to avoid repeated allocations.
    /// </summary>
    public record CommandStringContext
    {
        private readonly IReadOnlyList<string> _commandParts;
        private readonly IReadOnlyCollection<string> _commandParameters;

        public CommandStringContext(string commandString)
        {
            if (commandString is null)
                throw new ArgumentNullException(nameof(commandString));
            if (string.IsNullOrWhiteSpace(commandString))
                throw new ArgumentException("Value cannot be empty or whitespace.", nameof(commandString));

            _commandParts = commandString
                .Split(new[] { CommandConsts.CommandParameterDelimiterChar }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => !string.IsNullOrEmpty(x))
                .ToList()
                .AsReadOnly();

            _commandParameters = _commandParts.Count > 1
                ? _commandParts.Skip(1).ToArray()
                : Array.Empty<string>();
        }

        public string UserFriendlyCommand => _commandParts.Count > 0 ? _commandParts[0] : string.Empty;

        public IReadOnlyCollection<string> CommandParameters => _commandParameters;

        public string GetCommandString() =>
            string.Join($" {CommandConsts.CommandParameterDelimiterChar} ", _commandParts);
    }
}
