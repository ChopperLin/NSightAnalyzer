using System.Text.RegularExpressions;
using Xunit;

namespace NsightAnalyzer.Tests;

// These layers share an assembly, so compilation alone cannot catch an
// accidental upward dependency. Keep the architectural boundary explicit.
public sealed class LayerBoundaryTests
{
    [Theory]
    [InlineData("Core", "Adapters|Operations|Wrappers|Cli")]
    [InlineData("Contracts", "Adapters|Operations|Wrappers|Cli")]
    [InlineData("Adapters", "Operations|Wrappers|Cli")]
    [InlineData("Wrappers", "Adapters")]
    public void LayersDoNotDependOnImplementationDetailsAboveOrBelowTheirBoundary(
        string layer, string forbiddenNamespaces)
    {
        var root = RepositoryRoot();
        var directory = Path.Combine(root, "src", "NsightAnalyzer", layer);
        var pattern = new Regex(@"\bNsightAnalyzer\.(?:" + forbiddenNamespaces + @")\b",
            RegexOptions.CultureInvariant);
        var violations = Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(file => pattern.IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(root, file)).ToArray();
        Assert.True(violations.Length == 0, "Layer dependency violations: " + string.Join(", ", violations));
    }

    [Fact]
    public void FactOperationsDoNotContainViewerModelOrActivationDetails()
    {
        var root = RepositoryRoot();
        var directory = Path.Combine(root, "src", "NsightAnalyzer", "Operations");
        var transportAndDiscovery = new HashSet<string>(StringComparer.Ordinal)
        {
            "CapabilitiesOperation.cs", "DoctorOperation.cs",
            "ViewerSessionOpenOperation.cs", "ViewerSessionCloseOperation.cs",
        };
        var details = new Regex(@"\bBridgeProjection\b|\bViewerProbeMode\b|\bNV::|FlatTabPanel_|MODEL_SELECT_|MODEL_CLASS_MATCH|ACTIVATE_PANEL",
            RegexOptions.CultureInvariant);
        var violations = Directory.EnumerateFiles(directory, "*.cs")
            .Where(file => !transportAndDiscovery.Contains(Path.GetFileName(file)))
            .Where(file => details.IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(root, file)).ToArray();
        Assert.True(violations.Length == 0, "Viewer details escaped the adapter: " + string.Join(", ", violations));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (var depth = 0; directory is not null && depth < 10; depth++, directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "NSightAnalyzer.slnx"))) return directory.FullName;
        throw new InvalidOperationException("Architecture checks require the source checkout.");
    }
}
