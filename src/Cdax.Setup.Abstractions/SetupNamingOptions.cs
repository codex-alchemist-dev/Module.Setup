namespace Cdax.Setup;

/// <summary>
/// Operator-set naming rules for setup plans and templates. The module prefix is the only one today: a plan's module names
/// must start with <see cref="ModulePrefix"/> followed by a dot. The default keeps Bazaar's prefix; other programs set their own.
/// </summary>
public sealed record SetupNamingOptions
{
    /// <summary>The default: Bazaar's module prefix.</summary>
    public static SetupNamingOptions Default { get; } = new();

    /// <summary>Prefix every module name must carry, without the trailing dot. Letters, digits and dots only, starting with a letter.</summary>
    public string ModulePrefix { get; init; } = "Bazaar";
}
