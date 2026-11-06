using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

/// <summary>
/// The verified inventory identity of one shader plus the two Viewer selectors
/// that must reach it. Ray-tracing shaders of one state object share a DXIL
/// library hash, and identically named shaders of different state objects share
/// a Source-panel label, so neither the hash nor the label alone is a selector.
/// </summary>
internal sealed record ShaderSourceSelection(
    EventKey Scope,
    ShaderKey Shader,
    // Occurrence among Shader Pipelines rows matching the hash plus the exact
    // stage, name and parent pipeline cells. The inventory proves that tuple
    // unique, so this is zero; the sorted proxy order is never assumed.
    int SelectorOccurrence,
    string ComboLabel,
    // Occurrence of the label among the correlated shaders of the range
    // (ComboLabels, inventory order), the Source panel order observed on the
    // real DXR traces. The final provider must still contain the hash.
    int ComboOccurrence,
    IReadOnlyList<string> ComboLabels,
    int ComboIndex)
{
    // A later occurrence relies on the list order, so it is verified against
    // the Viewer's complete list before the result is accepted.
    public bool VerifyComboList => ComboOccurrence > 0;
}
