using Xunit;

namespace Cdax.Setup.Tests;

public sealed class ExitCodeTests
{
    [Fact]
    public void NoIssuesIsOk()
    {
        Assert.Equal(SetupExitCode.Ok, SetupExitCodes.ForIssues(Array.Empty<SetupValidationIssue>()));
    }
}
