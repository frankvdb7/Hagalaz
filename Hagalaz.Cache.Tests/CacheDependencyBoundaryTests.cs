using System.Text.Json;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Cache.Types;
using Xunit;

namespace Hagalaz.Cache.Tests;

public sealed class CacheDependencyBoundaryTests
{
    private static readonly HashSet<string> AllowedSkiaProjects = new(StringComparer.OrdinalIgnoreCase)
    {
        "Hagalaz.Services.Cache",
        "Hagalaz.Services.Cache.Tests",
        "Hagalaz.Benchmarks"
    };

    [Fact]
    public void CoreCacheAssemblies_DoNotReferenceGraphicsLibraries()
    {
        foreach (var assembly in new[] { typeof(ISpriteType).Assembly, typeof(SpriteType).Assembly })
        {
            var forbidden = assembly.GetReferencedAssemblies()
                .Select(name => name.Name ?? string.Empty)
                .Where(IsGraphicsLibrary)
                .ToArray();

            Assert.Empty(forbidden);
        }
    }

    [Fact]
    public void CacheTestsDepsJson_DoesNotContainGraphicsLibraries()
    {
        var depsPath = Path.Combine(AppContext.BaseDirectory, "Hagalaz.Cache.Tests.deps.json");
        Assert.True(File.Exists(depsPath), $"Expected deps manifest at {depsPath}.");

        using var document = JsonDocument.Parse(File.ReadAllText(depsPath));
        var forbidden = document.RootElement.GetProperty("libraries")
            .EnumerateObject()
            .Select(entry => entry.Name.Split('/')[0])
            .Where(IsGraphicsLibrary)
            .ToArray();

        Assert.Empty(forbidden);
    }

    [Fact]
    public void SolutionLockFiles_ExcludeImageSharpAndConfineSkiaSharpToImagingProjects()
    {
        var repoRoot = FindSolutionRoot();
        var lockFiles = Directory.EnumerateDirectories(repoRoot)
            .Where(dir => !Path.GetFileName(dir).StartsWith('.'))
            .Select(dir => Path.Combine(dir, "packages.lock.json"))
            .Where(File.Exists)
            .ToArray();

        Assert.NotEmpty(lockFiles);

        var violations = new List<string>();
        foreach (var lockFile in lockFiles)
        {
            var projectName = Path.GetFileName(Path.GetDirectoryName(lockFile)!);
            using var document = JsonDocument.Parse(File.ReadAllText(lockFile));
            if (!document.RootElement.TryGetProperty("dependencies", out var dependencies))
            {
                continue;
            }

            foreach (var framework in dependencies.EnumerateObject())
            {
                foreach (var package in framework.Value.EnumerateObject())
                {
                    if (package.Name.StartsWith("SixLabors.", StringComparison.OrdinalIgnoreCase))
                    {
                        violations.Add($"{projectName} references forbidden package {package.Name}");
                    }

                    if (package.Name.StartsWith("SkiaSharp", StringComparison.OrdinalIgnoreCase)
                        && !AllowedSkiaProjects.Contains(projectName))
                    {
                        violations.Add($"{projectName} unexpectedly references {package.Name}");
                    }
                }
            }
        }

        Assert.Empty(violations);
    }

    private static bool IsGraphicsLibrary(string name) =>
        name.StartsWith("SixLabors.", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("SkiaSharp", StringComparison.OrdinalIgnoreCase);

    private static string FindSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Hagalaz.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Hagalaz.sln above the test output directory.");
    }
}
