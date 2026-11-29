# Module.Setup

Setup library for Bazaar-family programs: the headless setup plan model, its canonical JSON and hash, plan validation, secret-reference rules, template rules and the wizard step contracts.

Status: first extraction (contracts and pure logic). Providers and host-bound parts (Postgres, gateway, identity KEK, HTTP, probes, git fetching, the wizard engine and apply path) stay in the consuming program, per the library shape rule in the convergence doc.

## Layout

- `src/Module.Setup.Abstractions`: plan, template, verification and wizard contracts, canonicaliser and exit codes.
- `src/Module.Setup`: validator, change planner, plan loader, secret-reference rules, template rules, verification rules.
- `tests/Module.Setup.Tests`: unit tests.

## Build

Requires the .NET SDK pinned in `global.json` (11.0.100).

    dotnet format Module.Setup.sln --verify-no-changes
    dotnet build -c Release
    dotnet test -c Release

## Licence

AGPL-3.0-only. See `LICENSE`.
