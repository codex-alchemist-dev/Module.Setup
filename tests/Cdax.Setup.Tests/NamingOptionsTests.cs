using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cdax.Setup.Tests;

public sealed class NamingOptionsTests
{
    [Fact]
    public void DefaultsAreNeutral()
    {
        var defaults = SetupNamingOptions.Default;

        Assert.Equal("App", defaults.ModulePrefix);
        Assert.Equal("cdax-setup.json", defaults.ConfigFileName);
        Assert.Equal("secret://app/", defaults.SecretScheme);
        Assert.Equal("CDAX__SETUP__", defaults.EnvironmentPrefix);
        Assert.Equal("cdax-template-hash/v1", defaults.TemplateHashHeader);
    }

    [Fact]
    public void DefaultsContainNoHostPrefix()
    {
        var defaults = SetupNamingOptions.Default;
        var values = new[]
        {
            defaults.ModulePrefix, defaults.ConfigFileName, defaults.SecretScheme, defaults.EnvironmentPrefix, defaults.TemplateHashHeader,
        };

        // The one place the host name appears: the assertion that no default carries it (doc 85 P-02).
        Assert.All(values, value => Assert.DoesNotContain("bazaar", value, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void DefaultAcceptsNeutralModuleNamesOnly()
    {
        Assert.True(SetupPlanValidator.IsModuleName("App.Thing", SetupNamingOptions.Default));
        Assert.False(SetupPlanValidator.IsModuleName("Other.Thing", SetupNamingOptions.Default));
    }

    [Fact]
    public void CustomPrefixAcceptsItsOwnNamesOnly()
    {
        var naming = new SetupNamingOptions { ModulePrefix = "Acme" };

        Assert.True(SetupPlanValidator.IsModuleName("Acme.Thing", naming));
        Assert.False(SetupPlanValidator.IsModuleName("Other.Thing", naming));
    }

    [Fact]
    public void PrefixIsEscapedSoDotsAreLiteral()
    {
        var naming = new SetupNamingOptions { ModulePrefix = "A.B" };

        Assert.False(SetupPlanValidator.IsModuleName("AxB.Thing", naming));
        Assert.True(SetupPlanValidator.IsModuleName("A.B.Thing", naming));
    }

    [Fact]
    public void HostSecretSchemeIsUsedAndNeutralDefaultRefusesOtherSchemes()
    {
        var naming = new SetupNamingOptions { SecretScheme = "secret://acme/" };

        Assert.Equal(SecretReferenceFamily.SecretStore, SecretReferences.Classify("secret://acme/key", naming));
        Assert.True(SecretReferences.IsValid("secret://acme/key", SecretReferences.SecretStoreFamilies, naming));
        Assert.Equal("secret://acme/", SecretReferences.PrefixOf(SecretReferenceFamily.SecretStore, naming));

        Assert.Equal(SecretReferenceFamily.None, SecretReferences.Classify("secret://acme/key"));
        Assert.Equal(SecretReferenceFamily.SecretStore, SecretReferences.Classify("secret://app/key"));
    }

    [Fact]
    public void HostEnvironmentPrefixIsUsedInsteadOfTheDefault()
    {
        var naming = new SetupNamingOptions { EnvironmentPrefix = "ACME__SETUP__" };
        var environment = new Dictionary<string, string?> { ["ACME__SETUP__INSTALL__COMPANYNAME"] = "Example" };

        Assert.True(SetupDoorOverlay.HasEnvironmentOverrides(environment, naming));
        Assert.False(SetupDoorOverlay.HasEnvironmentOverrides(environment));
    }

    [Fact]
    public void HostTemplateHashHeaderChangesTheHash()
    {
        var template = new SetupTemplate { Id = "example", Version = "1.0.0" };
        var seeds = new Dictionary<string, byte[]> { ["seed.md"] = "seed"u8.ToArray() };

        var neutral = TemplateHash.Compute(template, seeds);
        var again = TemplateHash.Compute(template, seeds, SetupNamingOptions.Default);
        var hosted = TemplateHash.Compute(template, seeds, new SetupNamingOptions { TemplateHashHeader = "acme-template-hash/v1" });

        Assert.Equal(neutral, again);
        Assert.NotEqual(neutral, hosted);
    }

    [Fact]
    public void AddCdaxSetupRegistersTheHostNaming()
    {
        var services = new FakeServices();
        var naming = new SetupNamingOptions { ConfigFileName = "acme-setup.json" };

        var returned = services.AddCdaxSetup(naming);

        var descriptor = Assert.Single(services);
        Assert.Same(services, returned);
        Assert.Equal(typeof(SetupNamingOptions), descriptor.ServiceType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Same(naming, descriptor.ImplementationInstance);
    }

    [Fact]
    public void AddCdaxSetupWithoutArgumentRegistersTheNeutralDefault()
    {
        var services = new FakeServices();

        services.AddCdaxSetup();

        var descriptor = Assert.Single(services);
        Assert.Same(SetupNamingOptions.Default, descriptor.ImplementationInstance);
    }

    /// <summary>A minimal collection for the adapter test: the container's list of descriptors, with no provider needed.</summary>
    private sealed class FakeServices : List<ServiceDescriptor>, IServiceCollection
    {
    }
}
