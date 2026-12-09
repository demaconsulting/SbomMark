// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Diagnostics;

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package-level tests that consume the packed <c>DemaConsulting.SbomMark.MSBuild</c> package from a real
///     <c>dotnet pack</c> of a sample project.
/// </summary>
/// <remarks>
///     These tests exercise the package as a consumer gets it: NuGet restores it, imports its props and targets
///     (from <c>build/</c> for a direct reference and from <c>buildTransitive/</c> through a project reference),
///     and loads the task and the core library from <c>tools/netstandard2.0/</c>. They are the only tests that
///     catch a wrong path inside the package.
///
///     The package must be packed first. <c>build.ps1</c> and the CI build pack it into a folder and name that
///     folder in <c>SBOMMARK_TEST_PACKAGES_DIR</c>; without it the tests look in <c>test/packages/</c>, and they
///     are skipped when no package is found there.
/// </remarks>
public class PackageIntegrationTests
{
    /// <summary>
    ///     Name of the package under test.
    /// </summary>
    private const string PackageId = "DemaConsulting.SbomMark.MSBuild";

    /// <summary>
    ///     Message the placeholder task logs for the direct sample project.
    /// </summary>
    private const string NotImplementedMessage = "SBOM generation for 'SampleLib' is not implemented yet.";

    /// <summary>
    ///     Proves that packing a project that references the package runs the SbomMark task before the package
    ///     manifest is generated.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_NuGetPackage_PackProject_RunsSbomMarkTask()
    {
        // Arrange: a copy of the sample project that references the package under test
        var packagesDir = SkipIfPackageAbsent();
        RunInIsolation(packagesDir, "Direct", workDir =>
        {
            // Act: pack the sample project
            var result = RunDotnet(workDir, "pack", "SampleLib.csproj", "--configuration", "Release", "--output", "pkg");

            // Assert: the pack succeeds, the task ran, and the sample package was written
            Assert.True(result.ExitCode == 0, $"dotnet pack failed (exit {result.ExitCode}).\n{result.Output}");
            Assert.Contains(NotImplementedMessage, result.Output);
            Assert.Single(Directory.GetFiles(Path.Join(workDir, "pkg"), "SampleLib.*.nupkg"));
        });
    }

    /// <summary>
    ///     Proves that setting <c>SbomMarkEnabled</c> to <c>false</c> keeps the SbomMark task from running.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_NuGetPackage_SbomMarkDisabled_SkipsSbomMarkTask()
    {
        // Arrange: a copy of the sample project that references the package under test
        var packagesDir = SkipIfPackageAbsent();
        RunInIsolation(packagesDir, "Direct", workDir =>
        {
            // Act: pack the sample project with SbomMark turned off
            var result = RunDotnet(
                workDir, "pack", "SampleLib.csproj", "--configuration", "Release", "--output", "pkg",
                "-p:SbomMarkEnabled=false");

            // Assert: the pack succeeds without running the task
            Assert.True(result.ExitCode == 0, $"dotnet pack failed (exit {result.ExitCode}).\n{result.Output}");
            Assert.DoesNotContain(NotImplementedMessage, result.Output);
        });
    }

    /// <summary>
    ///     Proves that a project that gets the package only through a project reference imports the package's
    ///     buildTransitive props and targets, which run the SbomMark task when the project is packed.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_NuGetPackage_TransitiveConsumer_RunsSbomMarkTask()
    {
        // Arrange: SampleApp references SampleLib, which references the package under test
        var packagesDir = SkipIfPackageAbsent();
        RunInIsolation(packagesDir, "Transitive", workDir =>
        {
            // Act: pack SampleApp
            var appDir = Path.Join(workDir, "SampleApp");
            var result = RunDotnet(appDir, "pack", "SampleApp.csproj", "--configuration", "Release", "--output", "pkg");

            // Assert: the pack succeeds, NuGet imported the buildTransitive targets, and the task ran for SampleApp
            Assert.True(result.ExitCode == 0, $"dotnet pack failed (exit {result.ExitCode}).\n{result.Output}");
            var nugetTargets = File.ReadAllText(Path.Join(appDir, "obj", "SampleApp.csproj.nuget.g.targets"));
            Assert.Contains("buildTransitive", nugetTargets);
            Assert.Contains("DemaConsulting.SbomMark.MSBuild.targets", nugetTargets);
            Assert.Contains("SBOM generation for 'SampleApp' is not implemented yet.", result.Output);
        });
    }

