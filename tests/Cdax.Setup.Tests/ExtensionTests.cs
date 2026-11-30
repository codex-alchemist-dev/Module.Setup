using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Cdax.Setup.Tests;

/// <summary>A catalogue that knows every key and accepts every value, so the plans below need no real registry.</summary>
internal sealed class EmptyCatalog : ISetupSettingCatalog
{
    public IReadOnlyCollection<ISetupSettingDefinition> Definitions => [];

    public bool TryGet(string name, out ISetupSettingDefinition? definition)
    {
        definition = new AcceptAll(name);
        return true;
    }

    private sealed class AcceptAll(string name) : ISetupSettingDefinition
    {
        public string Name => name;

        public bool IsInstallScope => true;

        public Type ValueType => typeof(string);

        public string? CheckValue(JsonElement value) => null;

        public SetupSettingEvaluation Evaluate(string actorId, JsonElement proposed) => new(true, null, proposed.GetRawText());
    }
}

/// <summary>A neutral sample extension from an unrelated domain: a warehouse with a dock count.</summary>
internal sealed class WarehouseExtension : ISetupPlanExtension, ISetupTemplateExtension
{
    public string Key => "warehouse";

    public JsonElement? DefaultValue { get; init; }

    public void Validate(JsonElement value, string path, List<SetupValidationIssue> issues)
    {
        if (value.ValueKind != JsonValueKind.Object
            || !value.TryGetProperty("docks", out var docks)
            || docks.ValueKind != JsonValueKind.Number
            || !docks.TryGetInt32(out var count)
            || count is < 1 or > 50)
        {
            issues.Add(new SetupValidationIssue(SetupIssueSeverity.Error, path + ".docks", "must be a whole number from 1 to 50."));
        }
    }
}

public sealed class ExtensionTests
{
    /// <summary>
    /// A complete plan file: every section is written out, so the result does not depend on how the runtime fills a section the
    /// file leaves out. <paramref name="extra"/> is a fragment such as <c>, "extensions": { ... }</c> merged over the top-level keys.
    /// </summary>
    internal static string Plan(string extra = "")
    {
        var root = JsonNode.Parse(JsonSerializer.Serialize(new SetupPlan(), SetupPlanJsonContext.Default.SetupPlan))!.AsObject();
        Required.RemoveNulls(root);
        root["install"]!["companyName"] = "Example";
        root["install"]!["companySlug"] = "example";
        root["owner"]!["displayName"] = "Owner";
        root["custody"]!["kekProvider"] = "env";
        root["custody"]!["kekRef"] = "env:KEK";
        root["backups"]!["acknowledgeNoTarget"] = true;
        root["company"]!["source"] = "blank";
        Required.Merge(root, extra);
        return root.ToJsonString();
    }

    private static SetupNamingOptions WithWarehouse() => new() { PlanExtensions = [new WarehouseExtension()], TemplateExtensions = [new WarehouseExtension()] };

    [Fact]
    public void PlanWithoutExtensionsLoads()
    {
        var result = SetupPlanLoader.Load(Plan(), new EmptyCatalog());

        Assert.True(result.Plan is not null, string.Join("; ", result.Issues.Select(i => i.Path + " " + i.Message)));
        Assert.Empty(result.Plan!.Extensions);
    }

    [Fact]
    public void RegisteredExtensionIsValidatedAndKept()
    {
        var result = SetupPlanLoader.Load(Plan(""", "extensions": { "warehouse": { "docks": 4 } }"""), new EmptyCatalog(), WithWarehouse());

        Assert.NotNull(result.Plan);
        Assert.Equal(4, result.Plan!.Extensions["warehouse"].GetProperty("docks").GetInt32());
    }

    [Fact]
    public void ExtensionValidatorIssuesFailTheLoad()
    {
        var result = SetupPlanLoader.Load(Plan(""", "extensions": { "warehouse": { "docks": 0 } }"""), new EmptyCatalog(), WithWarehouse());

        Assert.Null(result.Plan);
        var issue = Assert.Single(result.Issues);
        Assert.Equal("extensions.warehouse.docks", issue.Path);
    }

