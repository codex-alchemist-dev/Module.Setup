using System.Text.Json.Nodes;
using Xunit;

namespace Module.Setup.Tests;

public sealed class CanonicalHashTests
{
    [Fact]
    public void CanonicalTextIgnoresPropertyOrder()
    {
        var a = JsonNode.Parse("""{"b":1,"a":{"y":true,"x":"v"}}""");
        var b = JsonNode.Parse("""{"a":{"x":"v","y":true},"b":1}""");

        Assert.Equal(
            SetupPlanCanonicalizer.CanonicalUtf8(a),
            SetupPlanCanonicalizer.CanonicalUtf8(b));
    }

    [Fact]
    public void HashChangesWhenValueChanges()
    {
        var a = SetupPlanCanonicalizer.HashOf(SetupPlanCanonicalizer.CanonicalUtf8(JsonNode.Parse("""{"a":1}""")));
        var b = SetupPlanCanonicalizer.HashOf(SetupPlanCanonicalizer.CanonicalUtf8(JsonNode.Parse("""{"a":2}""")));

        Assert.NotEqual(a, b);
    }
}
