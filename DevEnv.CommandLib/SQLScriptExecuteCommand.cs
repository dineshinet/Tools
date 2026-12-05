using System.Data;
using System.Security;
using System.Text;
using DevEnv.CommandLib.Attributes;
using DevEnv.CommandLib.Core;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Microsoft.SqlServer.Management.Common;
using Microsoft.SqlServer.Management.Smo;

namespace DevEnv.CommandLib
{
    /// <summary>
    /// Parameters for SQL script execution command with enhanced validation and security
    /// </summary>
    /// <param name="ConnectionString">The database connection string</param>
    /// <param name="RootPath">The root directory path containing SQL scripts</param>
    /// <param name="TransactionMode">Controls transaction behavior for script execution</param>
    /// <param name="TimeoutSeconds">Command timeout in seconds (default: 300)</param>
    /// <param name="DryRun">If true, validates scripts without executing them</param>
    public sealed record SqlScriptParameters(
        string ConnectionString,
        string RootPath,
        TransactionMode TransactionMode = TransactionMode.Individual,
        int TimeoutSeconds = 300,
        bool DryRun = false);

    /// <summary>
    /// Defines transaction behavior for SQL script execution
    /// </summary>
    public enum TransactionMode
    {
        /// <summary>Each script executes in its own transaction</summary>
        Individual,
        /// <summary>All scripts execute in a single transaction (rollback all on failure)</summary>
        Single,
        /// <summary>No explicit transaction management</summary>
        None
    }

    /// <summary>
    /// Executes SQL script files against a SQL Server connection with transaction options,
    /// progress hints, and logging.
    /// </summary>
    /// <remarks>
    /// SQL scripts execute with the permissions of the supplied SQL Server connection.
    /// Dry-run mode only reads the discovered files; it does not parse SQL, validate safety,
    /// or guarantee that execution will succeed.
    /// </remarks>
    [Alias(example: "execsql | <connectionString> | <scriptRootPath>", "ExecuteSQL", "ExecSQL", "SQLExec", "SQLScript")]
    public sealed class SqlScriptExecuteCommand : CommandBase<SqlScriptParameters>
    {
        #region Constants and Configuration

        private const string SQL_FILE_EXTENSION = "*.sql";
        private const long MAX_FILE_SIZE_BYTES = 50 * 1024 * 1024; // 50MB limit
        private const int MAX_PATH_LENGTH = 260; // Windows path limitation
        private const int DEFAULT_TIMEOUT_SECONDS = 300; // 5 minutes

        private static readonly string[] RestrictedPaths = GetRestrictedPaths();

        #endregion

        #region Fields and Properties

        private int _totalScripts;
        private int _executedScripts;
        private int _skippedScripts;
        private readonly List<string> _executionLog = new();
        private SqlTransaction? _globalTransaction;

        #endregion

        #region Constructor

        public SqlScriptExecuteCommand(ILogger? logger = null) : base("Executes SQL scripts in alphabetical assending order with security and transaction management.", false, logger) { }

        #endregion

        #region Parameter Initialization and Validation

