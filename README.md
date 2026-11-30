# Module.Setup

Setup library for Bazaar-family programs (Cdax namespace `Cdax.Setup`). It holds the headless setup plan model, its canonical JSON and hash, plan validation, secret-reference syntax rules, template rules and the wizard step contracts.

Status: contracts and pure logic only. Providers and host-bound parts (Postgres, gateway, identity KEK, HTTP, probes, git fetching, the wizard engine and the apply path) stay in the consuming program.

## Packages and layout

- `src/Cdax.Setup.Abstractions` (`Cdax.Setup.Abstractions`): plan, template, verification and wizard contracts, the canonicaliser and exit codes. No logic beyond canonical JSON and exit-code mapping.
- `src/Cdax.Setup` (`Cdax.Setup`): validator, change planner, plan loader, secret-reference rules and template rules. Depends on Abstractions.
- `tests/Cdax.Setup.Tests`: unit tests for the public API.

Targets: `net10.0` (LTS) and `net11.0` (stable), both blocking in CI. `net12.0` (preview) is built only when `IncludeNet12=true`, in an advisory CI row.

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
