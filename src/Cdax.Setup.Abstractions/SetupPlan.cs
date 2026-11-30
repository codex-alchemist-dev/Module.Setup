using System.Text.Json;

namespace Cdax.Setup;

/// <summary>
/// The setup plan (doc 45 section 1.2): one normalized document with every decision filled in, defaults included. It holds
/// references only, never a secret value. Every entry path (file, flags, environment, API, wizard) produces this shape, so
/// its canonical form and hash are the same whichever door was used.
/// </summary>
public sealed class SetupPlan
{
    /// <summary>The plan schema version. The validator accepts only <see cref="SetupConstants.SchemaVersion"/>.</summary>
    public int SchemaVersion { get; init; } = SetupConstants.SchemaVersion;

    /// <summary>Install identity and release settings: company name, slug, locale, time zone, release channel and update policy.</summary>
    public SetupInstallSection Install { get; init; } = new();

    /// <summary>The PostgreSQL database settings, including the data root.</summary>
    public SetupDatabaseSection Database { get; init; } = new();

    /// <summary>The encrypted data volume (doc 63 section 10). Every key has a default, so a plan may leave the section out.</summary>
    public SetupStorageSection Storage { get; init; } = new();

    /// <summary>Key custody settings: the key-encryption key references, the identity key provider and the audit anchor.</summary>
    public SetupCustodySection Custody { get; init; } = new();

    /// <summary>The owner's display name, second-factor requirement and recovery settings.</summary>
    public SetupOwnerSection Owner { get; init; } = new();

    /// <summary>The privacy profile. Only <c>private</c> is accepted.</summary>
    public SetupPrivacySection Privacy { get; init; } = new();

    /// <summary>The backup target and drill schedule.</summary>
    public SetupBackupsSection Backups { get; init; } = new();

    /// <summary>The model sources and the default routing preset.</summary>
    public SetupModelsSection Models { get; init; } = new();

    /// <summary>The email settings: whether email is on and which mail back end it uses (doc 22).</summary>
    public SetupEmailSection Email { get; init; } = new();

    /// <summary>The optional Nigerian Prince Protocol step (doc 45 section 1.11). Off by default.</summary>
    public SetupScamMailSection ScamMailProtocol { get; init; } = new();

    /// <summary>The company source. Required; there is no default, so an operator always states what the company starts from.</summary>
    public SetupCompanySection Company { get; init; } = new();

    /// <summary>Module names. Normalized to a sorted, distinct list, so the order in the file does not change the hash.</summary>
    public List<string> Modules { get; init; } = [];

    /// <summary>The status page bind address and port.</summary>
    public SetupNetworkSection Network { get; init; } = new();

    /// <summary>
    /// The sign-in relying-party id and the origins the sign-in page may be served from. The shipped default is the
    /// loopback pair, so the owner can sign in on the server machine and no operator domain is assumed. Serialized as <c>signin</c>.
    /// </summary>
    [System.Text.Json.Serialization.JsonPropertyName("signin")]
    public SetupSignInSection SignIn { get; init; } = new();

    /// <summary>
    /// Host-defined sections, keyed by extension key (see <see cref="ISetupPlanExtension"/>). The library holds each value as raw JSON
    /// and never interprets it; the host registers the keys it accepts. A key with no registered extension is an error. Serialized
    /// under the top-level plan key <c>extensions</c>, and part of the canonical form and hash like every other key.
    /// </summary>
    public Dictionary<string, JsonElement> Extensions { get; init; } = [];

    /// <summary>Setting values keyed by registry name (doc 03). Each value is the canonical JSON the registry accepts.</summary>
    public Dictionary<string, JsonElement> Settings { get; init; } = [];
}

/// <summary>Install identity and release settings.</summary>
public sealed class SetupInstallSection
{
    /// <summary>Required. Shown to people; no default.</summary>
    public string CompanyName { get; init; } = "";

    /// <summary>Required. Lower-case slug used in paths and package names.</summary>
    public string CompanySlug { get; init; } = "";

    /// <summary>The locale for text shown to people. Shipped default: <c>en</c>.</summary>
    public string Locale { get; init; } = "en";

    /// <summary>An IANA time zone name. Checked for shape only; the platform's time-zone database is not read here.</summary>
    public string Timezone { get; init; } = "UTC";

    /// <summary>Release channel (docs/VERSIONING.md): alpha, beta, stable, ltsc or latest-commit.</summary>
    public string ReleaseChannel { get; init; } = "beta";

    /// <summary>The update policy for security and other updates.</summary>
    public SetupUpdatePolicySection UpdatePolicy { get; init; } = new();
}

