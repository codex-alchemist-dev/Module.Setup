using Xunit;

namespace Cdax.Setup.Tests;

public sealed class NamingOptionsTests
{
    [Fact]
    public void DefaultPrefixIsBazaar()
    {
        Assert.Equal("Bazaar", SetupNamingOptions.Default.ModulePrefix);
    }

    [Fact]
    public void DefaultAcceptsBazaarModuleNamesOnly()
    {
        Assert.True(SetupPlanValidator.IsModuleName("Bazaar.GC", SetupNamingOptions.Default));
        Assert.False(SetupPlanValidator.IsModuleName("Acme.Thing", SetupNamingOptions.Default));
    }

    [Fact]
    public void CustomPrefixAcceptsItsOwnNamesOnly()
    {
        var naming = new SetupNamingOptions { ModulePrefix = "Acme" };

        Assert.True(SetupPlanValidator.IsModuleName("Acme.Thing", naming));
        Assert.False(SetupPlanValidator.IsModuleName("Bazaar.GC", naming));
    }

    [Fact]
    public void PrefixIsEscapedSoDotsAreLiteral()
    {
        var naming = new SetupNamingOptions { ModulePrefix = "A.B" };

        Assert.False(SetupPlanValidator.IsModuleName("AxB.Thing", naming));
        Assert.True(SetupPlanValidator.IsModuleName("A.B.Thing", naming));
    }
}