    [Fact]
    public void UnknownExtensionIsAnError()
    {
        var result = SetupPlanLoader.Load(Plan(""", "extensions": { "harbor": { "docks": 4 } }"""), new EmptyCatalog(), WithWarehouse());

        Assert.Null(result.Plan);
        var issue = Assert.Single(result.Issues);
        Assert.Equal("extensions.harbor", issue.Path);
        Assert.Contains("unknown extension", issue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnyExtensionIsUnknownWhenNoneIsRegistered()
    {
        var result = SetupPlanLoader.Load(Plan(""", "extensions": { "warehouse": { "docks": 4 } }"""), new EmptyCatalog());

        Assert.Null(result.Plan);
        Assert.Contains(result.Issues, issue => issue.Path == "extensions.warehouse");
    }

    [Fact]
    public void NullExtensionValueIsAnError()
    {
        var result = SetupPlanLoader.Load(Plan(""", "extensions": { "warehouse": null }"""), new EmptyCatalog(), WithWarehouse());

        Assert.Null(result.Plan);
        Assert.Contains(result.Issues, issue => issue.Path == "extensions.warehouse");
    }

    [Fact]
    public void RetiredSectionsAreNoLongerKnownKeys()
    {
        var result = SetupPlanLoader.Load(Plan(""", "firstRun": {}"""), new EmptyCatalog());

        Assert.Null(result.Plan);
        Assert.Contains(result.Issues, issue => issue.Path == "firstRun");
    }

    [Fact]
    public void DuplicateExtensionKeysInTheFileAreRejected()
    {
        var text = Plan().Replace("\"extensions\":{}", "\"extensions\":{\"warehouse\":{\"docks\":4},\"warehouse\":{\"docks\":5}}", StringComparison.Ordinal);
        var result = SetupPlanLoader.Load(text, new EmptyCatalog(), WithWarehouse());

        Assert.Null(result.Plan);
        Assert.Contains(result.Issues, issue => issue.Message.Contains("more than once", StringComparison.Ordinal));
    }

    [Fact]
    public void RegisteringTheSameKeyTwiceIsAHostError()
    {
        var naming = new SetupNamingOptions { PlanExtensions = [new WarehouseExtension(), new WarehouseExtension()] };

        Assert.Throws<InvalidOperationException>(() => SetupPlanLoader.Load(Plan(""", "extensions": { "warehouse": { "docks": 4 } }"""), new EmptyCatalog(), naming));
    }

    [Fact]
    public void HashIgnoresExtensionPropertyOrderAndWhitespace()
    {
        var a = SetupPlanLoader.Load(Plan(""", "extensions": { "warehouse": { "docks": 4, "note": "x" } }"""), new EmptyCatalog(), NamingWith(new Open("warehouse")));
        var b = SetupPlanLoader.Load(Plan(""",   "extensions":{"warehouse":{"note":"x","docks":4}}"""), new EmptyCatalog(), NamingWith(new Open("warehouse")));
        var c = SetupPlanLoader.Load(Plan(""", "extensions": { "warehouse": { "docks": 5, "note": "x" } }"""), new EmptyCatalog(), NamingWith(new Open("warehouse")));

        Assert.NotNull(a.PlanHash);
        Assert.Equal(a.PlanHash, b.PlanHash);
        Assert.NotEqual(a.PlanHash, c.PlanHash);
    }

    [Fact]
    public void ExtensionsAreInTheCanonicalForm()
    {
        var plan = new SetupPlan { Extensions = { ["warehouse"] = JsonElement.Parse("""{"b":1,"a":2}""") } };

        var text = System.Text.Encoding.UTF8.GetString(SetupPlanCanonicalizer.ToCanonicalUtf8(plan));

        Assert.Contains("\"extensions\":{\"warehouse\":{\"a\":2,\"b\":1}}", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ExtensionLeavesBelongToADynamicSection()
    {
        var plan = new SetupPlan { Extensions = { ["warehouse"] = JsonElement.Parse("""{"docks":4}""") } };

        var requested = SetupPlanSections.Requested(plan);

        var section = Assert.Single(requested);
        Assert.Equal("extensions.warehouse", section.Id);
        Assert.Empty(section.DocSteps);
        Assert.Single(SetupPlanSections.Unapplied(plan, ["owner"]));
        Assert.Empty(SetupPlanSections.Unapplied(plan, ["extensions.warehouse"]));
        Assert.True(SetupPlanSections.IsKnown("extensions.warehouse"));
        Assert.Equal("extensions.warehouse", Assert.Single(SetupPlanSections.ByIds(["extensions.warehouse"])).Id);
    }

    [Fact]
    public void ExtensionDefaultIsNotRequested()
    {
        var value = JsonElement.Parse("""{"docks":4}""");
        var plan = new SetupPlan { Extensions = { ["warehouse"] = value } };

        Assert.Empty(SetupPlanSections.Requested(plan, null, [new WarehouseExtension { DefaultValue = value }]));
    }

    [Fact]
    public void ExtensionsCannotBeSetByFlagOrEnvironment()
    {
        var overlay = SetupDoorOverlay.Merge(null, ["extensions.warehouse.docks=4"], new Dictionary<string, string?>(), new EmptyCatalog());

        Assert.True(overlay.HasErrors);
        Assert.Contains(overlay.Issues, issue => issue.Message.Contains("setup file", StringComparison.Ordinal));
    }

    [Fact]
    public void MailBackendsAreHostSupplied()
    {
        var json = Plan(""", "email": { "enabled": true, "backend": "own_client" }""");

        Assert.Null(SetupPlanLoader.Load(json, new EmptyCatalog()).Plan);
        Assert.NotNull(SetupPlanLoader.Load(json, new EmptyCatalog(), new SetupNamingOptions { MailBackends = ["own_client"] }).Plan);
    }

    [Fact]
    public void ModelSourcesAreHostSupplied()
    {
        var json = Plan(""", "models": { "sources": [ { "id": "local-proxy" } ], "defaultPreset": "free-lane" }""");
        var catalogue = new ModelSourceCatalogue([new ModelSourceEntry("local-proxy", "gateway", "openai_chat", "http://127.0.0.1:3001/v1", "none", [])]);

        Assert.Null(SetupPlanLoader.Load(json, new EmptyCatalog()).Plan);
        Assert.NotNull(SetupPlanLoader.Load(json, new EmptyCatalog(), new SetupNamingOptions { ModelSources = catalogue }).Plan);
    }

    private static SetupNamingOptions NamingWith(ISetupPlanExtension extension) => new() { PlanExtensions = [extension] };

    /// <summary>Accepts any value under its key.</summary>
    private sealed class Open(string key) : ISetupPlanExtension
    {
        public string Key => key;

        public void Validate(JsonElement value, string path, List<SetupValidationIssue> issues)
        {
        }
    }
}

/// <summary>Helpers that build complete JSON files for the tests.</summary>
internal static class Required
{
    /// <summary>Removes every JSON null: a file leaves a nullable key out rather than writing null.</summary>
    public static void RemoveNulls(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Where(p => p.Value is null).Select(p => p.Key).ToList())
                {
                    obj.Remove(key);
                }

                foreach (var child in obj.Select(p => p.Value))
                {
                    RemoveNulls(child);
                }

                break;
            case JsonArray array:
                foreach (var child in array)
                {
                    RemoveNulls(child);
                }

                break;
        }
    }

    /// <summary>Merges the keys of a fragment such as <c>, "a": 1</c> over the top-level keys of <paramref name="root"/>.</summary>
    public static void Merge(JsonObject root, string fragment)
    {
        if (fragment.Length == 0)
        {
            return;
        }

        var extra = JsonNode.Parse("{" + fragment.TrimStart().TrimStart(',') + "}")!.AsObject();
        foreach (var (key, value) in extra.ToList())
        {
            extra.Remove(key);
            root[key] = value;
        }
    }
}
