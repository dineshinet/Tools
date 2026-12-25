using System.Xml.Linq;

namespace DevEnv.CommandLib
{
    /// <summary>
    /// Provides extension methods for common operations used throughout the DevEnv Tools.
    /// </summary>
    public static class Extensions
    {
        /// <summary>
        /// Gets the directory name from a full path.
        /// </summary>
        /// <param name="fullPath">The full path to extract the directory name from.</param>
        /// <returns>The last segment of the path (directory name).</returns>
        /// <exception cref="ArgumentNullException">Thrown when fullPath is null.</exception>
        public static string GetDirectoryName(this string fullPath)
        {
            if (fullPath is null)
                throw new ArgumentNullException(nameof(fullPath));

            var pathSplit = fullPath.Split(Path.DirectorySeparatorChar);
            return pathSplit[pathSplit.Length - 1].Trim();
        }

        /// <summary>
        /// Extracts the content between the first pair of curly brackets in a string.
        /// </summary>
        /// <param name="contentWithCurlyBrackets">The string containing curly brackets.</param>
        /// <returns>The content between the first '{' and '}' characters.</returns>
        /// <exception cref="ArgumentException">Thrown when the string doesn't contain valid curly brackets.</exception>
        public static string GetStringBetweenCurlyBrackets(this string? contentWithCurlyBrackets)
        {
            if (string.IsNullOrWhiteSpace(contentWithCurlyBrackets) ||
                !contentWithCurlyBrackets.Contains(CommandConsts.KerlybraceOpenChar) ||
                !contentWithCurlyBrackets.Contains(CommandConsts.KerlybraceCloseChar))
            {
                throw new ArgumentException(
                    "Content doesn't have curly brackets '{' & '}'.",
                    nameof(contentWithCurlyBrackets));
            }

            var startIndex = contentWithCurlyBrackets!.IndexOf(CommandConsts.KerlybraceOpenChar) + 1;
            var endIndex = contentWithCurlyBrackets.IndexOf(CommandConsts.KerlybraceCloseChar);

            return contentWithCurlyBrackets.Substring(startIndex, endIndex - startIndex);
        }

        /// <summary>
        /// Gets all ProjectReference elements from a .csproj XML document.
        /// </summary>
        /// <param name="csProjDoc">The XDocument representing a .csproj file.</param>
        /// <returns>An enumerable of XElements representing ProjectReference entries.</returns>
        /// <exception cref="ArgumentNullException">Thrown when csProjDoc is null.</exception>
        public static IEnumerable<XElement> GetProjectReferences(this XDocument csProjDoc)
        {
            if (csProjDoc is null)
                throw new ArgumentNullException(nameof(csProjDoc));

            return csProjDoc.Descendants()
                .Where(x => x.Name.LocalName is "ProjectReference");
        }

        /// <summary>
        /// Gets all indexes in a collection where the search function returns true.
        /// </summary>
        /// <typeparam name="T">The type of elements in the collection.</typeparam>
        /// <param name="collection">The collection to search.</param>
        /// <param name="searchFn">The predicate function to match elements.</param>
        /// <returns>An enumerable of indexes where the predicate returns true.</returns>
        /// <exception cref="ArgumentNullException">Thrown when collection or searchFn is null.</exception>
        public static IEnumerable<int> GetAllIndexes<T>(this IList<T> collection, Func<T, bool> searchFn)
        {
            if (collection is null)
                throw new ArgumentNullException(nameof(collection));
            if (searchFn is null)
                throw new ArgumentNullException(nameof(searchFn));

            for (var i = 0; i < collection.Count; i++)
            {
                if (searchFn(collection[i]))
                    yield return i;
            }
        }

        /// <summary>
        /// Gets the friendly names associated with a command type via the FriendlyNamesAttribute.
        /// </summary>
        /// <param name="type">The type to get friendly names for.</param>
        /// <returns>A collection of friendly names for the type.</returns>
        /// <exception cref="ArgumentNullException">Thrown when type is null.</exception>
        public static IEnumerable<string> GetAliasNames(this Type type)
        {
            if (type is null)
                throw new ArgumentNullException(nameof(type));

            var friendlyNameAttribute = type
                .GetCustomAttributes(typeof(Attributes.AliasAttribute), inherit: false)
                .OfType<Attributes.AliasAttribute>()
                .FirstOrDefault();

            if (friendlyNameAttribute is not null)
            {
                return friendlyNameAttribute.Names.Union([GetCommandTrimmedName(type)]);
            }

            return [GetCommandTrimmedName(type)];
        }

        /// <summary>
        /// Gets the help text associated with a command type via the FriendlyNamesAttribute.
        /// </summary>
        /// <param name="type">The type to get help for.</param>
        /// <returns>The help text for the command, or a default message if not available.</returns>
        /// <exception cref="ArgumentNullException">Thrown when type is null.</exception>
        public static string GetHelp(this Type type)
        {
            if (type is null)
                throw new ArgumentNullException(nameof(type));

            var friendlyNameAttribute = type
                .GetCustomAttributes(typeof(Attributes.AliasAttribute), inherit: false)
                .OfType<Attributes.AliasAttribute>()
                .FirstOrDefault();

            var helpText = friendlyNameAttribute?.HelpText;

            if (string.IsNullOrWhiteSpace(helpText) || helpText == "N/A")
            {
                return $"No help available for {GetCommandTrimmedName(type)} command. " +
                       $"Please refer in source code '{typeof(CommandConsts)}' for more info.";
            }

            return helpText!;
        }

        /// <summary>
        /// Gets the command name with the "Command" suffix removed.
        /// </summary>
        /// <param name="type">The type to get the trimmed name for.</param>
        /// <returns>The type name without the "Command" prefix or suffix.</returns>
        private static string GetCommandTrimmedName(this Type type)
        {
            var name = type.Name;

            if (name.StartsWith(CommandConsts.CommandSuffix, StringComparison.OrdinalIgnoreCase))
                name = name.Substring(CommandConsts.CommandSuffix.Length);

            if (name.EndsWith(CommandConsts.CommandSuffix, StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - CommandConsts.CommandSuffix.Length);

            return name;
        }
    }
}
