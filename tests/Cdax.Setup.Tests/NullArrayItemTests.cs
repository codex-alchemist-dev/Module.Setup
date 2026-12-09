using Xunit;

namespace Cdax.Setup.Tests;

public sealed class NullArrayItemTests
{
    [Fact]
    public void NullArrayItemIsAnErrorAtThatArrayAndNoPlanIsReturned()
    {
        var result = SetupPlanLoader.Load(ExtensionTests.Plan(""", "models": { "sources": [ null ] }"""), new EmptyCatalog());

        Assert.Null(result.Plan);
        Assert.Null(result.PlanHash);
        Assert.Contains(result.Issues, issue => issue.Severity == SetupIssueSeverity.Error && issue.Path == "models.sources[]");
    }

    [Fact]
    public void NullItemInSigninOriginsIsAnErrorAtThatArray()
    {
        var result = SetupPlanLoader.Load(ExtensionTests.Plan(""", "signin": { "origins": [ null ] }"""), new EmptyCatalog());

        Assert.Null(result.Plan);
        Assert.Contains(result.Issues, issue => issue.Severity == SetupIssueSeverity.Error && issue.Path == "signin.origins[]");
    }
}