/// <summary>The update policy. Each update class is either installed automatically or held for the operator.</summary>
public sealed class SetupUpdatePolicySection
{
    /// <summary>automatic or manual. Shipped default: automatic for security (doc 45, owner gap decision 2026-11-13).</summary>
    public string Security { get; init; } = "automatic";

    /// <summary>automatic or manual. Shipped default: manual for everything else.</summary>
    public string Other { get; init; } = "manual";
}

/// <summary>
/// The encrypted data volume the data root lives in (doc 63 section 10). The volume is mounted at <c>database.dataRoot</c>.
/// A blank provider asks for no volume.
/// </summary>
public sealed class SetupStorageSection
{
    /// <summary><c>production</c> or <c>development</c>. Fixed at setup; a development instance never becomes production.</summary>
    public string InstanceClass { get; init; } = "production";

    /// <summary>The settings for the volume that holds the data root.</summary>
    public SetupStorageVolumeSection Volume { get; init; } = new();
}

/// <summary>Settings for the volume that holds the data root.</summary>
public sealed class SetupStorageVolumeSection
{
    /// <summary><c>bitlocker-vhdx</c>, <c>luks2</c> or <c>dev-plain</c>. Blank asks for no volume.</summary>
    public string Provider { get; init; } = "";

    /// <summary>The container file or device. Null means the default file under the boot root.</summary>
    public string? Container { get; init; }

    /// <summary><c>file</c> or <c>device</c>.</summary>
    public string ContainerKind { get; init; } = "file";

    /// <summary>The largest size of a file container, in GiB. Required for a file container of an encrypting provider.</summary>
    public int? MaxGb { get; init; }

    /// <summary>The OS account the host runs as; it gets access to the mount. Required for an encrypting provider.</summary>
    public string? ServiceAccount { get; init; }
}

/// <summary>PostgreSQL settings for the install.</summary>
public sealed class SetupDatabaseSection
{
    /// <summary>The PostgreSQL major version the install runs. Shipped default: 18.</summary>
    public int PostgresMajor { get; init; } = 18;

    /// <summary>Data root. Null means the host provider's platform default (for example %ProgramData%\App on Windows).</summary>
    public string? DataRoot { get; init; }
}

/// <summary>Key custody settings: where the bootstrap key is held and how the identity keys are protected.</summary>
public sealed class SetupCustodySection
{
    /// <summary>The key-encryption key provider: env, file, dpapi or systemd-creds. Required.</summary>
    public string KekProvider { get; init; } = "";

    /// <summary>A bootstrap reference (env:, file:, dpapi: or systemd-creds:) that must match <see cref="KekProvider"/>. Required.</summary>
    public string KekRef { get; init; } = "";

    /// <summary>
    /// The identity KEK provider (doc 14 <c>identity.kek_provider</c>): file, dpapi, openbao or tpm. Optional; absent means the server
    /// default (dpapi on Windows, file elsewhere). Separate from <see cref="KekProvider"/>, which is how the bootstrap secret is held.
    /// Left out of the canonical form when absent, so a plan without it keeps its hash.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? IdentityKek { get; init; }

    /// <summary>Where the audit anchor is published, as an absolute https URL. Null means no external anchor.</summary>
    public string? AuditAnchorTarget { get; init; }

    /// <summary>The merge credential settings.</summary>
    public SetupMergeCredentialSection MergeCredential { get; init; } = new();
}

/// <summary>The credential the merge path uses (doc 14 and 21).</summary>
public sealed class SetupMergeCredentialSection
{
    /// <summary>owner_app (a dedicated owner GitHub App) or owner_linked (the owner's linked GitHub credential), doc 14 and 21.</summary>
    public string Kind { get; init; } = "owner_linked";

    /// <summary>A secret:// reference. Required when Kind is owner_app, and must be absent otherwise.</summary>
    public string? AppIdRef { get; init; }
}

/// <summary>The owner's name, second-factor policy and recovery settings.</summary>
public sealed class SetupOwnerSection
{
    /// <summary>Required. Shown to people; no default.</summary>
    public string DisplayName { get; init; } = "";

    /// <summary>True when the owner account requires a second factor.</summary>
    public bool RequireSecondFactor { get; init; } = true;

    /// <summary>The recovery settings for the owner account.</summary>
    public SetupRecoverySection Recovery { get; init; } = new();
}

/// <summary>Recovery settings for the owner account.</summary>
public sealed class SetupRecoverySection
{
    /// <summary>True when recovery codes are printed for the owner.</summary>
    public bool PrintedCodes { get; init; }

