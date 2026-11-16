using System.Globalization;
using System.Security.Cryptography;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Core;

internal sealed record CaptureArtifact(
    string FullPath,
    string FileName,
    long ByteLength,
    DateTime LastWriteTimeUtc,
    string IdentityMode,
    string ArtifactIdentity,
    string? Sha256,
    string ReportId)
{
    public CaptureArtifactInfo ToContract() =>
        new(FileName, ByteLength, LastWriteTimeUtc, IdentityMode, ArtifactIdentity, Sha256);
}

internal sealed record CaptureArtifactOpenResult(
    CaptureArtifact? Artifact,
    OperationError? Error)
{
    public bool IsSuccess => Artifact is not null;
}

internal static class CaptureArtifactReader
{
    public static async Task<CaptureArtifactOpenResult> OpenAsync(
        string capturePath,
        string identityMode,
        int timeoutMs)
    {
        if (string.IsNullOrWhiteSpace(capturePath))
        {
            return Fail(ErrorCategory.InvalidInput, "capture.path_required",
                "A .ngfx-capture path is required.");
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(capturePath);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Fail(ErrorCategory.InvalidInput, "capture.path_invalid",
                "The Graphics Capture path is invalid.", exception.GetType().Name);
        }

        if (!Path.GetExtension(fullPath).Equals(
                ".ngfx-capture", StringComparison.OrdinalIgnoreCase))
        {
            return Fail(ErrorCategory.InvalidInput, "capture.extension_invalid",
                "The input must have the fixture-verified .ngfx-capture extension.");
        }

        FileSnapshot before;
        try
        {
            before = Snapshot(fullPath);
        }
        catch (FileNotFoundException)
        {
            return Fail(ErrorCategory.NotFound, "capture.not_found",
                "The Graphics Capture file was not found.");
        }
        catch (Exception exception) when (
            exception is UnauthorizedAccessException or IOException)
        {
            return Fail(ErrorCategory.Unavailable, "capture.file_unreadable",
                "The Graphics Capture file metadata could not be read.",
                exception.GetType().Name);
        }

        if (before.ByteLength == 0)
        {
            return Fail(ErrorCategory.InvalidInput, "capture.file_empty",
                "The Graphics Capture file is empty.");
        }

        string? sha256 = null;
        var artifactIdentity = string.Create(
            CultureInfo.InvariantCulture,
            $"localWeak:pathSha256={Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(fullPath.ToUpperInvariant())))}:length={before.ByteLength}:mtimeUtcTicks={before.LastWriteTimeUtc.Ticks}");
        if (identityMode.Equals("sha256", StringComparison.Ordinal))
        {
            try
            {
                using var cancellation = new CancellationTokenSource(timeoutMs);
                await using var stream = new FileStream(
                    fullPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                    1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                sha256 = Convert.ToHexString(
                    await SHA256.HashDataAsync(stream, cancellation.Token));
            }
            catch (OperationCanceledException)
            {
                return Fail(ErrorCategory.Timeout, "capture.hash_timeout",
                    "Computing the Graphics Capture SHA-256 exceeded the timeout.",
                    $"timeoutMs={timeoutMs}");
            }
            catch (Exception exception) when (
                exception is FileNotFoundException or UnauthorizedAccessException or IOException)
            {
                return Fail(ErrorCategory.Unavailable, "capture.file_unreadable",
                    "The Graphics Capture file could not be read for hashing.",
                    exception.GetType().Name);
            }

            try
            {
                if (before != Snapshot(fullPath))
                {
                    return Fail(ErrorCategory.Unavailable, "capture.file_changed",
                        "The Graphics Capture file changed while it was being hashed.");
                }
            }
            catch (Exception exception) when (
                exception is FileNotFoundException or UnauthorizedAccessException or IOException)
            {
                return Fail(ErrorCategory.Unavailable, "capture.file_changed",
                    "The Graphics Capture file could not be revalidated after hashing.",
                    exception.GetType().Name);
            }
            artifactIdentity = $"sha256:{sha256}";
        }

        var fileName = Path.GetFileName(fullPath);
        var reportId = string.Create(CultureInfo.InvariantCulture,
            $"{fileName}:{before.ByteLength}:{before.LastWriteTimeUtc.Ticks}");
        return new(new(fullPath, fileName, before.ByteLength, before.LastWriteTimeUtc,
            identityMode, artifactIdentity, sha256, reportId), null);
    }

    internal static bool MatchesSnapshot(CaptureArtifact artifact)
    {
        try
        {
            var current = Snapshot(artifact.FullPath);
            return current.ByteLength == artifact.ByteLength &&
                current.LastWriteTimeUtc == artifact.LastWriteTimeUtc;
        }
        catch (Exception exception) when (
            exception is FileNotFoundException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static FileSnapshot Snapshot(string fullPath)
    {
        var item = new FileInfo(fullPath);
        if (!item.Exists)
        {
            throw new FileNotFoundException("Capture file not found.", fullPath);
        }
        return new(item.Length, item.LastWriteTimeUtc);
    }

    private static CaptureArtifactOpenResult Fail(
        ErrorCategory category,
        string code,
        string message,
        string? detail = null) =>
        new(null, new(category, code, message, detail));

    private sealed record FileSnapshot(long ByteLength, DateTime LastWriteTimeUtc);
}
