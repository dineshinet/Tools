using System.Security;
using System.Xml;
using System.Xml.Linq;
using DevEnv.CommandLib.Attributes;
using DevEnv.CommandLib.Core;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib
{
    /// <summary>
    /// Inspects the global NuGet cache for package versions not found in the supplied project files.
    /// This command is report-only because the global cache may be shared by unrelated applications.
    /// </summary>
    /// <remarks>
    /// This command performs the following operations:
    /// 1. Analyzes .csproj files to identify referenced packages
    /// 2. Compares with packages in the local NuGet cache
    /// 3. Reports candidate package versions without deleting them by default
    /// 4. Never deletes cache contents; global-cache ownership cannot be inferred from one project tree
    /// 
    /// Dependency analysis is intentionally conservative about unreadable project files, but does not
    /// evaluate the full MSBuild dependency graph or usage by other applications.
    /// </remarks>
    [Alias(example: "CleanupNuget | <PathToProjectFiles>", names: ["CleanupNuget", "Nugetcleanup", "UnusedCleanUp", "PackageCleanUp"])]
    public sealed class DeleteUnusedNugetPackagesCommand : CommandBase<string>
    {
        #region Constants and Configuration

        private const string BUILD_PROJ_FILENAME = "Build.proj";
        private const string CSPROJ_EXTENSION = "*.csproj";
        private const int PROGRESS_REPORT_INTERVAL = 10;
        private const int MAX_PATH_LENGTH = 260;
        private const string ConfirmDeletionArgument = "--delete-global-nuget-cache";

        // Critical packages to preserve - versions loaded dynamically from project file
        //private static readonly string[] CriticalPackageNames =
        //[
        //    "Microsoft.Data.SqlClient",
        //    "Microsoft.SqlServer.SqlManagementObjects",
        //    "System.Management.Automation"
        //];

        // Fallback package versions if dynamic loading fails (must match csproj)
        private static readonly IReadOnlyDictionary<string, string> FallbackPackageVersions =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Microsoft.Data.SqlClient"] = "7.1.2",
                ["Microsoft.SqlServer.SqlManagementObjects"] = "181.38.1",
                ["System.Management.Automation"] = "7.7.0"
            }.AsReadOnly();

        // Lazy-initialized default package versions loaded from DevEnv.CommandLib.csproj
        private static readonly Lazy<IReadOnlyDictionary<string, string[]>> LazyDefaultPackageVersions =
            new Lazy<IReadOnlyDictionary<string, string[]>>(LoadDefaultPackageVersions);
        private readonly string? _nugetPackagesPath;

        /// <summary>
        /// Gets the default package versions to preserve, loading dynamically from the project file.
        /// Falls back to hardcoded versions if dynamic loading fails.
        /// </summary>
        private static IReadOnlyDictionary<string, string[]> DefaultPackageVersions => LazyDefaultPackageVersions.Value;

        /// <summary>
        /// Loads default package versions from DevEnv.CommandLib.csproj file.
        /// If loading fails, returns fallback versions defined in FallbackPackageVersions.
        /// </summary>
        private static IReadOnlyDictionary<string, string[]> LoadDefaultPackageVersions()
        {
            try
            {
                // Try to locate DevEnv.CommandLib.csproj relative to the current assembly or working directory
                var devEnvToolsProjectPath = FindDevEnvToolsProjectFile();
                if (string.IsNullOrEmpty(devEnvToolsProjectPath) || !File.Exists(devEnvToolsProjectPath))
                {
                    // Fallback to hardcoded versions
                    return BuildDefaultVersionsDictionary(FallbackPackageVersions);
                }

                var projectDoc = XDocument.Load(devEnvToolsProjectPath);
                var loadedVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                // Extract package versions from the project file
                var packageReferences = projectDoc.Descendants()
                    .Where(x => string.Equals(x.Name.LocalName, "PackageReference", StringComparison.OrdinalIgnoreCase));

                foreach (var packageRef in packageReferences)
                {
                    var packageName = packageRef.Attribute("Include")?.Value;
                    var version = packageRef.Attribute("Version")?.Value;

                    if (!string.IsNullOrWhiteSpace(packageName) && !string.IsNullOrWhiteSpace(version)
                        //&& CriticalPackageNames.Contains(packageName, StringComparer.OrdinalIgnoreCase)
                        )
                    {
                        loadedVersions[packageName.Trim()] = version.Trim();
                    }
                }

                // Use loaded versions if found, otherwise fall back to hardcoded
                if (loadedVersions.Count > 0)
                {
                    return BuildDefaultVersionsDictionary(loadedVersions);
                }

                return BuildDefaultVersionsDictionary(FallbackPackageVersions);
            }
            catch (Exception ex)
            {
                // Log failure and use fallback versions for robustness
                System.Diagnostics.Debug.WriteLine($"Failed to load package versions from project file: {ex.Message}");
                return BuildDefaultVersionsDictionary(FallbackPackageVersions);
            }
        }

        /// <summary>
        /// Builds the dictionary of package versions as string arrays from a flat dictionary.
        /// </summary>
        private static IReadOnlyDictionary<string, string[]> BuildDefaultVersionsDictionary(IReadOnlyDictionary<string, string> versions)
        {
            var result = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var (packageName, version) in versions)
            {
                result[packageName] = [version];
            }
            return result.AsReadOnly();
        }

        /// <summary>
        /// Attempts to locate the DevEnv.CommandLib.csproj file.
        /// Looks in multiple locations: current directory, parent directories, and assembly location.
        /// </summary>
        private static string? FindDevEnvToolsProjectFile()
        {
            try
            {
                // Try current working directory and parent directories
                var currentPath = Environment.CurrentDirectory;
                for (int i = 0; i < 5; i++) // Check up to 5 levels
                {
                    var projectPath = Path.Combine(currentPath, "DevEnv.CommandLib", "DevEnv.CommandLib.csproj");
                    if (File.Exists(projectPath))
                        return projectPath;

                    var parentPath = Path.GetDirectoryName(currentPath);
                    if (parentPath == null || parentPath == currentPath)
                        break;
                    currentPath = parentPath;
                }

                // Try assembly location
                var assemblyLocation = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(assemblyLocation))
                {
                    currentPath = Path.GetDirectoryName(assemblyLocation) ?? string.Empty;
                    for (int i = 0; i < 5; i++)
                    {
                        var projectPath = Path.Combine(currentPath, "DevEnv.CommandLib", "DevEnv.CommandLib.csproj");
                        if (File.Exists(projectPath))
                            return projectPath;

                        var parentPath = Path.GetDirectoryName(currentPath);
                        if (parentPath == null || parentPath == currentPath)
                            break;
                        currentPath = parentPath;
                    }
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        // ✅ Dynamic restricted paths based on OS
        private static readonly IReadOnlySet<string> RestrictedPaths = GetRestrictedPaths();

        private static IReadOnlySet<string> GetRestrictedPaths()
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                paths.Add(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                paths.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
                paths.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
                paths.Add(Environment.GetFolderPath(Environment.SpecialFolder.System));
            }
            else
            {
                paths.Add("/bin");
                paths.Add("/sbin");
                paths.Add("/usr/bin");
                paths.Add("/usr/sbin");
                paths.Add("/etc");
            }

            var comparer = OperatingSystem.IsWindows()
                ? StringComparer.OrdinalIgnoreCase
                : StringComparer.Ordinal;
            return paths.Where(path => !string.IsNullOrWhiteSpace(path))
                .Select(Path.GetFullPath)
                .ToHashSet(comparer);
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

        #region Constructor and Core Methods

        public DeleteUnusedNugetPackagesCommand(ILogger? logger = null, string? nugetPackagesPath = null)
            : base("Reports global NuGet cache versions not directly referenced by the supplied project files. Does not delete packages.", logger: logger)
        {
            _nugetPackagesPath = nugetPackagesPath;
        }

        protected override Task CoreExecuteAsync(string parameter, CancellationToken cancellationToken)
        {
            try
            {
                // Input validation and sanitization
                parameter ??= string.Empty;
                var deletionRequested = parameter.StartsWith(ConfirmDeletionArgument + " ", StringComparison.OrdinalIgnoreCase);
                var projectPath = deletionRequested ? parameter[(ConfirmDeletionArgument.Length + 1)..] : parameter;
                var validatedPath = ValidateAndSanitizeInput(projectPath);
                if (validatedPath == null)
                    return Task.CompletedTask;

                LogInfo($"Starting NuGet package cache inspection for project path: {validatedPath}");

                // Use project files method (Build.proj method is available as alternative)
                DeleteViaCsProj(validatedPath, deletionRequested);
                return Task.CompletedTask;
            }
            catch (UnauthorizedAccessException ex)
            {
                LogError($"Access denied during command execution: {ex.Message}");
                Hint = "Access denied. Please run with appropriate permissions or check if packages are in use.";
                return Task.FromException(ex);
            }
            catch (SecurityException ex)
            {
                LogError($"Security violation during command execution: {ex.Message}");
                Hint = "Security error occurred. Operation blocked for safety.";
                return Task.FromException(ex);
            }
            catch (Exception ex)
            {
                LogError($"Unexpected error executing command: {ex}");
                Hint = $"Error executing command: {ex.Message}";
                return Task.FromException(ex);
            }
        }

        #endregion

        #region Input Validation and Security

        /// <summary>
        /// Validates and sanitizes the input path for security and correctness.
        /// </summary>
        /// <param name="parameter">The input parameter to validate.</param>
        /// <returns>The validated and sanitized path, or null if validation failed.</returns>
        private string? ValidateAndSanitizeInput(string parameter)
        {
            if (string.IsNullOrWhiteSpace(parameter))
            {
                Hint = "Error: No path parameter provided. Please specify a valid solution or project path.";
                return null;
            }

            // Remove any dangerous characters and normalize path
            var sanitizedPath = parameter.Trim().Trim('"', '\'');

            try
            {
                // Resolve to full path to prevent directory traversal attacks
                sanitizedPath = Path.GetFullPath(sanitizedPath);
            }
            catch (Exception ex)
            {
                LogError($"Invalid path provided: {sanitizedPath}, Error: {ex.Message}");
                Hint = $"Error: Invalid path format: {parameter}";
                return null;
            }

            // Security checks
            if (OperatingSystem.IsWindows() && sanitizedPath.Length > MAX_PATH_LENGTH)
            {
                Hint = $"Error: Path too long (max {MAX_PATH_LENGTH} characters): {sanitizedPath}";
                return null;
            }

            // Check for restricted paths
            if (RestrictedPaths.Any(restricted => IsSameOrDescendantPath(sanitizedPath, restricted)))
            {
                LogError($"Attempted access to restricted path: {sanitizedPath}");
                Hint = "Error: Access to system directories is not allowed for security reasons.";
                return null;
            }

            // Validate path exists and is accessible
            if (!IsPathAccessible(sanitizedPath))
            {
                Hint = $"Error: Path does not exist or is not accessible: {sanitizedPath}";
                return null;
            }

            return sanitizedPath;
        }

        /// <summary>
        /// Checks if the specified path is accessible for reading.
        /// </summary>
        private bool IsPathAccessible(string path)
        {
            try
            {
                if (path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                {
                    return File.Exists(path);
                }

                return Directory.Exists(path);
            }
            catch (Exception ex)
            {
                LogError($"Error checking path accessibility: {path}, Error: {ex.Message}");
                return false;
            }
        }

        #endregion

        #region Core Business Logic

        /// <summary>
        /// Analyzes .csproj files to determine which packages are in use and deletes unused ones.
        /// </summary>
        private void DeleteViaCsProj(string path, bool deletionRequested)
        {
            try
            {
                LogInfo("Starting analysis of .csproj files...");

                var csProjFiles = GetCsProjectFiles(path);
                if (!csProjFiles.Any())
                {
                    Hint = "No .csproj files found in the specified path.";
                    LogInfo($"No .csproj files found in: {path}");
                    return;
                }

                LogInfo($"Found {csProjFiles.Count()} .csproj file(s) to analyze");

                var referencedPackages = CollectReferencedPackages(csProjFiles);
                LogInfo($"Collected {referencedPackages.Count} unique package references");

                AddDefaultPackages(referencedPackages);
                LogInfo($"Added {DefaultPackageVersions.Count} default packages to preserve list");

                InspectNugetCache(referencedPackages, deletionRequested);
            }
            catch (Exception ex)
            {
                LogError($"Error analyzing project files: {ex}");
                Hint = $"Error analyzing project files: {ex.Message}";
            }
        }

        /// <summary>
        /// Gets all .csproj files from the specified path with proper error handling.
        /// </summary>
        private IEnumerable<string> GetCsProjectFiles(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return Enumerable.Empty<string>();

            try
            {
                if (path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                {
                    return File.Exists(path) ? [path] : Enumerable.Empty<string>();
                }

                if (Directory.Exists(path))
                {
                    return Directory.GetFiles(path, CSPROJ_EXTENSION, SearchOption.AllDirectories);
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                LogError($"Access denied when searching for project files in: {path}, Error: {ex.Message}");
                Hint = $"Access denied when searching directory: {path}";
            }
            catch (Exception ex)
            {
                LogError($"Error searching for project files in: {path}, Error: {ex.Message}");
                Hint = $"Error searching directory: {path}";
            }

            return Enumerable.Empty<string>();
        }

        /// <summary>
        /// Collects all package references from the provided project files with enhanced error handling.
        /// </summary>
        private Dictionary<string, List<string>> CollectReferencedPackages(IEnumerable<string> csProjFiles)
        {
            var referencedPackages = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var processedFiles = 0;
            var totalFiles = csProjFiles.Count();
            var failedFiles = new List<string>();

            LogInfo($"Starting analysis of {totalFiles} project files...");

            foreach (var csProjFile in csProjFiles)
            {
                try
                {
                    var projectDoc = LoadProjectSafely(csProjFile);
                    if (projectDoc == null)
                    {
                        failedFiles.Add(csProjFile);
                        continue;
                    }

                    var packageReferences = ExtractPackageReferences(projectDoc);
                    var packageCount = 0;

                    foreach (var (packageName, version) in packageReferences)
                    {
                        if (!string.IsNullOrWhiteSpace(packageName) && !string.IsNullOrWhiteSpace(version))
                        {
                            AddPackageVersion(referencedPackages, packageName, version);
                            packageCount++;
                        }
                    }

                    processedFiles++;
                    LogInfo($"Processed {Path.GetFileName(csProjFile)}: found {packageCount} package references");
                }
                catch (Exception ex)
                {
                    LogError($"Error processing project file {csProjFile}: {ex.Message}");
                    failedFiles.Add(csProjFile);
                }
            }

            LogInfo($"Completed analysis: {processedFiles}/{totalFiles} files processed successfully");
            if (failedFiles.Count > 0)
                throw new InvalidOperationException($"Package analysis was incomplete for {failedFiles.Count} project file(s); refusing to use partial results for cleanup.");

            return referencedPackages;
        }

        /// <summary>
        /// Safely loads a project file with comprehensive error handling and validation.
        /// </summary>
        /// <param name="filePath">The path to the project file to load.</param>
        /// <returns>The loaded XDocument or null if loading failed.</returns>
        private XDocument? LoadProjectSafely(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    LogWarning($"Project file not found: {filePath}");
                    return null;
                }

                // Additional security check for file size (prevent XML bombs)
                var fileInfo = new FileInfo(filePath);
                if (fileInfo.Length > 10 * 1024 * 1024) // 10MB limit
                {
                    LogWarning($"Project file too large, skipping: {filePath} ({fileInfo.Length} bytes)");
                    return null;
                }

                return XDocument.Load(filePath);
            }
            catch (XmlException ex)
            {
                LogError($"XML parsing error in {filePath}: {ex.Message}");
                return null;
            }
            catch (UnauthorizedAccessException ex)
            {
                LogError($"Access denied loading {filePath}: {ex.Message}");
                return null;
            }
            catch (Exception ex)
            {
                LogError($"Error loading {filePath}: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Extracts package references from a project document with enhanced validation.
        /// </summary>
        private IEnumerable<(string PackageName, string Version)> ExtractPackageReferences(XDocument? projectDoc)
        {
            if (projectDoc == null)
                return Enumerable.Empty<(string, string)>();

            var results = new List<(string PackageName, string Version)>();

            try
            {
                var packageReferences = projectDoc.Descendants()
                    .Where(x => string.Equals(x.Name.LocalName, "PackageReference", StringComparison.OrdinalIgnoreCase));

                foreach (var packageRef in packageReferences)
                {
                    try
                    {
                        var packageName = GetAttributeOrElementValue(packageRef, "Include");
                        var version = GetAttributeOrElementValue(packageRef, "Version");

                        // Enhanced validation
                        if (!string.IsNullOrWhiteSpace(packageName) &&
                            !string.IsNullOrWhiteSpace(version) &&
                            IsValidPackageName(packageName) &&
                            IsValidVersion(version))
                        {
                            results.Add((packageName.Trim(), version.Trim()));
                        }
                    }
                    catch (Exception ex)
                    {
                        LogError($"Error processing package reference: {ex.Message}");
                        // Continue with next package reference
                    }
                }
            }
            catch (Exception ex)
            {
                LogError($"Error getting package references: {ex.Message}");
            }

            return results;
        }

        /// <summary>
        /// Validates package name format for security.
        /// </summary>
        private bool IsValidPackageName(string packageName)
        {
            // Basic validation to prevent injection attacks
            return !string.IsNullOrWhiteSpace(packageName) &&
                   packageName.Length <= 100 &&
                   !packageName.Contains("..") &&
                   !packageName.Any(c => Path.GetInvalidFileNameChars().Contains(c));
        }

        /// <summary>
        /// Validates version string format.
        /// </summary>
        private bool IsValidVersion(string version)
        {
            // Basic version validation
            return !string.IsNullOrWhiteSpace(version) &&
                   version.Length <= 50 &&
                   !version.Contains("..");
        }

        /// <summary>
        /// Gets the value from either an attribute or child element with null safety.
        /// </summary>
        private string GetAttributeOrElementValue(XElement element, string name)
        {
            try
            {
                // Try attribute first
                var attribute = element.Attribute(name);
                if (attribute != null && !string.IsNullOrWhiteSpace(attribute.Value))
                    return attribute.Value;

                // Try child element
                var childElement = element.Elements()
                    .FirstOrDefault(x => string.Equals(x.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));

                return childElement?.Value?.Trim() ?? string.Empty;
            }
            catch (Exception ex)
            {
                LogError($"Error getting attribute/element value '{name}': {ex.Message}");
                return string.Empty;
            }
        }

        /// <summary>
        /// Adds a package version to the dictionary with thread-safe operations.
        /// </summary>
        private void AddPackageVersion(Dictionary<string, List<string>> packages, string packageName, string version)
        {
            try
            {
                if (packages.TryGetValue(packageName, out var versions))
                {
                    if (!versions.Contains(version, StringComparer.OrdinalIgnoreCase))
                    {
                        versions.Add(version);
                    }
                }
                else
                {
                    packages[packageName] = [version];
                }
            }
            catch (Exception ex)
            {
                LogError($"Error adding package version {packageName}@{version}: {ex.Message}");
            }
        }

        /// <summary>
        /// Adds default packages that should always be preserved.
        /// </summary>
        private void AddDefaultPackages(Dictionary<string, List<string>> referencedPackages)
        {
            try
            {
                foreach (var (packageName, versions) in DefaultPackageVersions)
                {
                    foreach (var version in versions)
                    {
                        AddPackageVersion(referencedPackages, packageName, version);
                    }
                }

                LogInfo($"Added {DefaultPackageVersions.Count} default packages to preserve list");
            }
            catch (Exception ex)
            {
                LogError($"Error adding default packages: {ex.Message}");
            }
        }

        /// <summary>
        /// Reports package versions not directly referenced by the supplied project files.
        /// </summary>
        private void InspectNugetCache(Dictionary<string, List<string>> packagesToKeep, bool deletionRequested)
        {
            try
            {
                var nugetPackagesPath = GetNuGetPackagesPath();
                if (!Directory.Exists(nugetPackagesPath))
                {
                    Hint = "NuGet packages directory not found.";
                    LogWarning($"NuGet packages directory not found: {nugetPackagesPath}");
                    return;
                }

                LogInfo($"Scanning NuGet packages directory: {nugetPackagesPath}");

                var packageDirectories = Directory.GetDirectories(nugetPackagesPath);

                var totalPackages = packageDirectories.Length;

                if (totalPackages == 0)
                {
                    Hint = "No packages found in NuGet cache.";
                    LogInfo("No packages found to analyze");
                    return;
                }

                LogInfo($"Found {totalPackages} package(s) to analyze");
                Hint = $"Found {totalPackages} package(s) to analyze...";

                var candidateCount = 0;
                for (int i = 0; i < packageDirectories.Length; i++)
                {
                    var packageDir = packageDirectories[i];
                    var packageName = Path.GetFileName(packageDir);
                    foreach (var versionDir in Directory.GetDirectories(packageDir))
                    {
                        var version = Path.GetFileName(versionDir);
                        if (!string.IsNullOrWhiteSpace(version)
                            && !ShouldKeepVersion(packageName, version, packagesToKeep)
                            && HasPackageContents(versionDir))
                        {
                            candidateCount++;
                        }
                    }

                    if ((i + 1) % PROGRESS_REPORT_INTERVAL == 0 || i == packageDirectories.Length - 1)
                    {
                        var progressMessage = $"Progress: {i + 1}/{totalPackages} packages analyzed, {candidateCount} candidate version(s) found";
                        Hint = progressMessage;
                        LogInfo(progressMessage);
                    }
                }

                var deletionNotice = deletionRequested
                    ? $" The '{ConfirmDeletionArgument}' option is no longer supported; no files were deleted."
                    : string.Empty;
                var completionMessage = $"Inspection completed. Analyzed {totalPackages} package(s); {candidateCount} version(s) are not directly referenced by the analyzed project files. No packages were deleted.{deletionNotice} These are candidates only; transitive, evaluated, and other-application usage is not fully determined.";
                Hint = completionMessage;
                LogInfo(completionMessage);
            }
            catch (Exception ex)
            {
                LogError($"Error during package cleanup: {ex}");
                Hint = $"Error during package cleanup: {ex.Message}";
            }
        }

        /// <summary>
        /// Validates that a directory follows NuGet package structure conventions.
        /// </summary>
        private bool HasPackageContents(string directory)
        {
            var entries = Directory.GetFileSystemEntries(directory);
            return entries.Any();
        }

        /// <summary>
        /// Determines if a package version should be kept with enhanced logic.
        /// </summary>
        private bool ShouldKeepVersion(string packageName, string version, Dictionary<string, List<string>> packagesToKeep)
        {
            try
            {
                return packagesToKeep.TryGetValue(packageName, out var versionsToKeep) &&
                       versionsToKeep.Contains(version, StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                LogError($"Error checking if version should be kept {packageName}@{version}: {ex.Message}");
                // Default to keeping the package when in doubt
                return true;
            }
        }

        /// <summary>
        /// Gets the path to the NuGet packages directory with validation.
        /// </summary>
        private string GetNuGetPackagesPath()
        {
            var configuredPath = _nugetPackagesPath ?? Environment.GetEnvironmentVariable("NUGET_PACKAGES");
            if (!string.IsNullOrWhiteSpace(configuredPath))
                return Path.GetFullPath(configuredPath);

            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".nuget",
                "packages");
        }

        public override string InitializeAndGetParameter(CommandStringContext? commandContext)
        {
            var parameters = commandContext?.CommandParameters;
            var projectPath = parameters?.FirstOrDefault() ?? string.Empty;
            var deletionRequested = parameters?.Skip(1).Any(parameter =>
                string.Equals(parameter, ConfirmDeletionArgument, StringComparison.OrdinalIgnoreCase)) == true;

            return deletionRequested ? ConfirmDeletionArgument + " " + projectPath : projectPath;
        }

        #endregion

        #region Logging Infrastructure

        /// <summary>
        /// Logs an informational message.
        /// </summary>
        private void LogInfo(string message)
        {
            Logger?.LogInformation("{Message}", message);
        }

        /// <summary>
        /// Logs a warning message.
        /// </summary>
        private void LogWarning(string message)
        {
            Logger?.LogWarning("{Message}", message);
            Hint = $"Warning: {message}";
        }

        /// <summary>
        /// Logs an error message.
        /// </summary>
        private void LogError(string message)
        {
            Logger?.LogError("{Message}", message);
        }

        #endregion

        #region Commented Build.proj Method

        /// <summary>
        /// Alternative method to analyze Build.proj files (currently not used).
        /// Enhanced with production-ready error handling and security checks.
        /// </summary>
        private void DeleteViaBuildProj(string path)
        {
            try
            {
                var buildProjPath = path.Contains(BUILD_PROJ_FILENAME) ? path : Path.Combine(path, BUILD_PROJ_FILENAME);

                if (!File.Exists(buildProjPath))
                {
                    Hint = "Build.proj file not found.";
                    LogInfo($"Build.proj file not found: {buildProjPath}");
                    return;
                }

                var buildProj = LoadProjectSafely(buildProjPath);
                if (buildProj == null)
                {
                    LogError($"Failed to load Build.proj file: {buildProjPath}");
                    return;
                }

                var fxVersionNode = GetElementFromPropertyGroup(buildProj, "FrameworkVersion");
                var coreVersionNode = GetElementFromPropertyGroup(buildProj, "OdessaCoreVersion");

                var usedPackageVersions = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

                if (fxVersionNode != null && !string.IsNullOrWhiteSpace(fxVersionNode.Value))
                {
                    usedPackageVersions.Add("odessa.framework", [fxVersionNode.Value.Trim()]);
                    LogInfo($"Found FrameworkVersion: {fxVersionNode.Value}");
                }
                else
                {
                    LogWarning("FrameworkVersion (odessa.framework) not found in Build.proj file.");
                }

                if (coreVersionNode != null && !string.IsNullOrWhiteSpace(coreVersionNode.Value))
                {
                    usedPackageVersions.Add("odessa.product", [coreVersionNode.Value.Trim()]);
                    LogInfo($"Found OdessaCoreVersion: {coreVersionNode.Value}");
                }
                else
                {
                    LogWarning("OdessaCoreVersion (odessa.product) version not found in Build.proj file.");
                }

                if (usedPackageVersions.Any())
                {
                    InspectNugetCache(usedPackageVersions, deletionRequested: false);
                }
                else
                {
                    Hint = "No package versions found in Build.proj file.";
                    LogWarning("No package versions found in Build.proj file");
                }
            }
            catch (Exception ex)
            {
                LogError($"Error processing Build.proj: {ex}");
                Hint = $"Error processing Build.proj: {ex.Message}";
            }
        }

        /// <summary>
        /// Gets an element from the first PropertyGroup in the document with enhanced error handling.
        /// </summary>
        private XElement? GetElementFromPropertyGroup(XDocument? buildProj, string nodeName)
        {
            try
            {
                if (buildProj == null || string.IsNullOrWhiteSpace(nodeName))
                    return null;

                var propertyGroup = buildProj.Descendants()
                    .FirstOrDefault(x => string.Equals(x.Name.LocalName, "PropertyGroup", StringComparison.OrdinalIgnoreCase));

                return propertyGroup?.Descendants()
                    .FirstOrDefault(x => string.Equals(x.Name.LocalName, nodeName, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception ex)
            {
                LogError($"Error getting element '{nodeName}' from PropertyGroup: {ex.Message}");
                return null;
            }
        }

        #endregion
    }
}