    /// <summary>
    ///     Skips the calling test when the package under test has not been packed.
    /// </summary>
    /// <returns>The folder that holds the package.</returns>
    private static string SkipIfPackageAbsent()
    {
        var packagesDir = ResolvePackagesDir();
        if (FindPackage(packagesDir) == null)
        {
            Assert.Skip(
                $"No {PackageId} package found in '{packagesDir}'. Run 'pwsh ./build.ps1 -All', which packs it first.");
        }

        return packagesDir;
    }

    /// <summary>
    ///     Gets the folder that holds the package under test.
    /// </summary>
    /// <returns>The folder named by <c>SBOMMARK_TEST_PACKAGES_DIR</c>, or else <c>test/packages/</c>.</returns>
    private static string ResolvePackagesDir()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("SBOMMARK_TEST_PACKAGES_DIR");
        if (!string.IsNullOrEmpty(fromEnvironment))
        {
            return Path.GetFullPath(fromEnvironment);
        }

        // The test assembly is in test/DemaConsulting.SbomMark.MSBuild.PackageTests/bin/{Configuration}/{Framework}/
        var testBinDir = Path.GetDirectoryName(typeof(PackageIntegrationTests).Assembly.Location)!;
        return Path.GetFullPath(Path.Join(testBinDir, "..", "..", "..", "..", "packages"));
    }

    /// <summary>
    ///     Finds the package under test in a folder.
    /// </summary>
    /// <param name="packagesDir">The folder to search.</param>
    /// <returns>The package path, or <see langword="null"/> when the folder holds no package.</returns>
    private static string? FindPackage(string packagesDir) =>
        Directory.Exists(packagesDir)
            ? Directory.GetFiles(packagesDir, $"{PackageId}.*.nupkg")
                .FirstOrDefault(path => !path.EndsWith(".snupkg", StringComparison.OrdinalIgnoreCase))
            : null;

    /// <summary>
    ///     Runs an action in a new temporary folder that holds a copy of a fixture, set up to restore the package
    ///     under test from the packages folder, and deletes the folder afterward.
    /// </summary>
    /// <param name="packagesDir">The folder that holds the package under test.</param>
    /// <param name="fixture">The fixture folder below <c>Fixtures/</c>.</param>
    /// <param name="action">The action, given the path of the temporary folder.</param>
    private static void RunInIsolation(string packagesDir, string fixture, Action<string> action)
    {
        var testBinDir = Path.GetDirectoryName(typeof(PackageIntegrationTests).Assembly.Location)!;
        var fixtureDir = Path.Join(testBinDir, "Fixtures", fixture);
        var workDir = Path.Join(Path.GetTempPath(), $"sbommark-pkg-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workDir);

        try
        {
            // Copy the fixture, referencing the version of the package under test, which differs between local
            // and CI builds
            var packageVersion = Path.GetFileNameWithoutExtension(FindPackage(packagesDir)!)[(PackageId.Length + 1)..];
            foreach (var file in Directory.GetFiles(fixtureDir, "*", SearchOption.AllDirectories))
            {
                var target = Path.Join(workDir, Path.GetRelativePath(fixtureDir, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllText(
                    target,
                    File.ReadAllText(file).Replace(
                        $"Include=\"{PackageId}\" Version=\"0.0.0\"",
                        $"Include=\"{PackageId}\" Version=\"{packageVersion}\"",
                        StringComparison.Ordinal));
            }

            // Restore the package under test from the packages folder, and use a private package cache so a
            // cached package of the same version cannot shadow the freshly packed one
            File.WriteAllText(
                Path.Join(workDir, "nuget.config"),
                $"""
                <?xml version="1.0" encoding="utf-8"?>
                <configuration>
                  <config>
                    <add key="globalPackagesFolder" value="{Path.Join(workDir, "nuget-packages")}" />
                  </config>
                  <packageSources>
                    <clear />
                    <add key="local" value="{packagesDir}" />
                    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
                  </packageSources>
                </configuration>
                """);

            action(workDir);
        }
        finally
        {
            Directory.Delete(workDir, recursive: true);
        }
    }

    /// <summary>
    ///     Runs the <c>dotnet</c> command and captures its output.
    /// </summary>
    /// <param name="workDir">The working folder.</param>
    /// <param name="arguments">The command-line arguments.</param>
    /// <returns>The exit code and the combined standard output and standard error.</returns>
    private static (int ExitCode, string Output) RunDotnet(string workDir, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        // Keep the build server and the terminal logger out of the test, so the process ends with its output
        startInfo.ArgumentList.Add("--disable-build-servers");
        startInfo.ArgumentList.Add("-tl:off");
        startInfo.Environment["NUGET_PACKAGES"] = Path.Join(workDir, "nuget-packages");

        using var process = Process.Start(startInfo)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + error.Result);
    }
}
