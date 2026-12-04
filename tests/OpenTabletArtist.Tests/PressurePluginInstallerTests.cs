using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using OpenTabletArtist.Domain;
using OpenTabletArtist.Services;
using Xunit;

namespace OpenTabletArtist.Tests;

public class PressurePluginInstallerTests
{
    [Fact]
    public void SourceCandidates_BundledLocationFirst()
    {
        var baseDir = Path.Combine("C:", "app");
        var first = PressurePluginPaths.SourceCandidates(baseDir).First();
        Assert.Equal(
            Path.GetFullPath(Path.Combine(baseDir, "BundledPlugins", "OpenTabletArtistDynamics", "OpenTabletArtist.Dynamics.dll")),
            first);
    }

    [Fact]
    public void SourceCandidates_IncludesDevBuildOutput()
    {
        var candidates = PressurePluginPaths.SourceCandidates(Path.Combine("C:", "repo", "OpenTabletArtist", "bin", "Debug", "net10.0")).ToList();
        Assert.Equal(3, candidates.Count);
        Assert.Contains(candidates, c => c.Contains(Path.Combine("plugins", "OpenTabletArtist.Dynamics")) && c.Contains(Path.Combine("bin", "Debug", "net10.0")));
    }

    [Fact]
    public void CopyIfNeeded_FreshThenUpToDate()
    {
        var dir = TempDir();
        try
        {
            var src = Path.Combine(dir, "src.dll");
            File.WriteAllText(src, "v1");
            var pluginDir = Path.Combine(dir, "plugins");

            Assert.Equal(PluginInstallOutcome.Installed, PressurePluginInstaller.CopyIfNeeded(src, pluginDir));
            var dest = Path.Combine(pluginDir, "OpenTabletArtistDynamics", "OpenTabletArtist.Dynamics.dll");
            Assert.True(File.Exists(dest));

            Assert.Equal(PluginInstallOutcome.None, PressurePluginInstaller.CopyIfNeeded(src, pluginDir)); // up to date
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void CopyIfNeeded_OverwriteReportsUpdated()
    {
        var dir = TempDir();
        try
        {
            var src = Path.Combine(dir, "src.dll");
            File.WriteAllText(src, "v1");
            var pluginDir = Path.Combine(dir, "plugins");
            Assert.Equal(PluginInstallOutcome.Installed, PressurePluginInstaller.CopyIfNeeded(src, pluginDir));

            File.WriteAllText(src, "v2-longer-content"); // different size + newer
            Assert.Equal(PluginInstallOutcome.Updated, PressurePluginInstaller.CopyIfNeeded(src, pluginDir));
            var dest = Path.Combine(pluginDir, "OpenTabletArtistDynamics", "OpenTabletArtist.Dynamics.dll");
            Assert.Equal("v2-longer-content", File.ReadAllText(dest));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void CopyFromArchiveIfNeeded_InstallsAndDeduplicates()
    {
        var dir = TempDir();
        try
        {
            var zipPath = Path.Combine(dir, PressurePluginPaths.ArchiveName);
            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                var entry = zip.CreateEntry(PressurePluginPaths.DllName);
                entry.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var writer = new StreamWriter(entry.Open());
                writer.Write("dll-bytes");
            }
            var pluginDir = Path.Combine(dir, "plugins");

            Assert.Equal(PluginInstallOutcome.Installed,
                PressurePluginInstaller.CopyFromArchiveIfNeeded(zipPath, pluginDir));
            var dest = Path.Combine(pluginDir, "OpenTabletArtistDynamics", "OpenTabletArtist.Dynamics.dll");
            Assert.Equal("dll-bytes", File.ReadAllText(dest));

            Assert.Equal(PluginInstallOutcome.None,
                PressurePluginInstaller.CopyFromArchiveIfNeeded(zipPath, pluginDir));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void CopyIfNeeded_MissingSource_IsNone()
        => Assert.Equal(PluginInstallOutcome.None,
            PressurePluginInstaller.CopyIfNeeded(Path.Combine("C:", "nope", "x.dll"), Path.Combine("C:", "plugins")));

    private static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), $"otdplug_{Guid.NewGuid():N}");
        Directory.CreateDirectory(d);
        return d;
    }
}
