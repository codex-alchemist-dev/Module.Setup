namespace Cdax.Setup;

/// <summary>
/// Host-supplied naming and vocabulary for setup plans, templates and their files (doc 85 P-01, P-02). A library does not carry a
/// host's name or domain terms: the host passes its own values and extensions, and the defaults here are neutral. Every value is
/// set once, at the host's composition root, and the same instance must be used for every call in one process.
/// </summary>
/// <remarks>
/// Changing a value changes what the library accepts and what it writes. A host that wants the names of an earlier release
/// (for example an older file name) sets them here, so its behaviour does not change.
/// </remarks>
public sealed record SetupNamingOptions
{
    /// <summary>The neutral default for every value.</summary>
    public static SetupNamingOptions Default { get; } = new();

    /// <summary>
    /// Prefix every module name must carry, without the trailing dot. Letters, digits and dots only, starting with a letter.
    /// Default <c>App</c>.
    /// </summary>
    public string ModulePrefix { get; init; } = "App";

    /// <summary>The declarative setup file name (doc 45 section 1.5). Default <c>cdax-setup.json</c>.</summary>
    public string ConfigFileName { get; init; } = "cdax-setup.json";

    /// <summary>
    /// The scheme of references to the secret store, including the trailing slash. Providers use <c>SecretScheme + "providers/"</c>.
    /// Default <c>secret://app/</c>.
    /// </summary>
    public string SecretScheme { get; init; } = "secret://app/";

    /// <summary>
    /// The prefix of environment variables that set plan keys. Names are split at double underscores into key segments.
    /// Default <c>CDAX__SETUP__</c>.
    /// </summary>
    public string EnvironmentPrefix { get; init; } = "CDAX__SETUP__";

    /// <summary>
    /// The header text that starts the template hash, without its line feed (doc 45 section 1.8). A host that already recorded
    /// hashes under an older header keeps that header here. Default <c>cdax-template-hash/v1</c>.
    /// </summary>
    public string TemplateHashHeader { get; init; } = "cdax-template-hash/v1";

    /// <summary>
    /// The plan extensions this host accepts under <c>extensions</c>. A plan key with no registered extension is an error
    /// ("unknown extension"). Default: none.
    /// </summary>
    public IReadOnlyList<ISetupPlanExtension> PlanExtensions { get; init; } = [];

    /// <summary>
    /// The template extensions this host accepts under <c>extensions</c>. A template key with no registered extension is an error.
    /// Default: none.
    /// </summary>
    public IReadOnlyList<ISetupTemplateExtension> TemplateExtensions { get; init; } = [];

    /// <summary>
    /// Extra key names a template may never contain, added to the built-in secret, personal-data, owner and account rules
    /// (<c>TemplateContentRules</c>). The built-in rules cannot be removed. Default: none.
    /// </summary>
    public IReadOnlyList<SetupDeniedName> TemplateDeniedNames { get; init; } = [];

    /// <summary>
    /// The mail back end ids an enabled <c>email.backend</c> may name. Default: <see cref="SetupSettingProjection.MailBackends"/>.
    /// A host with its own built-in client lists its id here.
    /// </summary>
    public IReadOnlyList<string> MailBackends { get; init; } = SetupSettingProjection.MailBackends;

    /// <summary>The model source catalogue a plan's <c>models.sources</c> are checked against. Default: <see cref="ModelSourceCatalogue.Default"/>.</summary>
    public IModelSourceCatalogue ModelSources { get; init; } = ModelSourceCatalogue.Default;
}
