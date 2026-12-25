using System.Reflection;
using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.Attributes;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib
{
    /// <summary>
    /// Parameters for directory deletion command
    /// </summary>
    /// <param name="RootPath">The root directory path to start deletion from</param>
    /// <param name="ExcludePaths">Optional paths to exclude from deletion</param>
    public record DeleteDirectoriesParameters(string RootPath, string[]? ExcludePaths = null);

    /// <summary>
    /// Deletes output directories (Bin, Obj, DomainAssemblies, TestResults) recursively.       
    /// Provides safety checks to prevent deletion of application directories.
    /// </summary>
    [Alias(example: "Usage : Cleanup | D:\\MyProjects\\, Syntax : '<command>' | '<CommandParameter1>' | '<CommandParameter2> | ....'", names: ["DeleteOutputDirectories", "Clean", "CleanUp", "RemoveOutputDirectories", "CleanBinFolder", "CleanBin"])]
    public class DeleteOutputDirectoriesCommand : CommandBase<DeleteDirectoriesParameters>
    {
        private static readonly string[] TargetDirectories = ["Bin", "Obj", "DomainAssemblies", "TestResults"];

        /// <summary>
        /// Mutable holder for directory processing counters, scoped to a single CoreExecute invocation.
        /// Eliminates shared mutable instance state to avoid stale-state and thread-safety risks.
        /// </summary>
        private sealed class ProcessingCounters
        {
            public int DeletedCount;
            public int SkippedCount;
        }

        public DeleteOutputDirectoriesCommand(ILogger? logger = null) : base("Traverse in to sub folders and deletes program output directories like (Bin/Obj).",allowNullParameter:false, logger: logger) { }

        /// <summary>
        /// Cached project root path � resolved once by walking up from the entry assembly's directory
        /// until a target directory name (e.g., "bin") is found as a complete directory segment.
        /// The parent of that directory is the project root.
        /// </summary>
        private static readonly Lazy<string?> CachedApplicationRootPath = new(() =>
        {
            var location = Assembly.GetEntryAssembly()?.Location;
            if (string.IsNullOrEmpty(location))
                return null;

            var directory = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(location))!);

            // Walk up the directory tree looking for a target directory as a complete segment name.
            // e.g., for "C:\MyProject\bin\Debug\net10.0\App.dll" ? finds "bin" ? parent "C:\MyProject\"
            // This avoids the fragile string.Split("bin") approach that would incorrectly match
            // "bin" inside words like "cabinet" (C:\cabinet\... ? C:\ca...).
            while (directory is not null)
            {
                if (TargetDirectories.Contains(directory.Name, StringComparer.OrdinalIgnoreCase))
                {
                    return directory.Parent?.FullName;
                }
                directory = directory.Parent;
            }

            return null;
        });

        /// <summary>
        /// Cached system temp path - resolved once for reliable temp directory detection
        /// instead of a fragile <c>Contains("Temp")</c> check that could match unrelated
        /// directory names like "Template" or "Contemporary".
        /// </summary>
        private static readonly Lazy<string> CachedTempPath = new(() =>
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())));

        /// <summary>
        /// Determines whether the given full path is the system temp directory or one of its descendants.
        /// </summary>
        private static bool IsUnderTempPath(string fullPath)
        {
            return IsSameOrDescendantPath(fullPath, CachedTempPath.Value);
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

            var directoryPrefix = fullDirectory.EndsWith(Path.DirectorySeparatorChar)
                || fullDirectory.EndsWith(Path.AltDirectorySeparatorChar)
                ? fullDirectory
                : fullDirectory + Path.DirectorySeparatorChar;

            return fullPath.StartsWith(directoryPrefix, comparison);
        }

        /// <summary>
        /// Determines whether the target path must be protected from deletion.
        /// Uses <see cref="DirectoryInfo.Parent"/> traversal via <see cref="CachedApplicationRootPath"/>
        /// to find the project root reliably.
        /// </summary>
        /// <param name="targetPath">Path to check</param>
        /// <returns>True when the target is inside the application root or its safety cannot be established.</returns>
        private bool IsWithinApplicationPath(string targetPath)
        {
            try
            {
                var projectRoot = CachedApplicationRootPath.Value;
                if (projectRoot is null)
                {
                    Hint = "Could not determine the application root; refusing to delete output directories.";
                    return true;
                }

                var fullTargetPath = Path.GetFullPath(targetPath);

                // Allow deletion of directories under the system temp path - these are test/scratch
                // directories and should never be protected, even if they happen to be under the project root.
                if (IsUnderTempPath(fullTargetPath))
                {
                    return false;
                }

                var isWithinApp = IsSameOrDescendantPath(fullTargetPath, projectRoot);

                if (isWithinApp)
                {
                    Hint = $"Skipped current execution path: {targetPath}";
                }

                return isWithinApp;
            }
            catch (Exception ex)
            {
                Hint = $"Warning: Could not determine application path safety for {targetPath}: {ex.Message}";
                return true;
            }
        }

        protected override Task CoreExecuteAsync(DeleteDirectoriesParameters parameter, CancellationToken cancellationToken)
        {
            var rootPath = Path.TrimEndingDirectorySeparator(parameter.RootPath);

            // Resolve exclusions before traversal so invalid paths cannot be silently ignored.
            var resolvedExcludePaths = ResolveExcludePaths(parameter.ExcludePaths);

            var counters = new ProcessingCounters();

            try
            {
                Process(rootPath, resolvedExcludePaths, counters);
                Hint = $"Cleanup completed. Deleted: {counters.DeletedCount} directories, Skipped: {counters.SkippedCount} directories.";
                return Task.CompletedTask;
            }
            catch (Exception ex)
            {
                Hint = $"Cleanup failed: {ex.Message}";
                return Task.FromException(ex);
            }
        }

        /// <summary>
        /// Pre-resolves and validates every exclude path before recursion.
        /// </summary>
        private string[] ResolveExcludePaths(string[]? excludePaths)
        {
            if (excludePaths is not { Length: > 0 })
                return [];

            var resolved = new List<string>(excludePaths.Length);
            foreach (var path in excludePaths)
            {
                var fullPath = Path.GetFullPath(path);
                if (!Directory.Exists(fullPath))
                    throw new DirectoryNotFoundException($"Exclude path(s) do not exist: {path}");

                resolved.Add(fullPath);
            }
            return [.. resolved];
        }

        /// <summary>
        /// Recursively processes directories and deletes target directories
        /// </summary>
        /// <param name="rootPath">Current directory path to process</param>
        /// <param name="resolvedExcludePaths">Pre-resolved full paths to exclude from processing</param>
        /// <param name="counters">Mutable counters scoped to the current CoreExecute invocation</param>
        private void Process(string rootPath, string[] resolvedExcludePaths, ProcessingCounters counters)
        {
            if (!Directory.Exists(rootPath))
                return;

            // Check if this path should be excluded (using pre-resolved paths)
            var fullRootPath = Path.GetFullPath(rootPath);
            if (resolvedExcludePaths.Any(excludePath => IsSameOrDescendantPath(fullRootPath, excludePath)))
            {
                Hint = $"Skipped excluded path: {rootPath}";
                counters.SkippedCount++;
                return;
            }

            try
            {
                var directoryName = Path.GetFileName(rootPath);

                // Skip hidden directories early
                if (string.IsNullOrEmpty(directoryName) || directoryName.StartsWith('.'))
                {
                    return;
                }

                // Check if this is a target directory before recursing
                bool isTargetDirectory = TargetDirectories.Contains(directoryName, StringComparer.OrdinalIgnoreCase);

                if (isTargetDirectory)
                {
                    if (IsWithinApplicationPath(rootPath))
                    {
                        counters.SkippedCount++;
                        return; // Skip deletion if it's in the current application path
                    }

                    // Attempt to delete the directory
                    if (TryDeleteDirectory(rootPath))
                    {
                        counters.DeletedCount++;
                        return; // Don't recurse into deleted directory
                    }
                    else
                    {
                        counters.SkippedCount++;
                    }
                }

                // Recurse into subdirectories
                try
                {
                    var subdirectories = Directory.GetDirectories(rootPath).Where(x => !Path.GetFileName(x).StartsWith('.'));
                    foreach (var directory in subdirectories)
                    {
                        Process(directory, resolvedExcludePaths, counters);
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    Hint = $"Access denied to directory: {rootPath}";
                    counters.SkippedCount++;
                }
                catch (DirectoryNotFoundException)
                {
                    // Directory was deleted or moved during processing - this is not an error
                }
            }
            catch (Exception ex)
            {
                Hint = $"Error processing directory {rootPath}: {ex.Message}";
                counters.SkippedCount++;
            }
        }

        /// <summary>
        /// Attempts to delete a directory and handles common exceptions
        /// </summary>
        /// <param name="directoryPath">Path to directory to delete</param>
        /// <returns>True if deletion was successful, false otherwise</returns>
        private bool TryDeleteDirectory(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                return false;
            }

            try
            {
                // Remove read-only attributes if present
                RemoveReadOnlyAttributes(directoryPath);

                Directory.Delete(directoryPath, true);
                Hint = $"Deleted: {directoryPath}";
                return true;
            }
            catch (DirectoryNotFoundException)
            {
                // Directory already deleted
                return true;
            }
            catch (UnauthorizedAccessException ex)
            {
                Hint = $"Access denied - cannot delete: {directoryPath} ({ex.Message})";
                return false;
            }
            catch (IOException ex)
            {
                Hint = $"IO error - cannot delete: {directoryPath} ({ex.Message})";
                return false;
            }
            catch (Exception ex)
            {
                Hint = $"Failed to delete: {directoryPath} ({ex.Message})";
                return false;
            }
        }

        /// <summary>
        /// Removes read-only attributes from directory and its contents to enable deletion.
        /// Uses a single-pass enumeration via EnumerateFileSystemInfos for efficiency.
        /// </summary>
        /// <param name="directoryPath">Path to directory to process</param>
        private void RemoveReadOnlyAttributes(string directoryPath)
        {
            try
            {
                var directoryInfo = new DirectoryInfo(directoryPath);

                // Remove read-only attribute from the root directory itself
                if (directoryInfo.Attributes.HasFlag(FileAttributes.ReadOnly))
                {
                    directoryInfo.Attributes &= ~FileAttributes.ReadOnly;
                }

                // Single-pass: enumerate all files and subdirectories together
                foreach (var entry in directoryInfo.EnumerateFileSystemInfos("*", SearchOption.AllDirectories))
                {
                    if (entry.Attributes.HasFlag(FileAttributes.ReadOnly))
                    {
                        entry.Attributes &= ~FileAttributes.ReadOnly;
                    }
                }
            }
            catch (Exception ex)
            {
                // Attribute removal is best-effort � deletion might still succeed
                Logger?.LogDebug(ex, "Failed to remove read-only attributes from {DirectoryPath}", directoryPath);
            }
        }

        protected override bool CanCoreExecute(DeleteDirectoriesParameters parameter)
        {
            if (parameter == null)
            {
                Hint = "Parameter cannot be null";
                return false;
            }

            var targetPath = parameter.RootPath;

            if (string.IsNullOrWhiteSpace(targetPath))
            {
                Hint = "Root path cannot be null or empty";
                return false;
            }

            targetPath = Path.TrimEndingDirectorySeparator(targetPath);

            if (!Directory.Exists(targetPath))
            {
                Hint = $"Directory does not exist: {targetPath}";
                return false;
            }

            // Skip the application-path safety check for directories under the system temp path
            if (!IsUnderTempPath(Path.GetFullPath(targetPath)) && IsWithinApplicationPath(targetPath))
            {
                return false;
            }

            return TryValidateDirectoryAccess(targetPath, parameter);
        }

        /// <summary>
        /// Validates read access to the directory and delegates to the base CanCoreExecute.
        /// </summary>
        private bool TryValidateDirectoryAccess(string targetPath, DeleteDirectoriesParameters parameter)
        {
            try
            {
                Directory.GetDirectories(targetPath);
                return base.CanCoreExecute(parameter);
            }
            catch (UnauthorizedAccessException)
            {
                Hint = $"Access denied to directory: {targetPath}";
                return false;
            }
            catch (Exception ex)
            {
                Hint = $"Cannot access directory: {targetPath} ({ex.Message})";
                return false;
            }
        }

        public override DeleteDirectoriesParameters InitializeAndGetParameter(CommandStringContext? commandContext)
        {
            string rootPath;
            string[]? excludePaths = null;

            if (commandContext?.CommandParameters?.Any() == true)
            {
                var parameters = commandContext.CommandParameters.ToArray();
                rootPath = parameters[0].Normalize();

                // If there are additional parameters, treat them as exclude paths
                if (parameters.Length > 1)
                {
                    excludePaths = parameters.Skip(1)
                        .Where(path => !string.IsNullOrWhiteSpace(path))
                        .Select(path => path.Normalize())
                        .ToArray();

                    if (excludePaths.Length == 0)
                    {
                        excludePaths = null; // If all exclude paths were empty, set to null
                    }
                }
            }
            else
            {
                rootPath = Environment.CurrentDirectory;

                // Deleting under an implicit directory is an easy foot-gun when the process
                // is launched from an unexpected working directory — make the target explicit.
                Logger?.LogWarning(
                    "No path supplied; output directories will be deleted under the CURRENT directory: {RootPath}. " +
                    "Pass an explicit path to suppress this warning.", rootPath);
            }
            
            return new DeleteDirectoriesParameters(rootPath, excludePaths);
        }
    }
}
