using System.Text.Json;

namespace Cdax.Setup;

/// <summary>The shared check of an <c>extensions</c> block, for plans and templates.</summary>
internal static class SetupExtensionChecks
{
    /// <summary>
    /// Runs the registered extensions over <paramref name="values"/>. A value with no registered extension, or a JSON null, is an
    /// error. Throws <see cref="InvalidOperationException"/> when two extensions share a key or a key is not lower camel case,
    /// because that is a mistake in the host, not in the input.
    /// </summary>
    public static void Run(IReadOnlyDictionary<string, JsonElement> values, IEnumerable<ISetupExtension> extensions, List<SetupValidationIssue> issues)
    {
        var registered = new Dictionary<string, ISetupExtension>(StringComparer.Ordinal);
        foreach (var extension in extensions)
        {
            if (!SetupExtensionKeys.IsValid(extension.Key))
            {
                throw new InvalidOperationException("A registered setup extension has a key that is not lower camel case letters and digits.");
            }

            if (!registered.TryAdd(extension.Key, extension))
            {
                throw new InvalidOperationException($"Setup extension key '{extension.Key}' is registered twice.");
            }
        }

        foreach (var (key, value) in values.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var path = SetupExtensionKeys.Container + "." + key;
            if (!registered.TryGetValue(key, out var extension))
            {
                issues.Add(new SetupValidationIssue(SetupIssueSeverity.Error, path, "is an unknown extension; this host does not register it (unknown extensions are rejected)."));
            }
            else if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {
                issues.Add(new SetupValidationIssue(SetupIssueSeverity.Error, path, "must not be null; omit the key to use its default."));
            }
            else
            {
                extension.Validate(value, path, issues);
            }
        }
    }
}
