using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Cdax.Setup;

/// <summary>
/// The semantic rules of a setup plan (doc 45 sections 1.5 to 1.7). Runs after the typed decode. It adds issues to the list
/// and normalizes the plan in place: modules are sorted and de-duplicated, and each setting value becomes the canonical JSON
/// the registry stores. Settings go through the registry, so its types, floors and approval tiers apply here too (doc 03).
/// The messages name the key and the rule; they never repeat a value.
/// </summary>
public static partial class SetupPlanValidator
{
    private static readonly string[] _releaseChannels = ["alpha", "beta", "stable", "ltsc", "latest-commit"];
    private static readonly string[] _updateModes = ["automatic", "manual"];
    private static readonly string[] _kekProviders = ["env", "file", "dpapi", "systemd-creds"];
    private static readonly string[] _identityKekProviders = ["file", "dpapi", "openbao", "tpm"];
    private static readonly string[] _mergeKinds = ["owner_app", "owner_linked"];
    private static readonly string[] _privacyProfiles = ["private"];

    private const int _maxNameLength = 100;

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,62}$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugRegex();

    [GeneratedRegex("^[a-z0-9][a-z0-9-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex TemplateIdRegex();

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex ImportIdRegex();

    private static readonly ConcurrentDictionary<string, Regex> ModuleNameRegexes = new(StringComparer.Ordinal);

    private static Regex ModuleNameRegex(string prefix) => ModuleNameRegexes.GetOrAdd(
        prefix,
        static p => new Regex("^" + Regex.Escape(p) + @"\.[A-Za-z][A-Za-z0-9.]*$", RegexOptions.CultureInvariant));

    /// <summary>The semver.org grammar, as a single pattern.</summary>
    [GeneratedRegex(
        @"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-((?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*)(?:\.(?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*))*))?(?:\+([0-9a-zA-Z-]+(?:\.[0-9a-zA-Z-]+)*))?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex SemverRegex();

    /// <summary>Validates and normalizes <paramref name="plan"/>, adding every issue found to <paramref name="issues"/>.</summary>
    public static void Validate(SetupPlan plan, ISetupSettingCatalog registry, List<SetupValidationIssue> issues, SetupNamingOptions? naming = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(issues);
        naming ??= SetupNamingOptions.Default;

        if (plan.SchemaVersion != SetupConstants.SchemaVersion)
        {
            issues.Add(Error("schemaVersion", $"is not supported; this build reads schemaVersion {SetupConstants.SchemaVersion}."));
        }

        ValidateInstall(plan.Install, issues);
        ValidateDatabase(plan.Database, issues);
        ValidateCustody(plan.Custody, issues, naming);
        ValidateOwner(plan.Owner, issues, naming);
        if (!_privacyProfiles.Contains(plan.Privacy.Profile, StringComparer.Ordinal))
        {
            issues.Add(Error("privacy.profile", "must be private; instances are private by default."));
        }

        ValidateBackups(plan.Backups, issues);
        ValidateBackupSettings(plan, registry, issues);
        ValidateEmail(plan, issues, naming);
        ValidateModels(plan.Models, issues, naming);
        ValidateCompany(plan.Company, issues);
        ValidateExtensions(plan, naming, issues);
        ValidateStorage(plan, issues);
        NormalizeModules(plan, issues, naming);
        ValidateNetwork(plan, registry, issues);
        ValidateSignIn(plan, issues);
        ValidateReleaseChannel(plan, registry, issues);
        ValidateUpdatePolicy(plan, issues);
        ValidateIdentityKek(plan, issues);
        ValidateScamMailProtocol(plan, registry, issues);
        ValidateSettings(plan, registry, issues);
    }

    /// <summary>Doc 63 section 10. Shape only: whether the provider exists on this host is checked when the volume is created.</summary>
    private static void ValidateStorage(SetupPlan plan, List<SetupValidationIssue> issues)
    {
        var storage = plan.Storage;
        var development = string.Equals(storage.InstanceClass, "development", StringComparison.Ordinal);
        if (!development && !string.Equals(storage.InstanceClass, "production", StringComparison.Ordinal))
        {
            issues.Add(Error("storage.instanceClass", "must be production or development."));
        }

        var volume = storage.Volume;
        if (volume.ContainerKind is not ("file" or "device"))
        {
            issues.Add(Error("storage.volume.containerKind", "must be file or device."));
        }

        if (volume.MaxGb is < 1 or > 1_000_000)
        {
            issues.Add(Error("storage.volume.maxGb", "must be a whole number of at least 1."));
        }

        if (IsBlank(volume.Provider))
        {
            return;
        }

        if (volume.Provider is not ("bitlocker-vhdx" or "luks2" or "dev-plain"))
        {
            issues.Add(Error("storage.volume.provider", "must be bitlocker-vhdx, luks2 or dev-plain."));
            return;
        }

        if (IsBlank(plan.Database.DataRoot) || !IsAbsoluteOnAnyPlatform(plan.Database.DataRoot!))
        {
            issues.Add(Error("database.dataRoot", "must be an absolute path when storage.volume.provider is set: the volume is mounted there."));
        }

        if (volume.Provider == "dev-plain")
        {
            if (!development)
            {
                issues.Add(Error("storage.volume.provider", "dev-plain is accepted only when storage.instanceClass is development."));
            }

            return;
        }

        if (IsBlank(volume.ServiceAccount))
        {
            issues.Add(Error("storage.volume.serviceAccount", "is required for an encrypting provider."));
        }

        if (volume.ContainerKind == "file" && volume.MaxGb is null)
        {
            issues.Add(Error("storage.volume.maxGb", "is required for a file container."));
        }

        if (volume.ContainerKind == "device" && IsBlank(volume.Container))
        {
            issues.Add(Error("storage.volume.container", "is required for a device container."));
        }

        if (!IsBlank(volume.Container) && !IsAbsoluteOnAnyPlatform(volume.Container!))
        {
            issues.Add(Error("storage.volume.container", "must be an absolute path."));
        }
    }

    // A plan can be checked on another OS than the one it is for, so both path forms count. The host checks again with its own rules.
    private static bool IsAbsoluteOnAnyPlatform(string path) =>
        path.StartsWith('/')
        || path.StartsWith(@"\\", StringComparison.Ordinal)
        || (path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/');

    /// <summary>
    /// Every key under <c>extensions</c> must be a registered extension, and the extension checks its own value. An unregistered key
    /// is an error, so nothing is silently ignored. Registering the same key twice, or a key that is not lower camel case, is a host
    /// programming error and throws.
    /// </summary>
    private static void ValidateExtensions(SetupPlan plan, SetupNamingOptions naming, List<SetupValidationIssue> issues) =>
        SetupExtensionChecks.Run(plan.Extensions, naming.PlanExtensions, issues);

    private static void ValidateInstall(SetupInstallSection install, List<SetupValidationIssue> issues)
    {
        if (IsBlank(install.CompanyName) || install.CompanyName.Length > _maxNameLength)
        {
            issues.Add(Error("install.companyName", $"must be 1 to {_maxNameLength} characters."));
        }

        if (install.CompanySlug is null || !SlugRegex().IsMatch(install.CompanySlug))
        {
            issues.Add(Error("install.companySlug", "must be lower-case letters, digits and dashes, starting with a letter or digit, up to 63 characters."));
        }

        if (IsBlank(install.Locale))
        {
            issues.Add(Error("install.locale", "must not be blank."));
        }

        if (IsBlank(install.Timezone))
        {
            issues.Add(Error("install.timezone", "must not be blank."));
        }

        if (!_releaseChannels.Contains(install.ReleaseChannel, StringComparer.Ordinal))
        {
            issues.Add(Error("install.releaseChannel", "must be alpha, beta, stable, ltsc or latest-commit."));
        }

        if (!_updateModes.Contains(install.UpdatePolicy.Security, StringComparer.Ordinal))
        {
            issues.Add(Error("install.updatePolicy.security", "must be automatic or manual."));
        }

        if (!_updateModes.Contains(install.UpdatePolicy.Other, StringComparer.Ordinal))
        {
            issues.Add(Error("install.updatePolicy.other", "must be automatic or manual."));
        }
    }

    private static void ValidateDatabase(SetupDatabaseSection database, List<SetupValidationIssue> issues)
    {
        if (database.PostgresMajor is < 14 or > 99)
        {
            issues.Add(Error("database.postgresMajor", "must be a PostgreSQL major version from 14 to 99."));
        }

        if (database.DataRoot is not null && (IsBlank(database.DataRoot) || database.DataRoot.Any(char.IsControl)))
        {
            issues.Add(Error("database.dataRoot", "must be a path without control characters, or omitted for the platform default."));
        }
    }

    private static void ValidateCustody(SetupCustodySection custody, List<SetupValidationIssue> issues, SetupNamingOptions naming)
    {
        if (!_kekProviders.Contains(custody.KekProvider, StringComparer.Ordinal))
        {
            issues.Add(Error("custody.kekProvider", "must be env, file, dpapi or systemd-creds."));
        }

        // The reference is never echoed. The message says which families are allowed.
        if (!SecretReferences.IsValid(custody.KekRef, SecretReferences.BootstrapFamilies, naming))
        {
            issues.Add(Error("custody.kekRef", "must be a well-formed bootstrap reference: env:NAME, file:PATH, dpapi:PATH or systemd-creds:NAME. A literal value is not accepted."));
        }
        else if (_kekProviders.Contains(custody.KekProvider, StringComparer.Ordinal)
                 && SecretReferences.Classify(custody.KekRef, naming) != FamilyOf(custody.KekProvider))
        {
            issues.Add(Error("custody.kekRef", "must use the reference family named by custody.kekProvider."));
        }

        if (custody.AuditAnchorTarget is not null
            && !(Uri.TryCreate(custody.AuditAnchorTarget, UriKind.Absolute, out var anchor) && anchor.Scheme == Uri.UriSchemeHttps))
        {
            issues.Add(Error("custody.auditAnchorTarget", "must be an absolute https URL, or omitted."));
        }

        ValidateMergeCredential(custody.MergeCredential, issues, naming);
    }

    private static void ValidateMergeCredential(SetupMergeCredentialSection merge, List<SetupValidationIssue> issues, SetupNamingOptions naming)
    {
        if (!_mergeKinds.Contains(merge.Kind, StringComparer.Ordinal))
        {
            issues.Add(Error("custody.mergeCredential.kind", "must be owner_app or owner_linked."));
            return;
        }

        if (merge.Kind == "owner_app")
        {
            if (merge.AppIdRef is null || !SecretReferences.IsValid(merge.AppIdRef, SecretReferences.SecretStoreFamilies, naming))
            {
                issues.Add(Error("custody.mergeCredential.appIdRef", $"is required for owner_app and must be a {naming.SecretScheme} reference."));
            }
        }
        else if (merge.AppIdRef is not null)
        {
            issues.Add(Error("custody.mergeCredential.appIdRef", "must be omitted when kind is owner_linked."));
        }
    }

    private static void ValidateOwner(SetupOwnerSection owner, List<SetupValidationIssue> issues, SetupNamingOptions naming)
    {
        if (IsBlank(owner.DisplayName) || owner.DisplayName.Length > _maxNameLength)
        {
            issues.Add(Error("owner.displayName", $"must be 1 to {_maxNameLength} characters."));
        }

        if (owner.Recovery.BundleRef is not null && !SecretReferences.IsValid(owner.Recovery.BundleRef, SecretReferences.SecretStoreFamilies, naming))
        {
            issues.Add(Error("owner.recovery.bundleRef", $"must be a {naming.SecretScheme} reference, or omitted. The bundle itself never goes in a plan."));
        }

        for (var i = 0; i < owner.Recovery.BackupOwners.Count; i++)
        {
            if (IsBlank(owner.Recovery.BackupOwners[i]))
            {
                issues.Add(Error($"owner.recovery.backupOwners[{i}]", "must not be blank."));
            }
        }
    }

    private static void ValidateBackups(SetupBackupsSection backups, List<SetupValidationIssue> issues)
    {
        if (backups.Target is null)
        {
            if (!backups.AcknowledgeNoTarget)
            {
                issues.Add(new SetupValidationIssue(
                    SetupConstants.MissingBackupTargetSeverity,
                    "backups.target",
                    "is required unless backups.acknowledgeNoTarget is true."));
            }
        }
        else if (IsBlank(backups.Target))
        {
            issues.Add(Error("backups.target", "must not be blank."));
        }

        if (backups.DrillIntervalDays is < 1 or > 365)
        {
            issues.Add(Error("backups.drillIntervalDays", "must be 1 to 365."));
        }
    }

    /// <summary>
    /// The backups section is also registry keys (doc 45 step 8; doc 33): a value set twice (in the section and in <c>settings</c>) is an
    /// error, and a target runs through the registry's checks (shape, no credentials, and held for owner approval when it leaves the install).
    /// </summary>
    private static void ValidateBackupSettings(SetupPlan plan, ISetupSettingCatalog registry, List<SetupValidationIssue> issues)
    {
        RejectDuplicate(plan, SetupSettingProjection.BackupTargetKey, "backups.target", issues);
        RejectDuplicate(plan, SetupSettingProjection.BackupDrillIntervalKey, "backups.drillIntervalDays", issues);
        RejectDuplicate(plan, SetupSettingProjection.BackupNoTargetAcknowledgedKey, "backups.acknowledgeNoTarget", issues);

        if (plan.Backups.Target is null || IsBlank(plan.Backups.Target))
        {
            return;
        }

        if (!registry.TryGet(SetupSettingProjection.BackupTargetKey, out var definition) || definition is null)
        {
            issues.Add(Error("backups.target", "the backup target setting is not registered in this build."));
            return;
        }

        var value = JsonSerializer.SerializeToElement(plan.Backups.Target, SetupPlanJsonContext.Default.String);
        CheckRegistryValue(definition, "backups.target", value, issues);
    }

    /// <summary>
    /// The email section (doc 45 step 11; doc 22): off with no back end, or on with one of the four v1 back ends. The operator domain
    /// is not a plan field. A value set twice (in the section and in <c>settings</c>) is an error.
    /// </summary>
    private static void ValidateEmail(SetupPlan plan, List<SetupValidationIssue> issues, SetupNamingOptions naming)
    {
        RejectDuplicate(plan, SetupSettingProjection.MailEnabledKey, "email.enabled", issues);
        RejectDuplicate(plan, SetupSettingProjection.MailBackendKey, "email.backend", issues);

        if (SetupSettingProjection.IsEmailChoiceCoherent(plan, naming.MailBackends))
        {
            return;
        }

        issues.Add(plan.Email.Enabled
            ? Error("email.backend", $"is required when email.enabled is true: one of {string.Join(", ", naming.MailBackends)}.")
            : Error("email.backend", "must be empty while email.enabled is false."));
    }

    private static void RejectDuplicate(SetupPlan plan, string key, string planPath, List<SetupValidationIssue> issues)
    {
        if (plan.Settings.ContainsKey(key))
        {
            issues.Add(Error("settings." + key, $"is already set by {planPath}; set it in one place."));
        }
    }

    private static void ValidateModels(SetupModelsSection models, List<SetupValidationIssue> issues, SetupNamingOptions naming)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var canonicalIds = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < models.Sources.Count; i++)
        {
            var source = models.Sources[i];
            var path = $"models.sources[{i}]";
            if (source.Id is null || !SlugRegex().IsMatch(source.Id))
            {
                issues.Add(Error(path + ".id", "must be a lower-case slug."));
            }
            else if (!ids.Add(source.Id))
            {
                issues.Add(Error(path + ".id", "is already used by another source; source ids are unique."));
            }

            if (source.KeyRef is not null && !SecretReferences.IsValid(source.KeyRef, SecretReferences.SecretStoreFamilies, naming))
            {
                issues.Add(Error(path + ".keyRef", $"must be a {naming.SecretScheme} reference, or omitted. A literal value is not accepted."));
            }
            else if (source.KeyRef is not null && !source.KeyRef.StartsWith(naming.SecretScheme + "providers/", StringComparison.Ordinal))
            {
                issues.Add(Error(path + ".keyRef", $"must be under {naming.SecretScheme}providers/ (the gateway only stores provider key references from there)."));
            }

            if (source.Id is not null && SlugRegex().IsMatch(source.Id))
            {
                ValidateModelSourceAgainstCatalogue(source, path, canonicalIds, issues, naming);
            }
        }

        if (IsBlank(models.DefaultPreset))
        {
            issues.Add(Error("models.defaultPreset", "must not be blank."));
        }
        else if (!SlugRegex().IsMatch(models.DefaultPreset))
        {
            issues.Add(Error("models.defaultPreset", "must be a lower-case slug."));
        }
    }

    /// <summary>
    /// A source must be one the default catalogue knows (doc 05), because the plan carries no kind, adapter or base URL and setup does not
    /// invent them. A source that takes a key must carry one, and a local runtime takes none (the gateway refuses a key for auth none).
    /// </summary>
    private static void ValidateModelSourceAgainstCatalogue(SetupModelSource source, string path, HashSet<string> canonicalIds, List<SetupValidationIssue> issues, SetupNamingOptions naming)
    {
        if (!naming.ModelSources.TryGet(source.Id, out var entry) || entry is null)
        {
            issues.Add(Error(path + ".id", "is not in the model source catalogue (doc 05), so its kind, adapter and base URL are unknown. Add the source in the admin panel after setup."));
            return;
        }

        if (!canonicalIds.Add(entry.Id))
        {
            issues.Add(Error(path + ".id", "names a source that another entry already names (an id and its alias are the same source)."));
        }

        if (entry.TakesKey && source.KeyRef is null)
        {
            issues.Add(Error(path + ".keyRef", "is required: this source takes an API key or bearer token, held by reference."));
        }
        else if (!entry.TakesKey && source.KeyRef is not null)
        {
            issues.Add(Error(path + ".keyRef", "must be omitted: this source is a local runtime and takes no key."));
        }
    }

    private static void ValidateCompany(SetupCompanySection company, List<SetupValidationIssue> issues)
    {
        var source = company.Source ?? string.Empty;
        if (source == "blank")
        {
            return;
        }

        if (source.StartsWith("template:", StringComparison.Ordinal))
        {
            var rest = source["template:".Length..];
            var at = rest.IndexOf('@', StringComparison.Ordinal);
            if (at > 0 && TemplateIdRegex().IsMatch(rest[..at]) && SemverRegex().IsMatch(rest[(at + 1)..]))
            {
                return;
            }

            issues.Add(Error("company.source", "template sources must be template:<id>@<semver>, for example template:starter@1.0.0."));
            return;
        }

        if (source.StartsWith("import:", StringComparison.Ordinal) && ImportIdRegex().IsMatch(source["import:".Length..]))
        {
            return;
        }

        issues.Add(Error("company.source", "must be blank, template:<id>@<semver> or import:<id>."));
    }

    /// <summary>Sorts and de-duplicates the module list (it is a set), and rejects names outside the naming prefix.</summary>
    private static void NormalizeModules(SetupPlan plan, List<SetupValidationIssue> issues, SetupNamingOptions naming)
    {
        for (var i = 0; i < plan.Modules.Count; i++)
        {
            if (plan.Modules[i] is null || !IsModuleName(plan.Modules[i], naming))
            {
                issues.Add(Error($"modules[{i}]", $"must be a module name under the {naming.ModulePrefix} prefix, such as {naming.ModulePrefix}.Example."));
            }
        }

        var normalized = plan.Modules.Where(name => name is not null).Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal).ToList();
        plan.Modules.Clear();
        plan.Modules.AddRange(normalized);
    }

    /// <summary>
    /// The relying-party id is a bare, non-IP host name; every origin is https (or http for localhost only), has no path,
    /// and sits on the relying-party id or a subdomain of it. Origins are normalized to a sorted, distinct list. Shape only: no DNS or TLS check.
    /// </summary>
    private static void ValidateSignIn(SetupPlan plan, List<SetupValidationIssue> issues)
    {
        var signIn = plan.SignIn;
        var rpId = signIn.RpId;
        var rpIdOk = !IsBlank(rpId)
            && Uri.CheckHostName(rpId) == UriHostNameType.Dns
            && string.Equals(rpId, rpId.ToLowerInvariant(), StringComparison.Ordinal)
            && !rpId.EndsWith('.');
        if (!rpIdOk)
        {
            issues.Add(Error("signin.rpId", "must be a lower-case host name with no scheme, port or path, and not an IP address."));
        }

        if (signIn.Origins.Count is 0 or > SetupSignInSection.MaxOrigins)
        {
            issues.Add(Error("signin.origins", $"must list 1 to {SetupSignInSection.MaxOrigins.ToString(System.Globalization.CultureInfo.InvariantCulture)} origins."));
            return;
        }

        var normalized = new List<string>();
        for (var index = 0; index < signIn.Origins.Count; index++)
        {
            var path = "signin.origins[" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]";
            var text = signIn.Origins[index]?.Trim() ?? "";
            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")
                || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)
                || uri.AbsolutePath != "/")
            {
                issues.Add(Error(path, "must be an http or https origin with no path, query or credentials."));
                continue;
            }

            if (uri.Scheme == "http" && !string.Equals(uri.Host, "localhost", StringComparison.Ordinal))
            {
                issues.Add(Error(path, "must be https; http is accepted only for localhost."));
                continue;
            }

            if (rpIdOk && !(uri.Host == rpId || uri.Host.EndsWith("." + rpId, StringComparison.Ordinal)))
            {
                issues.Add(Error(path, "the host must be signin.rpId or a subdomain of it."));
                continue;
            }

            normalized.Add(uri.GetLeftPart(UriPartial.Authority));
        }

        if (normalized.Count == signIn.Origins.Count)
        {
            var distinct = normalized.Distinct(StringComparer.Ordinal).OrderBy(origin => origin, StringComparer.Ordinal).ToList();
            signIn.Origins.Clear();
            signIn.Origins.AddRange(distinct);
        }
    }

    /// <summary>
    /// The network block maps to two registry keys (doc 03). The values go through the registry, so a non-loopback bind is held
    /// for approval. A value set twice (in the block and in settings) is an error, so there is one answer.
    /// </summary>
    private static void ValidateNetwork(SetupPlan plan, ISetupSettingCatalog registry, List<SetupValidationIssue> issues)
    {
        if (plan.Network.StatusPort is < 1 or > 65535)
        {
            issues.Add(Error("network.statusPort", "must be a port from 1 to 65535."));
        }

        foreach (var (settingName, path) in new[] { ("host.status.bind", "network.statusBind"), ("host.status.port", "network.statusPort") })
        {
            if (plan.Settings.ContainsKey(settingName))
            {
                issues.Add(Error("settings." + settingName, $"is already set by {path}; set it in one place."));
            }
        }

        if (!registry.TryGet("host.status.bind", out var bind) || bind is null
            || !registry.TryGet("host.status.port", out var port) || port is null)
        {
            issues.Add(Error("network", "the host status settings are not registered in this build."));
            return;
        }

        var bindValue = JsonSerializer.SerializeToElement(plan.Network.StatusBind, SetupPlanJsonContext.Default.String);
        CheckRegistryValue(bind, "network.statusBind", bindValue, issues);
        var portValue = JsonSerializer.SerializeToElement(plan.Network.StatusPort, SetupPlanJsonContext.Default.Int32);
        CheckRegistryValue(port, "network.statusPort", portValue, issues);
    }

    /// <summary>
    /// The release channel is also the registry key <c>update.channel</c> (doc 30). A value set twice (in the plan field and in
    /// settings) is an error, so there is one answer. A build whose registry has no such key skips the registry check; the channel
    /// shape itself is checked in <c>ValidateInstall</c>.
    /// </summary>
    private static void ValidateReleaseChannel(SetupPlan plan, ISetupSettingCatalog registry, List<SetupValidationIssue> issues)
    {
        if (plan.Settings.ContainsKey(SetupSettingProjection.UpdateChannelKey))
        {
            issues.Add(Error("settings." + SetupSettingProjection.UpdateChannelKey, "is already set by install.releaseChannel; set it in one place."));
        }

        if (!_releaseChannels.Contains(plan.Install.ReleaseChannel, StringComparer.Ordinal)
            || !registry.TryGet(SetupSettingProjection.UpdateChannelKey, out var definition) || definition is null)
        {
            return;
        }

        var value = JsonSerializer.SerializeToElement(plan.Install.ReleaseChannel.Replace('-', '_'), SetupPlanJsonContext.Default.String);
        CheckRegistryValue(definition, "install.releaseChannel", value, issues);
    }

    /// <summary>
    /// The update policy (doc 45 step 2). The security half is the registry key <c>deps.update.autoSecurityPatches</c>, so a value set
    /// twice (in the plan field and in settings) is an error. The other half has no backing setting: only <c>manual</c>, the shipped
    /// default, can be applied, so <c>automatic</c> is refused here rather than accepted and silently not stored.
    /// </summary>
    private static void ValidateUpdatePolicy(SetupPlan plan, List<SetupValidationIssue> issues)
    {
        if (plan.Settings.ContainsKey(SetupSettingProjection.AutoSecurityPatchesKey))
        {
            issues.Add(Error("settings." + SetupSettingProjection.AutoSecurityPatchesKey, "is already set by install.updatePolicy.security; set it in one place."));
        }

        if (_updateModes.Contains(plan.Install.UpdatePolicy.Other, StringComparer.Ordinal) && !SetupSettingProjection.IsOtherUpdatePolicyBacked(plan))
        {
            issues.Add(Error("install.updatePolicy.other", "automatic is not supported yet: no setting stores it, so only manual can be applied."));
        }
    }

    /// <summary>
    /// The identity KEK provider (doc 45 step 5, doc 14 <c>identity.kek_provider</c>). Optional: absent writes nothing. A value must be
    /// file, dpapi, openbao or tpm (a provider may land in a later build, the plan value is valid now). The KEK opens before the
    /// database, so this value is applied to the host configuration file, not to the settings registry (PROPOSED, doc 45 step 5).
    /// </summary>
    private static void ValidateIdentityKek(SetupPlan plan, List<SetupValidationIssue> issues)
    {
        var value = plan.Custody.IdentityKek;
        if (value is not null && !_identityKekProviders.Contains(value, StringComparer.Ordinal))
        {
            issues.Add(Error("custody.identityKek", "must be file, dpapi, openbao or tpm, or omitted for the server default."));
        }
    }

    /// <summary>
    /// The Nigerian Prince Protocol step (docs/design/45 section 1.11). It is offered only when email is on, and enabling it is an
    /// owner-tier change to <c>security.scam_mail.protocol_enabled</c>, so it is held for approval and never applied silently. Off is
    /// the default and the safe state, so it needs no check. The plan section is the one place that sets the key.
    /// </summary>
    private static void ValidateScamMailProtocol(SetupPlan plan, ISetupSettingCatalog registry, List<SetupValidationIssue> issues)
    {
        const string settingName = "security.scam_mail.protocol_enabled";
        if (plan.Settings.ContainsKey(settingName))
        {
            issues.Add(Error("settings." + settingName, "is already set by scamMailProtocol.enabled; set it in one place."));
        }

        if (!plan.ScamMailProtocol.Enabled)
        {
            return;
        }

        if (!plan.Email.Enabled)
        {
            issues.Add(Error("scamMailProtocol.enabled", "needs email to be on; the step is offered only when email is enabled."));
        }

        if (!registry.TryGet(settingName, out var definition) || definition is null)
        {
            issues.Add(Error("scamMailProtocol", "the scam-mail setting is not registered in this build."));
            return;
        }

        using var valueDoc = JsonDocument.Parse("true");
        var value = valueDoc.RootElement.Clone();
        CheckRegistryValue(definition, "scamMailProtocol.enabled", value, issues);
    }

    private static void ValidateSettings(SetupPlan plan, ISetupSettingCatalog registry, List<SetupValidationIssue> issues) =>
        ValidateSettingValues(plan.Settings, registry, "settings.", issues);

    /// <summary>
    /// Checks a map of registry values: known key, install scope, type, floor, and the write rule. Shared by the plan and by a
    /// template's settings presets (doc 45 section 1.8), so both are held to the same registry. Values are normalized in place.
    /// </summary>
    internal static void ValidateSettingValues(
        IDictionary<string, JsonElement> settings,
        ISetupSettingCatalog registry,
        string pathPrefix,
        List<SetupValidationIssue> issues)
    {
        foreach (var name in settings.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList())
        {
            var path = pathPrefix + name;
            if (!registry.TryGet(name, out var definition) || definition is null)
            {
                issues.Add(Error(path, "is not a known setting key in this build."));
                continue;
            }

            if (!definition.IsInstallScope)
            {
                issues.Add(Error(path, "is not an install-scope setting; the setup plan sets install values only."));
                continue;
            }

            settings[name] = NormalizeValue(definition, path, settings[name], issues);
        }
    }

    /// <summary>True when <paramref name="text"/> is a template id: lower-case letters, digits and dashes (the plan's <c>template:</c> source rule).</summary>
    internal static bool IsTemplateId(string text) => TemplateIdRegex().IsMatch(text);

    /// <summary>True when <paramref name="text"/> is an exact semantic version (ranges are not semver and are refused).</summary>
    internal static bool IsSemver(string text) => SemverRegex().IsMatch(text);

    /// <summary>True when <paramref name="text"/> is a module name under the naming prefix, such as <c>App.Ledger</c>.</summary>
    public static bool IsModuleName(string text, SetupNamingOptions naming) => ModuleNameRegex(naming.ModulePrefix).IsMatch(text);

    /// <summary>True when <paramref name="text"/> is a lower-case slug such as a role id or a preset name.</summary>
    internal static bool IsSlug(string text) => SlugRegex().IsMatch(text);

    /// <summary>Runs one registry value through the same checks as a write. The stored value becomes the canonical form.</summary>
    private static void CheckRegistryValue(ISetupSettingDefinition definition, string path, JsonElement value, List<SetupValidationIssue> issues)
    {
        NormalizeValue(definition, path, value, issues);
    }

    /// <summary>
    /// Type check and floor check (a reason is an error, exit 1), then the write rule (a value that needs approval or that
    /// the actor may not write is held, exit 2). Returns the canonical JSON in every case, so the hash is always defined.
    /// </summary>
    private static JsonElement NormalizeValue(ISetupSettingDefinition definition, string path, JsonElement value, List<SetupValidationIssue> issues)
    {
        var reason = definition.CheckValue(value);
        if (reason is not null)
        {
            issues.Add(Error(path, reason));
            return value.Clone();
        }

        var evaluation = definition.Evaluate(SetupConstants.PlanActorId, value);
        if (!evaluation.Accepted)
        {
            issues.Add(new SetupValidationIssue(SetupIssueSeverity.Hold, path, evaluation.Reason ?? "is held for approval."));
        }

        using var document = JsonDocument.Parse(evaluation.ValueJson);
        return document.RootElement.Clone();
    }

    private static SecretReferenceFamily FamilyOf(string provider) => provider switch
    {
        "env" => SecretReferenceFamily.Env,
        "file" => SecretReferenceFamily.File,
        "dpapi" => SecretReferenceFamily.Dpapi,
        "systemd-creds" => SecretReferenceFamily.SystemdCreds,
        _ => SecretReferenceFamily.None,
    };

    private static bool IsBlank(string? text) => string.IsNullOrWhiteSpace(text);

    private static SetupValidationIssue Error(string path, string message) =>
        new(SetupIssueSeverity.Error, path, message);
}
