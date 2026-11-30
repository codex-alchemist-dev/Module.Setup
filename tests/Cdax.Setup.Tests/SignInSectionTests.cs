using Xunit;

namespace Cdax.Setup.Tests;

/// <summary>The <c>signin</c> plan section (Bazaar doc 32 section 4): the relying-party id and the sign-in origins.</summary>
public sealed class SignInSectionTests
{
    private static List<SetupValidationIssue> Check(SetupSignInSection section)
    {
        var issues = new List<SetupValidationIssue>();
        SetupPlanValidator.Validate(new SetupPlan { SignIn = section }, new EmptyCatalog(), issues);
        return issues.Where(issue => issue.Path.StartsWith("signin", StringComparison.Ordinal)).ToList();
    }

    [Fact]
    public void TheShippedDefaultIsTheLoopbackPairAndIsValid()
    {
        var section = new SetupSignInSection();

        Assert.Equal("localhost", section.RpId);
        Assert.Equal(["http://localhost:7390"], section.Origins);
        Assert.Empty(Check(section));
    }

    [Fact]
    public void AnOperatorDomainWithHttpsOriginsIsValidAndOriginsAreSortedAndDistinct()
    {
        var section = new SetupSignInSection { RpId = "bazaar.example", Origins = ["https://app.bazaar.example", "https://bazaar.example/", "https://bazaar.example"] };

        Assert.Empty(Check(section));
        Assert.Equal(["https://app.bazaar.example", "https://bazaar.example"], section.Origins);
    }

    [Theory]
    [InlineData("")]
    [InlineData("https://bazaar.example")]
    [InlineData("bazaar.example:8443")]
    [InlineData("bazaar.example/path")]
    [InlineData("192.168.1.5")]
    [InlineData("Bazaar.Example")]
    public void ARelyingPartyIdThatIsNotABareLowerCaseHostIsRefused(string rpId)
    {
        var issues = Check(new SetupSignInSection { RpId = rpId, Origins = ["http://localhost:7390"] });

        Assert.Contains(issues, issue => issue.Path == "signin.rpId");
    }

    [Theory]
    [InlineData("http://bazaar.example")]
    [InlineData("https://bazaar.example/app")]
    [InlineData("https://user@bazaar.example")]
    [InlineData("ftp://bazaar.example")]
    [InlineData("https://other.example")]
    [InlineData("https://notbazaar.example")]
    public void AnOriginThatIsNotHttpsOnTheRpIdIsRefused(string origin)
    {
        var issues = Check(new SetupSignInSection { RpId = "bazaar.example", Origins = [origin] });

        Assert.Contains(issues, issue => issue.Path == "signin.origins[0]");
    }

    [Fact]
    public void AChangedRpIdWithTheDefaultOriginIsRefusedSoBothAreStated()
    {
        var issues = Check(new SetupSignInSection { RpId = "bazaar.example" });

        Assert.Contains(issues, issue => issue.Path == "signin.origins[0]");
    }

    [Fact]
    public void NoOriginsAndTooManyOriginsAreRefused()
    {
        Assert.Contains(Check(new SetupSignInSection { Origins = [] }), issue => issue.Path == "signin.origins");

        var many = Enumerable.Range(0, 9).Select(i => $"https://h{i.ToString(System.Globalization.CultureInfo.InvariantCulture)}.bazaar.example").ToList();
        Assert.Contains(Check(new SetupSignInSection { RpId = "bazaar.example", Origins = many }), issue => issue.Path == "signin.origins");
    }

    [Fact]
    public void TheSectionIsAKnownPlanSectionAndAnUnknownSigninKeyIsRefusedByTheLoader()
    {
        Assert.True(SetupPlanSections.IsKnown("signin"));

        const string plan = """
            { "schemaVersion": 1, "install": { "companyName": "A", "companySlug": "a" }, "owner": { "displayName": "O" },
              "custody": { "kekProvider": "p", "kekRef": "env:K" }, "company": { "source": "blank" },
              "signin": { "rpId": "localhost", "bogus": 1 } }
            """;
        var result = SetupPlanLoader.Load(plan, new EmptyCatalog());

        Assert.Contains(result.Issues, issue => issue.Path.StartsWith("signin", StringComparison.Ordinal));
    }
}
