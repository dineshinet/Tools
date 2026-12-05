using System.Collections.ObjectModel;

namespace DevEnv.CommandLib.Attributes
{
    /// <summary>
    /// Attribute that provides friendly names for a target element.
    /// </summary>
    /// <param name="names">The collection of friendly names to associate with the target element.</param>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class AliasAttribute(string example = "", params string[] names) : Attribute
    {
        private readonly ReadOnlyCollection<string> _names = ValidateAndCreateCollection(names);

        public readonly string HelpText = string.IsNullOrWhiteSpace(example) ? "N/A" : example.Trim();

        /// <summary>
        /// Gets the collection of friendly names.
        /// </summary>
        public IReadOnlyCollection<string> Names => _names;

        /// <summary>
        /// Checks if the specified name exists in the collection of friendly names.
        /// </summary>
        /// <param name="name">The name to search for.</param>
        /// <returns>True if the name exists; otherwise, false.</returns>
        public bool ContainsName(string name)
        {
            return !string.IsNullOrWhiteSpace(name) &&
                   _names.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        }

        private static ReadOnlyCollection<string> ValidateAndCreateCollection(string[] names)
        {
            if (names is null)
                throw new ArgumentNullException(nameof(names));

            var validNames = names
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return new ReadOnlyCollection<string>(validNames);
        }
    }
}
