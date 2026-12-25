namespace ConsoleREPLApp
{
    /// <summary>
    /// Result of processing a single REPL command.
    /// <see cref="Success"/> and <see cref="Error"/> double as the process exit codes
    /// (0/1) when the app runs in single-command CLI mode.
    /// </summary>
    public enum ExitCode
    {
        /// <summary>The command completed successfully (process exit code 0 in CLI mode).</summary>
        Success = 0,

        /// <summary>The command failed (process exit code 1 in CLI mode).</summary>
        Error = 1,

        /// <summary>
        /// Internal control-flow value: the user asked to leave the REPL loop.
        /// Never returned to the OS — the process still exits with 0.
        /// </summary>
        Exit = 2
    }
}
