using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Cdax.Setup.Tests;

// Reflection over the libraries' own public surface, in a test project: trimming and single-file concerns do not apply.
#pragma warning disable IL2026, IL2075, IL3000

/// <summary>
/// The P-01 vocabulary scan (doc 85): the public types, members and XML docs of both libraries hold no host or consumer terms.
/// The default values a host would otherwise inherit are scanned too.
/// </summary>
public sealed partial class VocabularyTests
{
    // "gc" is matched as a whole word so that unrelated words are not caught.
    [GeneratedRegex(@"bazaar|agent|soul|kanban|freellmapi|\bgc\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Forbidden();

    /// <summary>Genuinely unavoidable hits, each with its reason. Empty on purpose: add an entry only with a reason.</summary>
    private static readonly Dictionary<string, string> _allowed = new(StringComparer.Ordinal);

    private static readonly Assembly[] _assemblies = [typeof(SetupPlan).Assembly, typeof(SetupPlanLoader).Assembly];

    [Fact]
    public void PublicTypesAndMembersHaveNoForbiddenTerms()
    {
        var hits = new List<string>();
        foreach (var type in _assemblies.SelectMany(a => a.GetExportedTypes()))
        {
            Check(type.FullName!, hits);
            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (member is MethodBase { IsPublic: false, IsFamily: false, IsFamilyOrAssembly: false })
                {
                    continue;
                }

                Check(type.FullName + "." + member.Name, hits);
                if (member is MethodBase method)
                {
                    foreach (var parameter in method.GetParameters())
                    {
                        Check(type.FullName + "." + member.Name + "(" + parameter.Name + ")", hits);
                    }
                }
            }
        }

        Assert.Empty(hits);
    }

    [Fact]
    public void XmlDocsHaveNoForbiddenTerms()
    {
        var hits = new List<string>();
        foreach (var assembly in _assemblies)
        {
            var file = Path.Combine(AppContext.BaseDirectory, assembly.GetName().Name + ".xml");
            Assert.True(File.Exists(file), "XML docs are copied next to the assembly: " + file);
            foreach (var member in XDocument.Load(file).Descendants("member"))
            {
                var text = string.Concat(member.DescendantNodes().OfType<XText>().Select(t => t.Value));
                Check((string?)member.Attribute("name") + " :: " + text, hits);
            }
        }

        Assert.Empty(hits);
    }

    [Fact]
    public void ShippedDefaultsHaveNoForbiddenTerms()
    {
        var naming = SetupNamingOptions.Default;
        var values = new List<string>
        {
            naming.ModulePrefix, naming.ConfigFileName, naming.SecretScheme, naming.EnvironmentPrefix, naming.TemplateHashHeader,
        };
        values.AddRange(naming.MailBackends);
        values.AddRange(naming.ModelSources.Entries.SelectMany(e => e.Aliases.Prepend(e.Id).Append(e.Kind).Append(e.BaseUrl)));
        values.AddRange(SetupPlanSections.All.Select(s => s.Id));
        values.AddRange(SetupPlanSections.All.SelectMany(s => s.PlanPaths));
        values.AddRange(SetupPlanCanonicalizer.Leaves(SetupPlanCanonicalizer.ToNode(new SetupPlan())).Keys);

        var hits = new List<string>();
        values.ForEach(value => Check(value, hits));

        Assert.Empty(hits);
    }

    private static void Check(string text, List<string> hits)
    {
        if (Forbidden().IsMatch(text) && !_allowed.Keys.Any(allowed => text.Contains(allowed, StringComparison.Ordinal)))
        {
            hits.Add(text);
        }
    }
}
