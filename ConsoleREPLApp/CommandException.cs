namespace ConsoleREPLApp
{
    /// <summary>
    /// Exception thrown when a command fails to execute.
    /// </summary>
    public class CommandException : Exception
    {
        public CommandException(string message) : base(message) { }
        public CommandException(string message, Exception innerException) : base(message, innerException) { }
    }
}
