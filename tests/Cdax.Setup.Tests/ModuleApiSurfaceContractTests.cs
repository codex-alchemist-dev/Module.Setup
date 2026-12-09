using System.Reflection;
using Cdax.Setup;
using Cdax.Testing.ModuleContracts;

namespace Cdax.Setup.Tests;

/// <summary>The Cdax.Setup.Abstractions public API contract (doc 49 section 8).</summary>
public sealed class CdaxSetupAbstractionsApiContract : ModuleApiSurfaceContractTests
{
    protected override Assembly ModuleAssembly => typeof(SetupEntryPath).Assembly;

    protected override ModuleApiVersion ApiVersion => new(1, 0, 0);

    // The kit's RepositoryRoot stops at a solution file, and this repo has none, so it would walk up into Bazaar. Stop at .git instead.
    protected override string SnapshotPath => Path.Combine(RepoRoot(), "src", "Cdax.Setup.Abstractions", "api", "Cdax.Setup.Abstractions.api.txt");

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, ".git")) && !File.Exists(Path.Combine(dir.FullName, ".git")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("No .git above the test binaries.");
    }
}