    /// <summary>
    /// A <c>secret-store</c> reference to the encrypted recovery bundle, recorded as given. Never the bundle, a code or a key.
    /// Optional; left out of the canonical form when absent, so a plan without it keeps its hash.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? BundleRef { get; init; }

    /// <summary>Usernames of backup owners. Order is kept; it is a list, not a set.</summary>
    public List<string> BackupOwners { get; init; } = [];
}

/// <summary>The privacy profile.</summary>
public sealed class SetupPrivacySection
{
    /// <summary>Only "private" is accepted (doc 45 decided inputs: instances are private by default).</summary>
    public string Profile { get; init; } = "private";
}

/// <summary>The backup target and drill schedule.</summary>
public sealed class SetupBackupsSection
{
    /// <summary>A backup target such as file:/mnt/backup/app. Null needs <see cref="AcknowledgeNoTarget"/>.</summary>
    public string? Target { get; init; }

    /// <summary>Days between backup restore drills. Must be 1 to 365. Shipped default: 30.</summary>
    public int DrillIntervalDays { get; init; } = 30;

    /// <summary>True when the operator accepts running with no backup target. Needed when <see cref="Target"/> is null.</summary>
    public bool AcknowledgeNoTarget { get; init; }
}

/// <summary>The model sources the gateway may use, and the default routing preset.</summary>
public sealed class SetupModelsSection
{
    /// <summary>The model sources, in order.</summary>
    public List<SetupModelSource> Sources { get; init; } = [];

    /// <summary>The routing preset used by default. Shipped default: <c>free-lane</c>.</summary>
    public string DefaultPreset { get; init; } = "free-lane";
}

/// <summary>One model source the gateway may use.</summary>
public sealed class SetupModelSource
{
    /// <summary>The model source id.</summary>
    public string Id { get; init; } = "";

    /// <summary>A secret:// reference, or null when the source needs no key.</summary>
    public string? KeyRef { get; init; }
}

/// <summary>The email settings.</summary>
public sealed class SetupEmailSection
{
    /// <summary>True when email is on. The mail back end is then required.</summary>
    public bool Enabled { get; init; }

    /// <summary>
    /// The mail back end (doc 22): one of the host's mail back end ids (default list: <see cref="SetupSettingProjection.MailBackends"/>). Required when
    /// <see cref="Enabled"/> is true, and empty otherwise. Maps to the registry key <c>mail.backend</c>. The operator domain is not a
    /// plan field: it is a <c>mail_domain</c> row set in the mail panel.
    /// </summary>
    public string Backend { get; init; } = "";
}

/// <summary>The optional Nigerian Prince Protocol step.</summary>
public sealed class SetupScamMailSection
{
    /// <summary>Optional Nigerian Prince Protocol step (doc 45 section 1.11). Off by default.</summary>
    public bool Enabled { get; init; }
}

/// <summary>The company the install starts from.</summary>
public sealed class SetupCompanySection
{
    /// <summary>blank, template:&lt;id&gt;@&lt;semver&gt; or import:&lt;id&gt;. Required.</summary>
    public string Source { get; init; } = "";
}

/// <summary>The status page bind address and port.</summary>
public sealed class SetupNetworkSection
{
    /// <summary>Maps to the registry key host.status.bind. Anything but loopback is held for approval (Tier 2).</summary>
    public string StatusBind { get; init; } = "loopback";

    /// <summary>Maps to the registry key host.status.port. Must be 1 to 65535 in a plan.</summary>
    public int StatusPort { get; init; } = 8443;
}

/// <summary>The sign-in relying-party id and origins. Passkeys are bound to the relying-party id.</summary>
public sealed class SetupSignInSection
{
    /// <summary>The loopback relying-party id.</summary>
    public const string DefaultRpId = "localhost";

    /// <summary>The loopback origin of the sign-in page on the server machine.</summary>
    public const string DefaultOrigin = "http://localhost:7390";

    /// <summary>The most origins a plan may list.</summary>
    public const int MaxOrigins = 8;

    /// <summary>A bare host name: no scheme, port or path, and not an IP address. Changing it later invalidates every registered passkey. Shipped default: <c>localhost</c>.</summary>
    public string RpId { get; init; } = DefaultRpId;

    /// <summary>
    /// The origins the sign-in page is served from. Each is https, or http only for <c>localhost</c>, has no path, and has a host equal to
    /// <see cref="RpId"/> or a subdomain of it. Normalized to a sorted, distinct list. Shipped default: <see cref="DefaultOrigin"/>.
    /// </summary>
    public List<string> Origins { get; init; } = [DefaultOrigin];
}
