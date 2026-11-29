# Module.Setup

Setup library for Bazaar-family programs: the headless setup plan model, its canonical JSON and hash, plan validation, secret-reference rules, template rules and the wizard step contracts.

Status: first extraction (contracts and pure logic). Providers and host-bound parts (Postgres, gateway, identity KEK, HTTP, probes, git fetching, the wizard engine and apply path) stay in the consuming program, per the library shape rule in the convergence doc.

## Layout

- `src/Cdax.Setup.Abstractions`: plan, template, verification and wizard contracts, canonicaliser and exit codes.
- `src/Cdax.Setup`: validator, change planner, plan loader, secret-reference rules, template rules, verification rules.
- `tests/Cdax.Setup.Tests`: unit tests.

## Build

Requires the .NET SDK pinned in `global.json` (11.0.100).

    dotnet format src/Cdax.Setup/Cdax.Setup.csproj --verify-no-changes
    dotnet test tests/Cdax.Setup.Tests/Cdax.Setup.Tests.csproj -c Release

## Licence

AGPL-3.0-only. See `LICENSE`.
