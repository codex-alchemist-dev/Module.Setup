using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Cdax.Setup.Tests;

public sealed class TemplateExtensionTests
{
    private sealed class MemorySource(string manifest) : ITemplateSource
    {
        public Task<TemplateFileRead> ReadAsync(string relativePath, int maxBytes, CancellationToken cancellationToken = default) =>
            Task.FromResult(relativePath == SetupTemplateConstants.ManifestFileName
                ? new TemplateFileRead(TemplateFileStatus.Found, Encoding.UTF8.GetBytes(manifest))
                : new TemplateFileRead(TemplateFileStatus.Missing, null));
    }

    /// <summary>A complete manifest: every section is written out, so the result does not depend on how the runtime fills a missing one.</summary>
    private static string Manifest(string extra)
    {
        var template = new SetupTemplate { Id = "starter", Version = "1.0.0", Modules = ["App.Ledger"] };
        var root = JsonNode.Parse(JsonSerializer.Serialize(template, SetupTemplateJsonContext.Default.SetupTemplate))!.AsObject();
        Required.RemoveNulls(root);
        Required.Merge(root, extra);
        return root.ToJsonString();
    }

    private static Task<TemplateLoadResult> Load(string manifest, SetupNamingOptions? naming = null) =>
        TemplateLoader.LoadAsync(new MemorySource(manifest), new EmptyCatalog(), naming);

    private static SetupNamingOptions WithWarehouse() => new() { TemplateExtensions = [new WarehouseExtension()] };

    [Fact]
    public async Task TemplateWithoutExtensionsLoads()
    {
        var result = await Load(Manifest(""));

        Assert.NotNull(result.Template);
        Assert.Empty(result.Template!.Extensions);
    }

    [Fact]
    public async Task RegisteredTemplateExtensionIsValidatedAndHashed()
    {
        var a = await Load(Manifest(""", "extensions": { "warehouse": { "docks": 4 } }"""), WithWarehouse());
        var b = await Load(Manifest(""", "extensions": { "warehouse": { "docks": 5 } }"""), WithWarehouse());
        var bare = await Load(Manifest(""));

        Assert.NotNull(a.Template);
        Assert.NotEqual(a.TemplateHash, b.TemplateHash);
        Assert.NotEqual(a.TemplateHash, bare.TemplateHash);
    }

    [Fact]
    public async Task InvalidExtensionValueFailsTheLoad()
    {
        var result = await Load(Manifest(""", "extensions": { "warehouse": { "docks": 0 } }"""), WithWarehouse());

        Assert.Null(result.Template);
        Assert.Contains(result.Issues, issue => issue.Path == "extensions.warehouse.docks");
    }

    [Fact]
    public async Task UnknownTemplateExtensionIsAnError()
    {
        var result = await Load(Manifest(""", "extensions": { "harbor": { "docks": 4 } }"""), WithWarehouse());

        Assert.Null(result.Template);
        Assert.Contains(result.Issues, issue => issue.Path == "extensions.harbor" && issue.Message.Contains("unknown extension", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SecretReferenceInsideAnExtensionIsRejected()
    {
        var result = await Load(Manifest(""", "extensions": { "warehouse": { "docks": 4, "note": "env:HOME" } }"""), WithWarehouse());

        Assert.Null(result.Template);
        Assert.Contains(result.Issues, issue => issue.Path == "extensions.warehouse.note");
    }

    [Fact]
    public async Task BuiltInDenyListAppliesInsideAnExtension()
    {
        var result = await Load(Manifest(""", "extensions": { "warehouse": { "docks": 4, "apiKey": "x" } }"""), WithWarehouse());

        Assert.Null(result.Template);
        Assert.Contains(result.Issues, issue => issue.Path == "extensions.warehouse.apiKey");
    }

    [Fact]
    public async Task HostDeniedNameIsRejectedAndMessageNamesOnlyTheCategory()
    {
        var naming = new SetupNamingOptions
        {
            TemplateExtensions = [new WarehouseExtension()],
            TemplateDeniedNames = [new SetupDeniedName("forklift_driver", "driver records")],
        };
        var json = Manifest(""", "extensions": { "warehouse": { "docks": 4, "forkliftDriver": "x" } }""");

        var denied = await Load(json, naming);
        var allowed = await Load(json, WithWarehouse());

        Assert.Null(denied.Template);
        var issue = Assert.Single(denied.Issues);
        Assert.Equal("extensions.warehouse.forkliftDriver", issue.Path);
        Assert.Contains("driver records", issue.Message, StringComparison.Ordinal);
        Assert.NotNull(allowed.Template);
    }

    [Fact]
    public void HostDeniedNamesAddToTheBuiltInRulesOnly()
    {
        var extra = new[] { new SetupDeniedName("pallet", "stock") };

        Assert.Equal("stock", TemplateContentRules.KeyCategory("Pallet", extra));
        Assert.Null(TemplateContentRules.KeyCategory("pallet"));
        Assert.Equal(TemplateContentRules.SecretCategory, TemplateContentRules.KeyCategory("apiKey", extra));
    }

    [Fact]
    public async Task RetiredTemplateKeysAreUnknown()
    {
        var result = await Load(Manifest(""", "kanbanColumns": ["A"]"""));

        Assert.Null(result.Template);
        Assert.Contains(result.Issues, issue => issue.Path == "kanbanColumns");
    }
}
