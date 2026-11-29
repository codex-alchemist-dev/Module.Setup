using System.Text.Json.Nodes;
using Xunit;

namespace Cdax.Setup.Tests;

/// <summary>Covers the public canonicaliser calls that consumers use directly (Text, Leaves, HashOf).</summary>
public sealed class CanonicalSurfaceTests
{
    [Fact]
    public void TextSortsPropertiesAndDropsWhitespace()
    {
        var node = JsonNode.Parse("""{ "b": 1, "a": { "y": true, "x": "v" } }""");

        Assert.Equal("""{"a":{"x":"v","y":true},"b":1}""", SetupPlanCanonicalizer.Text(node));
    }

    [Fact]
    public void LeavesFlattenNestedValuesToDottedPaths()
    {
        var node = JsonNode.Parse("""{ "plan": { "name": "bazaar", "count": 2 } }""");

        var leaves = SetupPlanCanonicalizer.Leaves(node);

        Assert.Equal("\"bazaar\"", leaves["plan.name"]);
        Assert.Equal("2", leaves["plan.count"]);
    }

    [Fact]
    public void HashOfIsStableForTheSameBytesAndDiffersForOtherBytes()
    {
        var first = SetupPlanCanonicalizer.HashOf("abc"u8.ToArray());
        var again = SetupPlanCanonicalizer.HashOf("abc"u8.ToArray());
        var other = SetupPlanCanonicalizer.HashOf("abd"u8.ToArray());

        Assert.Equal(first, again);
        Assert.NotEqual(first, other);
    }
}

public sealed class ReadmeExampleTests
{
    [Fact]
    public void ModulePrefixExampleFromReadmeHolds()
    {
        var naming = new SetupNamingOptions { ModulePrefix = "Resibo" };

        Assert.True(SetupPlanValidator.IsModuleName("Resibo.Ledger", naming));
        Assert.False(SetupPlanValidator.IsModuleName("Bazaar.Ledger", naming));
    }

    [Fact]
    public void SecretReferenceExamplesFromReadmeHold()
    {
        Assert.Equal(SecretReferenceFamily.Dpapi, SecretReferences.Classify("dpapi:C:/secrets/key.bin"));
        Assert.True(SecretReferences.IsValid("env:API_KEY", SecretReferences.BootstrapFamilies));
    }
}
