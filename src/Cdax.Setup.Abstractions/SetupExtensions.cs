using System.Text.Json;

namespace Cdax.Setup;

/// <summary>
/// A host-supplied part of a setup plan or template (doc 85 P-01, P-07). The library knows no domain vocabulary: everything a
/// host adds beyond the generic sections lives under the top-level key <c>extensions</c>, as one value per extension key. The
/// host checks the shape of its own value; the library only guarantees that an unregistered key is an error, never ignored.
/// </summary>
public interface ISetupExtension
{
    /// <summary>
    /// The key under <c>extensions</c>: lower camel case, letters and digits only, starting with a letter, at most 63 characters
    /// (see <see cref="SetupExtensionKeys.IsValid"/>). Unique among the extensions registered for one host.
    /// </summary>
    string Key { get; }

    /// <summary>
    /// Checks the value of this extension and adds one issue per problem. A message names the rule and must never repeat a value
    /// from the input, so a mistaken secret cannot leak through an error.
    /// </summary>
    /// <param name="value">The JSON value under <c>extensions.&lt;Key&gt;</c>. Never a JSON null: the library rejects that itself.</param>
    /// <param name="path">The path of the value, for example <c>extensions.warehouse</c>. Start issue paths with it.</param>
    /// <param name="issues">The list to add issues to.</param>
    void Validate(JsonElement value, string path, List<SetupValidationIssue> issues);
}

/// <summary>An extension of the setup plan, registered through <see cref="SetupNamingOptions.PlanExtensions"/>.</summary>
public interface ISetupPlanExtension : ISetupExtension
{
    /// <summary>
    /// The value the host treats as the shipped default, or null. It is never written into the plan. It is used only by
    /// <see cref="SetupPlanSections.Requested"/>: a leaf equal to the default leaf is not asked for, as for the built-in sections.
    /// </summary>
    JsonElement? DefaultValue => null;
}

/// <summary>An extension of the company template, registered through <see cref="SetupNamingOptions.TemplateExtensions"/>.</summary>
public interface ISetupTemplateExtension : ISetupExtension;

/// <summary>
/// One extra key name a template may never contain, with the category used in the error message (doc 45 section 1.8). The name is
/// compared after the same normalization as the built-in names: lower-case, with every non-letter and non-digit removed.
/// </summary>
/// <param name="Name">The key name to refuse, such as <c>apiToken</c>.</param>
/// <param name="Category">The label shown in messages, such as <c>a secret</c>. Never a value from the input.</param>
public sealed record SetupDeniedName(string Name, string Category);

/// <summary>Rules for extension keys, shared by the plan and the template.</summary>
public static class SetupExtensionKeys
{
    /// <summary>The longest extension key.</summary>
    public const int MaxLength = 63;

    /// <summary>The top-level key that holds every extension, in a plan and in a template.</summary>
    public const string Container = "extensions";

    /// <summary>True when <paramref name="key"/> is lower camel case: a lower-case letter, then ASCII letters and digits, up to <see cref="MaxLength"/>.</summary>
    public static bool IsValid(string? key) =>
        key is { Length: > 0 and <= MaxLength }
        && char.IsAsciiLetterLower(key[0])
        && key.All(char.IsAsciiLetterOrDigit);
}
