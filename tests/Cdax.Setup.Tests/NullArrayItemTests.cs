using Xunit;

namespace Cdax.Setup.Tests;

public sealed class NullArrayItemTests
{
    [Theory]
    [InlineData(""", "models": { "sources": [null] }""", "models.sources[]")]
    [InlineData(""", "signin": { "origins": [null] }""", "signin.origins[]")]
    public void NullArrayItemIsAnIssueNotAnException(string extra, string path)
    {
        var result = SetupPlanLoader.Load(ExtensionTests.Plan(extra), new EmptyCatalog());

        Assert.Null(result.Plan);
        Assert.Contains(result.Issues, issue => issue.Path == path && issue.Severity == SetupIssueSeverity.Error);
    }
}