        public override SqlScriptParameters InitializeAndGetParameter(CommandStringContext? commandContext)
        {
            try
            {
                var validatedParams = ValidateCommandContext(commandContext);
                var sanitizedParams = SanitizeAndValidateParameters(validatedParams);
                LogInfo($"Initialized SQL script execution with parameters: Connection=[MASKED], RootPath={sanitizedParams.RootPath}");
                return sanitizedParams;
            }
            catch (Exception ex)
            {
                LogError($"Parameter initialization failed: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Validates the command context and extracts basic parameters
        /// </summary>
        private (string ConnectionString, string RootPath) ValidateCommandContext(CommandStringContext? commandContext)
        {
            if (commandContext?.CommandParameters == null)
            {
                throw new ArgumentException("Command context and parameters are required");
            }

            if (commandContext.CommandParameters.Count < 2)
            {
                throw new ArgumentException("Both connection string and root path parameters are required. Usage: execsql | <connectionString> | <scriptRootPath>");
            }

            var connectionString = commandContext.CommandParameters.First();
            var rootPath = commandContext.CommandParameters.Last();

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new ArgumentException("Connection string cannot be null or empty", nameof(connectionString));
            }

            if (string.IsNullOrWhiteSpace(rootPath))
            {
                throw new ArgumentException("Root path cannot be null or empty", nameof(rootPath));
            }

            return (connectionString, rootPath);
        }

        /// <summary>
        /// Sanitizes and validates parameters with comprehensive security checks
        /// </summary>
        private SqlScriptParameters SanitizeAndValidateParameters((string ConnectionString, string RootPath) rawParams)
        {
            // Validate and sanitize connection string
            var connectionString = ValidateConnectionString(rawParams.ConnectionString);

            // Validate and sanitize root path
            var rootPath = ValidateAndSanitizePath(rawParams.RootPath);

            return new SqlScriptParameters(connectionString, rootPath);
        }

        /// <summary>
        /// Validates connection string format and security
        /// </summary>
        private string ValidateConnectionString(string connectionString)
        {
            try
            {
                // Parse to validate format
                var builder = new SqlConnectionStringBuilder(connectionString);

                // Security validations
                if (string.IsNullOrWhiteSpace(builder.DataSource))
                {
                    throw new ArgumentException("Data source must be specified in connection string");
                }

                if (string.IsNullOrWhiteSpace(builder.InitialCatalog))
                {
                    throw new ArgumentException("Initial catalog (database name) must be specified in connection string");
                }

                // Ensure secure connection practices
                if (!builder.IntegratedSecurity && string.IsNullOrWhiteSpace(builder.UserID))
                {
                    throw new ArgumentException("User ID must be specified when not using integrated security");
                }

                LogInfo($"Connection validated for server: {builder.DataSource}, database: {builder.InitialCatalog}");
                return builder.ConnectionString;
            }
            catch (ArgumentException ex)
            {
                LogError($"Connection string validation failed: {ex.Message}");
                throw new ArgumentException($"Invalid connection string: {ex.Message}", ex);
            }
            catch (Exception ex)
            {
                LogError($"Connection string parsing failed: {ex.Message}");
                throw new ArgumentException("Invalid connection string format", ex);
            }
        }

        /// <summary>
        /// Validates and sanitizes the root path with security checks
        /// </summary>
        private string ValidateAndSanitizePath(string rootPath)
        {
            try
            {
                // Remove dangerous characters and normalize
                var sanitizedPath = rootPath.Trim().Trim('"', '\'');

                // Resolve to full path to prevent directory traversal
                sanitizedPath = Path.GetFullPath(sanitizedPath);

                // Security checks
                if (OperatingSystem.IsWindows() && sanitizedPath.Length > MAX_PATH_LENGTH)
                {
                    throw new ArgumentException($"Path too long (max {MAX_PATH_LENGTH} characters): {sanitizedPath}");
                }

                if (RestrictedPaths.Any(restricted => IsSameOrDescendantPath(sanitizedPath, restricted)))
                {
                    throw new SecurityException($"Access to restricted path denied: {sanitizedPath}");
                }

                // Validate path exists
                if (!Directory.Exists(sanitizedPath))
                {
                    throw new DirectoryNotFoundException($"Root path does not exist: {sanitizedPath}");
                }

                LogInfo($"Root path validated: {sanitizedPath}");
                return sanitizedPath;
            }
            catch (Exception ex) when (!(ex is SecurityException || ex is DirectoryNotFoundException))
            {
                LogError($"Path validation failed: {ex.Message}");
                throw new ArgumentException($"Invalid root path: {ex.Message}", ex);
            }
        }

        private static string[] GetRestrictedPaths()
        {
            var paths = OperatingSystem.IsWindows()
                ? new[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                    Environment.GetFolderPath(Environment.SpecialFolder.System)
                }
                : new[] { "/bin", "/sbin", "/usr/bin", "/usr/sbin", "/etc", "/System", "/Library" };

            return paths.Where(path => !string.IsNullOrWhiteSpace(path))
                .Select(Path.GetFullPath)
                .ToArray();
        }

        private static bool IsSameOrDescendantPath(string path, string directory)
        {
            var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            var fullDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
            var comparison = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

            if (string.Equals(fullPath, fullDirectory, comparison))
                return true;

            return fullPath.StartsWith(fullDirectory + Path.DirectorySeparatorChar, comparison);
        }

        #endregion

        #region Core Execution Logic

        protected override Task CoreExecuteAsync(SqlScriptParameters parameter, CancellationToken cancellationToken)
        {
            _totalScripts = 0;
            _executedScripts = 0;
            _skippedScripts = 0;
            _executionLog.Clear();

            try
            {
                LogInfo("Starting SQL script execution");
                Hint = $"Connection: {MaskConnectionString(parameter.ConnectionString)}";

                // Pre-execution validation
                var scriptFiles = DiscoverAndValidateScripts(parameter.RootPath);
                _totalScripts = scriptFiles.Count;

                if (_totalScripts == 0)
                {
                    Hint = "No SQL scripts found to execute";
                    LogInfo("No SQL scripts found in the specified directory");
                    return Task.CompletedTask;
                }

                LogInfo($"Discovered {_totalScripts} SQL script(s) for execution");
                Hint = $"Found {_totalScripts} SQL script(s) to execute";

                if (parameter.DryRun)
                {
                    PerformDryRun(scriptFiles);
                    return Task.CompletedTask;
                }

                // Execute scripts with proper connection and transaction management
                ExecuteScriptsWithTransactionManagement(parameter, scriptFiles);

                // Final status
                var successMessage = $"Execution completed: {_executedScripts} executed, {_skippedScripts} skipped";
                Hint = successMessage;
                LogInfo(successMessage);
                return Task.CompletedTask;
            }
            catch (Exception ex)
            {
                LogError($"Script execution failed: {ex}");
                Hint = $"Script execution failed: {ex.Message}";
                return Task.FromException(ex);
            }
        }

        /// <summary>
        /// Discovers and validates all SQL scripts in the directory tree
        /// </summary>
        private List<string> DiscoverAndValidateScripts(string rootPath)
        {
            var scriptFiles = new List<string>();

            try
            {
                DiscoverScriptsRecursively(rootPath, scriptFiles);

                // Sort all scripts alphabetically for consistent execution order
                scriptFiles.Sort(StringComparer.OrdinalIgnoreCase);

                LogInfo($"Script discovery completed: {scriptFiles.Count} files found");
                return scriptFiles;
            }
            catch (Exception ex)
            {
                LogError($"Script discovery failed: {ex.Message}");
                throw new InvalidOperationException($"Failed to discover SQL scripts: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Recursively discovers SQL scripts with proper error handling
        /// </summary>
        private void DiscoverScriptsRecursively(string directoryPath, List<string> scriptFiles)
        {
            try
            {
                if (!Directory.Exists(directoryPath))
                {
                    LogWarning($"Directory not found: {directoryPath}");
                    return;
                }

                // Process subdirectories first
                var subdirectories = Directory.GetDirectories(directoryPath)
                    .OrderBy(dir => Path.GetFileName(dir), StringComparer.OrdinalIgnoreCase);

                foreach (var subdirectory in subdirectories)
                {
                    DiscoverScriptsRecursively(subdirectory, scriptFiles);
                }

                // Add SQL files from current directory
                var sqlFiles = Directory.GetFiles(directoryPath, SQL_FILE_EXTENSION)
                    .OrderBy(file => Path.GetFileName(file), StringComparer.OrdinalIgnoreCase);

                foreach (var sqlFile in sqlFiles)
                {
                    if (ValidateScriptFile(sqlFile))
                    {
                        scriptFiles.Add(sqlFile);
                    }
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                LogWarning($"Access denied to directory {directoryPath}: {ex.Message}");
            }
            catch (Exception ex)
            {
                LogError($"Error processing directory {directoryPath}: {ex.Message}");
            }
        }

        /// <summary>
        /// Validates a single script file for security and format
        /// </summary>
        private bool ValidateScriptFile(string filePath)
        {
            try
            {
                var fileInfo = new FileInfo(filePath);

                // Check file size
                if (fileInfo.Length > MAX_FILE_SIZE_BYTES)
                {
                    LogWarning($"Script file too large, skipping: {filePath} ({fileInfo.Length} bytes)");
                    return false;
                }

                // Basic content validation
                if (fileInfo.Length == 0)
                {
                    LogInfo($"Empty script file, skipping: {Path.GetFileName(filePath)}");
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                LogWarning($"Cannot validate script file {filePath}: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Performs a dry run to validate scripts without execution
        /// </summary>
        private void PerformDryRun(List<string> scriptFiles)
        {
            LogInfo("Dry run mode: reading script files without parsing or executing SQL");
            Hint = "Dry run mode: checking script file readability...";

            var validationErrors = new List<string>();

            foreach (var scriptFile in scriptFiles)
            {
                try
                {
                    File.ReadAllText(scriptFile);
                }
                catch (Exception ex)
                {
                    validationErrors.Add($"{Path.GetFileName(scriptFile)}: {ex.Message}");
                }
            }

            if (validationErrors.Any())
            {
                var errorMessage = $"Validation failed. Issues found:\n{string.Join("\n", validationErrors)}";
                LogError($"Dry run validation failed: {validationErrors.Count} issues found");
                throw new InvalidOperationException(errorMessage);
            }

            var successMessage = $"Dry run completed. {scriptFiles.Count} script file(s) were readable; SQL syntax and side effects were not checked.";
            Hint = successMessage;
            LogInfo(successMessage);
        }

        /// <summary>
        /// Executes scripts with proper transaction management
        /// </summary>
        private void ExecuteScriptsWithTransactionManagement(SqlScriptParameters parameter, List<string> scriptFiles)
        {
            using var connection = new SqlConnection(parameter.ConnectionString);

            try
            {
                connection.Open();
                LogInfo("Database connection established successfully");
                Hint = "Database connection established";

                switch (parameter.TransactionMode)
                {
                    case TransactionMode.Single:
                        ExecuteScriptsInSingleTransaction(connection, scriptFiles, parameter);
                        break;
                    case TransactionMode.Individual:
                        ExecuteScriptsInIndividualTransactions(connection, scriptFiles, parameter);
                        break;
                    case TransactionMode.None:
                        ExecuteScriptsWithoutTransactions(connection, scriptFiles, parameter);
                        break;
                }
            }
            catch (SqlException sqlEx)
            {
                LogError($"SQL connection/execution failed: {sqlEx.Message}");
                var errorMessage = $"Database error: {sqlEx.Message} (Error Number: {sqlEx.Number})";
                Hint = errorMessage;
                throw new InvalidOperationException(errorMessage, sqlEx);
            }
            catch (Exception ex)
            {
                LogError($"Script execution failed: {ex.Message}");
                Hint = $"Execution failed: {ex.Message}";
                throw;
            }
        }

        /// <summary>
        /// Executes all scripts in a single transaction (all or nothing)
        /// </summary>
        private void ExecuteScriptsInSingleTransaction(SqlConnection connection, List<string> scriptFiles, SqlScriptParameters parameter)
        {
            using var transaction = connection.BeginTransaction();
            _globalTransaction = transaction;

            try
            {
                LogInfo("Starting single transaction for all scripts");

                foreach (var scriptFile in scriptFiles)
                {
                    ExecuteSingleScript(scriptFile, connection, parameter, transaction);
                    ReportProgress();
                }

                transaction.Commit();
                LogInfo("Single transaction committed successfully");
            }
            catch (Exception)
            {
                try
                {
                    transaction.Rollback();
                    LogWarning("Single transaction rolled back due to error");
                    Hint = "Transaction rolled back due to error";
                }
                catch (Exception rollbackEx)
                {
                    LogError($"Rollback failed: {rollbackEx.Message}");
                }
                throw;
            }
            finally
            {
                _globalTransaction = null;
            }
        }

        /// <summary>
        /// Executes each script in its own transaction
        /// </summary>
        private void ExecuteScriptsInIndividualTransactions(SqlConnection connection, List<string> scriptFiles, SqlScriptParameters parameter)
        {
            LogInfo("Executing scripts with individual transactions");

            foreach (var scriptFile in scriptFiles)
            {
                using var transaction = connection.BeginTransaction();

                try
                {
                    ExecuteSingleScript(scriptFile, connection, parameter, transaction);
                    transaction.Commit();
                    ReportProgress();
                }
                catch (Exception)
                {
                    try
                    {
                        transaction.Rollback();
                        LogWarning($"Transaction rolled back for script: {Path.GetFileName(scriptFile)}");
                    }
                    catch (Exception rollbackEx)
                    {
                        LogError($"Rollback failed for {Path.GetFileName(scriptFile)}: {rollbackEx.Message}");
                    }

                    throw;
                }
            }
        }

        /// <summary>
        /// Executes scripts without explicit transaction management
        /// </summary>
        private void ExecuteScriptsWithoutTransactions(SqlConnection connection, List<string> scriptFiles, SqlScriptParameters parameter)
        {
            LogInfo("Executing scripts without explicit transaction management");

            foreach (var scriptFile in scriptFiles)
            {
                try
                {
                    ExecuteSingleScript(scriptFile, connection, parameter, null);
                    ReportProgress();
                }
                catch (Exception ex)
                {
                    LogError($"Script execution failed: {Path.GetFileName(scriptFile)}: {ex.Message}");
                    // Continue with next script or re-throw based on your requirements
                    throw new InvalidOperationException($"Script execution failed: {Path.GetFileName(scriptFile)}: {ex.Message}", ex);
                }
            }
        }

        /// <summary>
        /// Executes a single SQL script with comprehensive error handling
        /// </summary>
        private void ExecuteSingleScript(string filePath, SqlConnection connection, SqlScriptParameters parameter, SqlTransaction? transaction)
        {
            var fileName = Path.GetFileName(filePath);

            try
            {
                LogInfo($"Executing script: {fileName}");
                Hint = $"Executing: {fileName}";

                var script = LoadAndValidateScript(filePath);

                if (string.IsNullOrWhiteSpace(script))
                {
                    LogInfo($"Skipping empty script: {fileName}");
                    _skippedScripts++;
                    return;
                }

                ExecuteScriptContent(script, connection, transaction, parameter.TimeoutSeconds);

                _executedScripts++;
                LogInfo($"Successfully executed: {fileName}");
            }
            catch (Exception ex)
            {
                LogError($"Failed to execute script {fileName}: {ex.Message}");
                throw new InvalidOperationException($"Script execution failed: {fileName}: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Loads a script file for execution.
        /// </summary>
        private string LoadAndValidateScript(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    throw new FileNotFoundException($"Script file not found: {filePath}");
                }

                var script = File.ReadAllText(filePath, Encoding.UTF8);

                return script;
            }
            catch (Exception ex) when (!(ex is SecurityException || ex is FileNotFoundException))
            {
                throw new InvalidOperationException($"Failed to load script {filePath}: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Executes script content using SMO with proper error handling
        /// </summary>
        private void ExecuteScriptContent(string script, SqlConnection connection, SqlTransaction? transaction, int timeoutSeconds)
        {
            try
            {
                var serverConnection = new ServerConnection(connection);
                serverConnection.StatementTimeout = timeoutSeconds;

                // If we have a transaction, we need to split the script on GO statements
                // and execute each batch within the transaction, since SMO manages its own transactions
                if (transaction != null)
                {
                    var batches = SplitScriptIntoBatches(script);
                    foreach (var batch in batches)
                    {
                        if (!string.IsNullOrWhiteSpace(batch))
                        {
                            using var command = new SqlCommand(batch, connection, transaction)
                            {
                                CommandTimeout = timeoutSeconds
                            };
                            command.ExecuteNonQuery();
                        }
                    }
                }
                else
                {
                    // SMO handles GO statements natively when no transaction is needed
                    var server = new Server(serverConnection);
                    server.ConnectionContext.ExecuteNonQuery(script);
                }
            }
            catch (Exception ex)
            {
                LogError($"Script content execution failed: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Splits a SQL script into individual batches by GO statements
        /// </summary>
        private static List<string> SplitScriptIntoBatches(string script)
        {
            // Split on GO statements that are on their own line (standard batch separator)
            // Pattern matches GO optionally followed by a count, case-insensitive
            var batches = System.Text.RegularExpressions.Regex.Split(
                script,
                @"^\s*GO\s*(\d*)\s*$",
                System.Text.RegularExpressions.RegexOptions.Multiline | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            return batches
                .Where(batch => !string.IsNullOrWhiteSpace(batch) &&
                               !System.Text.RegularExpressions.Regex.IsMatch(batch.Trim(), @"^\d*$"))
                .ToList();
        }

        /// <summary>
        /// Reports execution progress
        /// </summary>
        private void ReportProgress()
        {
            if (_totalScripts > 0)
            {
                var progressPercentage = (int)((double)(_executedScripts + _skippedScripts) / _totalScripts * 100);
                Hint = $"Progress: {_executedScripts + _skippedScripts}/{_totalScripts} ({progressPercentage}%) - Executed: {_executedScripts}, Skipped: {_skippedScripts}";
            }
        }

        #endregion

        #region Security and Utility Methods

        /// <summary>
        /// Masks sensitive information in connection string for logging
        /// </summary>
        /// <param name="connectionString">Original connection string</param>
        /// <returns>Masked connection string safe for logging</returns>
        private static string MaskConnectionString(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return string.Empty;
            }

            try
            {
                var builder = new SqlConnectionStringBuilder(connectionString);

                // Mask password if present
                if (!string.IsNullOrEmpty(builder.Password))
                {
                    builder.Password = "***";
                }

                // Mask user ID if present and not using integrated security
                if (!builder.IntegratedSecurity && !string.IsNullOrEmpty(builder.UserID))
                {
                    builder.UserID = "***";
                }

                return builder.ConnectionString;
            }
            catch
            {
                // If parsing fails, return a generic masked version
                return "[Connection String - Sensitive Data Masked]";
            }
        }

        #endregion

        #region Logging Infrastructure

        /// <summary>
        /// Logs an informational message
        /// </summary>
        private void LogInfo(string message)
        {
            var logEntry = $"[INFO] {message}";
            _executionLog.Add(logEntry);
            Logger?.LogInformation("{Message}", message);
        }

        /// <summary>
        /// Logs a warning message
        /// </summary>
        private void LogWarning(string message)
        {
            var logEntry = $"[WARN] {message}";
            _executionLog.Add(logEntry);
            Logger?.LogWarning("{Message}", message);
        }

        /// <summary>
        /// Logs an error message
        /// </summary>
        private void LogError(string message)
        {
            var logEntry = $"[ERROR] {message}";
            _executionLog.Add(logEntry);
            Logger?.LogError("{Message}", message);
        }

        #endregion

        #region IDisposable Implementation Enhancement

        protected override void DisposeCommandResources()
        {
            _globalTransaction?.Dispose();

            if (_executionLog.Any())
                LogInfo($"Execution summary: Total={_totalScripts}, Executed={_executedScripts}, Skipped={_skippedScripts}");
        }

        #endregion
    }
}
