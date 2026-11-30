# Module.Setup

Neutral setup library for any .NET program (Cdax namespace `Cdax.Setup`). It carries no host or domain vocabulary: a host adds its own plan and template content through extension points. It holds the headless setup plan model, its canonical JSON and hash, plan validation, secret-reference syntax rules, template rules and the wizard step contracts.

Status: contracts and pure logic only. Providers and host-bound parts (Postgres, gateway, identity KEK, HTTP, probes, git fetching, the wizard engine and the apply path) stay in the consuming program.

## Packages and layout

- `src/Cdax.Setup.Abstractions` (`Cdax.Setup.Abstractions`): plan, template, verification and wizard contracts, the canonicaliser and exit codes. No logic beyond canonical JSON and exit-code mapping.
- `src/Cdax.Setup` (`Cdax.Setup`): validator, change planner, plan loader, secret-reference rules and template rules. Depends on Abstractions.
- `tests/Cdax.Setup.Tests`: unit tests for the public API.

Targets: .NET 11 (current stable, `net11.0`), blocking in CI. The .NET 12 preview (`net12.0`) is built only when `IncludeNet12=true`, in an advisory CI row.

## Usage

Validate a plan and map the result to an exit code:

```csharp
using Cdax.Setup;

var issues = new List<SetupValidationIssue>();
SetupPlanValidator.Validate(plan, settingCatalog, issues);
SetupExitCode exit = SetupExitCodes.ForIssues(issues); // Ok, InvalidInput or Held
```

Take naming from the host. Every file name, secret scheme, environment prefix, hash header and module prefix is a `SetupNamingOptions` value; the defaults are neutral (`App`, `cdax-setup.json`, `secret://app/`, `CDAX__SETUP__`, `cdax-template-hash/v1`). Pass the host's values once at the composition root (doc 85 P-02). With a container, `services.AddCdaxSetup(naming)` registers them.

Use a configurable module-name prefix (the default prefix is `App`):

```csharp
var naming = new SetupNamingOptions { ModulePrefix = "Resibo" };
bool ok = SetupPlanValidator.IsModuleName("Resibo.Ledger", naming); // true
```

## Extension points

The library holds only generic sections (install, storage, database, custody, owner, privacy, backups, models, email, company, modules, network, settings). Anything specific to a host lives under the top-level key `extensions`, one value per extension key, in a plan and in a template. All host input arrives through `SetupNamingOptions`, built once at the composition root:

| Option | What the host supplies | Neutral default |
|---|---|---|
| `PlanExtensions` | `ISetupPlanExtension` values: `Key`, `Validate(value, path, issues)`, optional `DefaultValue` | none |
| `TemplateExtensions` | `ISetupTemplateExtension` values: `Key`, `Validate(value, path, issues)` | none |
| `TemplateDeniedNames` | extra key names (with a category label) a template may never contain | none; the built-in secret, personal-data, owner and account rules always apply |
| `MailBackends` | the ids `email.backend` may name | `imap_smtp`, `cloudflare`, `builtin_server` |
| `ModelSources` | an `IModelSourceCatalogue` for `models.sources` | `ModelSourceCatalogue.Default` (public providers and local runtimes) |

How a host adds a section:

```csharp
internal sealed class WarehouseExtension : ISetupPlanExtension
{
    public string Key => "warehouse"; // lower camel case: the plan holds it at extensions.warehouse

    public void Validate(JsonElement value, string path, List<SetupValidationIssue> issues)
    {
        // Check the shape here. A message names the rule and never repeats a value.
        if (value.ValueKind != JsonValueKind.Object)
        {
            issues.Add(new SetupValidationIssue(SetupIssueSeverity.Error, path, "must be an object."));
        }
    }
}

var naming = new SetupNamingOptions { PlanExtensions = [new WarehouseExtension()] };
var result = SetupPlanLoader.Load(json, settingCatalog, naming);
```

Rules the library enforces: a key under `extensions` with no registered extension is an error (`unknown extension`), so nothing is ignored silently; a JSON null is an error; two extensions with one key, or a key that is not lower camel case, throw `InvalidOperationException` (a mistake in the host). Extension values are part of the canonical form and the hash, and keys are sorted like everything else. Templates apply the secret-reference scan and the deny-list to every key and string inside `extensions`. Flags and environment variables cannot set an extension; use the file.

Plan sections: every leaf under `extensions.<key>` belongs to a dynamic section with the id `extensions.<key>` and no doc steps. A step that lists that id in `ISetupStep.Covers` applies it; otherwise `SetupPlanSections.Unapplied` reports it, as for the built-in sections. `SetupPlanSections.Requested` and `Unapplied` take the plan extensions so a `DefaultValue` leaf counts as not asked for.

Check the shape of a secret reference without resolving it:

```csharp
SecretReferenceFamily family = SecretReferences.Classify("dpapi:C:/secrets/key.bin");
bool allowed = SecretReferences.IsValid("env:API_KEY", SecretReferences.BootstrapFamilies);
```

Hash a plan canonically. Equal plans give equal hashes whatever the property order:

```csharp
byte[] canonical = SetupPlanCanonicalizer.ToCanonicalUtf8(plan);
string hash = SetupPlanCanonicalizer.HashOf(canonical);
```

Load a template from a source, with cancellation last:

```csharp
var result = await TemplateLoader.LoadAsync(source, settingCatalog, naming, cancellationToken);
```

## Build and test

Requires the .NET SDK pinned in `global.json` (11.0.100). Run the format check and tests on the net11 target:

    dotnet format src/Cdax.Setup/Cdax.Setup.csproj --verify-no-changes
    dotnet test tests/Cdax.Setup.Tests/Cdax.Setup.Tests.csproj -c Release -f net11.0

To build the net12 preview target, install a .NET 12 preview SDK, remove the pin in `global.json` and pass `-p:IncludeNet12=true`.

## Licence

AGPL-3.0-only. See `LICENSE`.
