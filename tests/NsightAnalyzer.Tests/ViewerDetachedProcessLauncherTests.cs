using System.Diagnostics;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using Xunit;

namespace NsightAnalyzer.Tests;

public sealed class ViewerDetachedProcessLauncherTests
{
    [Fact]
    public void StartFallsBackWhenJobForbidsBreakaway()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var markerDirectory = Path.Combine(
            Path.GetTempPath(),
            $"nsight-analyzer-launcher-{Guid.NewGuid():N}");
        try
        {
            var comSpec = Environment.GetEnvironmentVariable("ComSpec");
            var executable = string.IsNullOrWhiteSpace(comSpec)
                ? Path.Combine(Environment.SystemDirectory, "cmd.exe")
                : comSpec;
            var startInfo = new ProcessStartInfo
            {
                FileName = executable,
                WorkingDirectory = Environment.SystemDirectory,
                WindowStyle = ProcessWindowStyle.Minimized,
            };
            startInfo.ArgumentList.Add("/c");
            startInfo.ArgumentList.Add("mkdir");
            startInfo.ArgumentList.Add(markerDirectory);

            using var process = ViewerDetachedProcessLauncher.Start(startInfo);
            Assert.True(process.Id > 0);
            Assert.True(process.WaitForExit(10_000));
            Assert.True(Directory.Exists(markerDirectory));
        }
        finally
        {
            if (Directory.Exists(markerDirectory))
            {
                Directory.Delete(markerDirectory, recursive: true);
            }
        }
    }
}
