using Xunit;

namespace Module.Setup.Tests;

public sealed class SecretReferenceTests
{
    [Theory]
    [InlineData(SecretReferenceFamily.Env)]
    [InlineData(SecretReferenceFamily.File)]
    [InlineData(SecretReferenceFamily.Dpapi)]
    [InlineData(SecretReferenceFamily.SystemdCreds)]
    [InlineData(SecretReferenceFamily.SecretStore)]
    public void ClassifyRecognisesEachFamilyPrefix(SecretReferenceFamily family)
    {
        var text = SecretReferences.PrefixOf(family) + "EXAMPLE_NAME";

        Assert.Equal(family, SecretReferences.Classify(text));
    }

    [Fact]
    public void ClassifyReturnsNoneForPlainText()
    {
        Assert.Equal(SecretReferenceFamily.None, SecretReferences.Classify("plain-value"));
    }

    [Fact]
    public void IsValidRejectsFamiliesThatAreNotAllowed()
    {
        var text = SecretReferences.PrefixOf(SecretReferenceFamily.Env) + "EXAMPLE_NAME";

        Assert.False(SecretReferences.IsValid(text, SecretReferences.SecretStoreFamilies));
    }
}
