using System.Diagnostics;

namespace NsightAnalyzer.Adapters.NsightCapture2026_2;

internal sealed record CaptureReplayTarget(
    string AdapterName,
    string CompatibilityProfile,
    string FileProductVersion,
    string ProductVersion,
    string ProductBuild,
    string ProductSku,
    string DefaultReplayerPath)
{
    public string VersionOutput =>
        $"Version: {ProductVersion} (build {ProductBuild}) ({ProductSku})";
}

internal static class CaptureReplayTargets
{
    // This is the only Graphics Capture decoder closed by a real fixture. Do
    // not infer support for another Nsight installation from the GPU Trace host table.
    internal static CaptureReplayTarget Verified2026_2 { get; } = new(
        "NsightCaptureReplay2026_2",
        "NsightGraphicsCaptureMetadataV1",
        "2026.2",
        "2026.2.0.0",
        "37991608",
        "public-release",
        @"C:\Program Files\NVIDIA Corporation\Nsight Graphics 2026.2.0\host\windows-desktop-nomad-x64\ngfx-replay.exe");

    internal static string ResolveReplayerPath(string? overridePath) =>
        string.IsNullOrWhiteSpace(overridePath)
            ? Verified2026_2.DefaultReplayerPath
            : Path.GetFullPath(overridePath);

    internal static bool MatchesFileVersion(string path)
    {
        if (!File.Exists(path)) return false;
        var version = FileVersionInfo.GetVersionInfo(path);
        return string.Equals(version.ProductVersion,
            Verified2026_2.FileProductVersion, StringComparison.Ordinal);
    }
}

internal sealed record CaptureViewerTarget(
    string AdapterName,
    string CompatibilityProfile,
    string FileProductVersion,
    string ProductVersion,
    string ProductBuild,
    string ProductSku,
    string NsightVersion,
    string QtRuntimeVersion,
    string QtCompileVersion,
    string DefaultViewerPath)
{
    public string ApplicationVersion =>
        $"{ProductVersion} (build {ProductBuild}) ({ProductSku})";
}

internal static class CaptureViewerTargets
{
    internal static CaptureViewerTarget Verified2026_2 { get; } = new(
        "NsightCaptureViewer2026_2",
        "NsightGraphicsCaptureReplayV1",
        "2026.2",
        "2026.2.0.0",
        "37991608",
        "public-release",
        "2026.2.0",
        "6.8.1",
        "6.8.1",
        @"C:\Program Files\NVIDIA Corporation\Nsight Graphics 2026.2.0\host\windows-desktop-nomad-x64\ngfx-ui.exe");

    internal static string ResolveViewerPath(string? overridePath) =>
        string.IsNullOrWhiteSpace(overridePath)
            ? Verified2026_2.DefaultViewerPath
            : Path.GetFullPath(overridePath);

    internal static bool MatchesFileVersion(string path)
    {
        if (!File.Exists(path)) return false;
        var version = FileVersionInfo.GetVersionInfo(path);
        return string.Equals(version.ProductVersion,
            Verified2026_2.FileProductVersion, StringComparison.Ordinal);
    }

    internal static string ReplayerBeside(string viewerPath) =>
        Path.Combine(Path.GetDirectoryName(viewerPath)!, "ngfx-replay.exe");
}
