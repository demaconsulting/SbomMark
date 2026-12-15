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
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     The result of a <c>dotnet</c> run: its exit code and its combined output.
/// </summary>
/// <param name="ExitCode">The exit code.</param>
/// <param name="Output">The combined standard output and standard error.</param>
internal sealed record DotnetResult(int ExitCode, string Output)
{
    /// <summary>
    ///     Asserts that the run succeeded.
    /// </summary>
    /// <returns>This result.</returns>
    public DotnetResult Succeeded()
    {
        Assert.True(ExitCode == 0, $"dotnet failed (exit {ExitCode}).\n{Output}");
        return this;
    }
}

/// <summary>
///     A temporary folder that holds a copy of a fixture and restores the package under test from the packages
///     folder, deleted on disposal.
/// </summary>
internal sealed class FixtureWorkspace : IDisposable
{
    /// <summary>
    ///     How long a <c>dotnet</c> run may take when the caller gives no limit.
    /// </summary>
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(10);

    /// <summary>
    ///     The folder that <see cref="Dispose"/> deletes: <see cref="Root"/>, or a folder above it.
    /// </summary>
    private readonly string _cleanupRoot;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FixtureWorkspace"/> class.
    /// </summary>
    /// <param name="root">The temporary folder.</param>
    /// <param name="cleanupRoot">The folder to delete on disposal, or null for <paramref name="root"/>.</param>
    public FixtureWorkspace(string root, string? cleanupRoot = null)
    {
        Root = root;
        _cleanupRoot = cleanupRoot ?? root;
    }

    /// <summary>
    ///     Gets the temporary folder.
    /// </summary>
    public string Root { get; }

    /// <summary>
    ///     Gets the folder that receives the packages: <c>pkg</c> inside the temporary folder.
    /// </summary>
    public string PackageFolder => Path.Join(Root, "pkg");

    /// <summary>
    ///     Gets the path of a file inside the temporary folder.
    /// </summary>
    /// <param name="relativePath">The path relative to the temporary folder.</param>
    /// <returns>The full path.</returns>
    public string PathOf(string relativePath) => Path.Join(Root, relativePath);

    /// <summary>
    ///     Packs a project into <see cref="PackageFolder"/>.
    /// </summary>
    /// <param name="project">The project path relative to the temporary folder.</param>
    /// <param name="arguments">More arguments, for example <c>-p:Name=Value</c>.</param>
    /// <returns>The result of <c>dotnet pack</c>.</returns>
    public DotnetResult Pack(string project, params string[] arguments) =>
        PackWithEnvironment(project, new Dictionary<string, string?>(), arguments);

    /// <summary>
    ///     Packs a project with environment variables set.
    /// </summary>
    /// <param name="project">The project path relative to the temporary folder.</param>
    /// <param name="environment">The environment variables to set; a null value removes the variable.</param>
    /// <param name="arguments">More arguments.</param>
    /// <returns>The result of <c>dotnet pack</c>.</returns>
    public DotnetResult PackWithEnvironment(string project, IDictionary<string, string?> environment, params string[] arguments) =>
        Dotnet(
            Path.GetDirectoryName(PathOf(project))!,
            environment,
            [
                "pack", Path.GetFileName(project), "--configuration", "Release", "--output", PackageFolder, .. arguments
            ]);

    /// <summary>
    ///     Finds the packages that match a pattern in <see cref="PackageFolder"/>.
    /// </summary>
    /// <param name="pattern">The file name pattern.</param>
    /// <returns>The full paths, in name order.</returns>
    public string[] Packages(string pattern)
    {
        var files = Directory.Exists(PackageFolder) ? Directory.GetFiles(PackageFolder, pattern) : [];
        Array.Sort(files, StringComparer.Ordinal);
        return files;
    }

    /// <summary>
    ///     Finds the only package that matches a pattern in <see cref="PackageFolder"/>.
    /// </summary>
    /// <param name="pattern">The file name pattern.</param>
    /// <returns>The full path.</returns>
    public string OnlyPackage(string pattern) => Assert.Single(Packages(pattern));

    /// <summary>
    ///     Runs <c>dotnet</c> in a folder of the temporary folder and captures its output.
    /// </summary>
    /// <param name="workingDirectory">The working folder.</param>
    /// <param name="environment">The environment variables to set; a null value removes the variable.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="nodeReuse">True to let MSBuild keep its worker nodes for the next build, as a developer build does.</param>
    /// <param name="timeout">How long the run may take before it is ended and reported as failed; ten minutes when null.</param>
    /// <returns>The exit code and the combined output.</returns>
    public static DotnetResult Dotnet(
        string workingDirectory,
        IDictionary<string, string?> environment,
        IReadOnlyList<string> arguments,
        bool nodeReuse = false,
        TimeSpan? timeout = null)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        // Keep the build server and the terminal logger out of the test, so the process ends with its output
        if (arguments.Count > 0 && arguments[0] is "pack" or "build" or "restore")
        {
            if (!nodeReuse)
            {
                startInfo.ArgumentList.Add("--disable-build-servers");
            }

            startInfo.ArgumentList.Add("-tl:off");
        }

        startInfo.Environment["NUGET_PACKAGES"] = PackageTestHarness.SharedPackageCache;

        // MSBuild reads environment variables as properties, so a build server's VERSION would version the sample
        // projects and change the identity that the tests expect
        foreach (var inherited in new[] { "VERSION", "Version", "PackageVersion", "SOURCE_DATE_EPOCH" })
        {
            startInfo.Environment.Remove(inherited);
        }

        foreach (var (name, value) in environment)
        {
            if (value == null)
            {
                startInfo.Environment.Remove(name);
            }
            else
            {
                startInfo.Environment[name] = value;
            }
        }

        // A run that does not end in time (a hung build) is ended and fails the test, so a hang cannot stall the suite
        using var process = Process.Start(startInfo)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(timeout ?? DefaultTimeout))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            return new DotnetResult(-1, $"dotnet {string.Join(" ", arguments)} did not finish within {timeout ?? DefaultTimeout} and was ended.\n{output.Result}{error.Result}");
        }

        process.WaitForExit();
        return new DotnetResult(process.ExitCode, output.Result + error.Result);
    }

    /// <summary>
    ///     Deletes the temporary folder.
    /// </summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(_cleanupRoot, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder that a stray process still holds is left for the operating system to clean up
        }
    }
}

/// <summary>
///     Finds the package under test and prepares fixture workspaces for the package tests.
/// </summary>
/// <remarks>
///     The package must be packed first. <c>build.ps1</c> and the CI build pack it into a folder and name that
///     folder in <c>SBOMMARK_TEST_PACKAGES_DIR</c>; without it the tests look in <c>test/packages/</c>, and they are
///     skipped when no package is found there. All tests of a run share one NuGet package cache that is named after
///     the hash of the package under test, so a rebuilt package of the same version never meets a stale cache.
/// </remarks>
internal static class PackageTestHarness
{
    /// <summary>
    ///     Name of the package under test.
    /// </summary>
    internal const string PackageId = "DemaConsulting.SbomMark.MSBuild";

    /// <summary>
    ///     The package cache that all tests of a run share, named after the content of the package under test.
    /// </summary>
    private static readonly Lazy<string> CacheFolder = new(CreateCacheFolder);

    /// <summary>
    ///     Gets the NuGet package cache that the tests share.
    /// </summary>
    internal static string SharedPackageCache => CacheFolder.Value;

    /// <summary>
    ///     Skips the calling test when the package under test has not been packed.
    /// </summary>
    /// <returns>The folder that holds the package.</returns>
    internal static string SkipIfPackageAbsent()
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
    internal static string ResolvePackagesDir()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("SBOMMARK_TEST_PACKAGES_DIR");
        if (!string.IsNullOrEmpty(fromEnvironment))
        {
            return Path.GetFullPath(fromEnvironment);
        }

        // The test assembly is in test/DemaConsulting.SbomMark.MSBuild.PackageTests/bin/{Configuration}/{Framework}/
        return Path.GetFullPath(Path.Join(TestBinDirectory, "..", "..", "..", "..", "packages"));
    }

    /// <summary>
    ///     Gets the version of the package under test.
    /// </summary>
    internal static string PackageVersion =>
        Path.GetFileNameWithoutExtension(FindPackage(ResolvePackagesDir())!)[(PackageId.Length + 1)..];

    /// <summary>
    ///     Gets the folder of the test assembly.
    /// </summary>
    internal static string TestBinDirectory => Path.GetDirectoryName(typeof(PackageTestHarness).Assembly.Location)!;

    /// <summary>
    ///     Finds the package under test in a folder.
    /// </summary>
    /// <param name="packagesDir">The folder to search.</param>
    /// <returns>The package path, or <see langword="null"/> when the folder holds no package.</returns>
    internal static string? FindPackage(string packagesDir) =>
        Directory.Exists(packagesDir)
            ? Directory.GetFiles(packagesDir, $"{PackageId}.*.nupkg")
                .FirstOrDefault(path => !path.EndsWith(".snupkg", StringComparison.OrdinalIgnoreCase))
            : null;

    /// <summary>
    ///     Copies a fixture into a new temporary folder that is set up to restore the package under test from the
    ///     packages folder.
    /// </summary>
    /// <param name="fixture">The fixture folder below <c>Fixtures/</c>.</param>
    /// <param name="extraSources">More NuGet sources, for example the pack output of another project.</param>
    /// <returns>The workspace; dispose it to delete the folder.</returns>
    internal static FixtureWorkspace Prepare(string fixture, params string[] extraSources) =>
        PrepareAt(fixture, null, extraSources);

    /// <summary>
    ///     Copies a fixture into a folder below a new temporary folder, so that the path of the workspace is
    ///     controlled: it can hold blanks and characters outside ASCII, as the checkout of a developer may.
    /// </summary>
    /// <param name="fixture">The fixture folder below <c>Fixtures/</c>.</param>
    /// <param name="relativeRoot">The path of the workspace below the temporary folder, or null for the temporary folder.</param>
    /// <param name="extraSources">More NuGet sources, for example the pack output of another project.</param>
    /// <returns>The workspace; dispose it to delete the temporary folder.</returns>
    internal static FixtureWorkspace PrepareAt(string fixture, string? relativeRoot, params string[] extraSources)
    {
        var packagesDir = SkipIfPackageAbsent();
        var cleanupRoot = Path.Join(Path.GetTempPath(), $"sbommark-pkg-test-{Guid.NewGuid():N}");
        var workspace = new FixtureWorkspace(relativeRoot == null ? cleanupRoot : Path.GetFullPath(Path.Join(cleanupRoot, relativeRoot)), cleanupRoot);
        Directory.CreateDirectory(workspace.Root);
        try
        {
            // Copy the fixture, referencing the version of the package under test, which differs between local and
            // CI builds
            var fixtureDir = Path.Join(TestBinDirectory, "Fixtures", fixture);
            var packageVersion = Path.GetFileNameWithoutExtension(FindPackage(packagesDir)!)[(PackageId.Length + 1)..];
            foreach (var file in Directory.GetFiles(fixtureDir, "*", SearchOption.AllDirectories))
            {
                var target = Path.Join(workspace.Root, Path.GetRelativePath(fixtureDir, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllText(
                    target,
                    File.ReadAllText(file).Replace(
                        $"Include=\"{PackageId}\" Version=\"0.0.0\"",
                        $"Include=\"{PackageId}\" Version=\"{packageVersion}\"",
                        StringComparison.Ordinal));
            }

            // Restore the package under test from the packages folder, before nuget.org
            var sources = new StringBuilder();
            sources.AppendLine($"    <add key=\"local\" value=\"{packagesDir}\" />");
            for (var i = 0; i < extraSources.Length; i++)
            {
                sources.AppendLine($"    <add key=\"extra{i}\" value=\"{extraSources[i]}\" />");
            }

            File.WriteAllText(
                Path.Join(workspace.Root, "nuget.config"),
                $"""
                <?xml version="1.0" encoding="utf-8"?>
                <configuration>
                  <config>
                    <add key="globalPackagesFolder" value="{SharedPackageCache}" />
                  </config>
                  <packageSources>
                    <clear />
                {sources}    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
                  </packageSources>
                </configuration>
                """);
            return workspace;
        }
        catch
        {
            workspace.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Reads the entries of a package.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <returns>The entry names, in package order.</returns>
    internal static List<string> EntryNames(string package)
    {
        using var archive = ZipFile.OpenRead(package);
        return [.. archive.Entries.Select(e => e.FullName)];
    }

    /// <summary>
    ///     Reads an entry of a package as bytes.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <param name="entry">The entry name.</param>
    /// <returns>The bytes.</returns>
    internal static byte[] EntryBytes(string package, string entry)
    {
        using var archive = ZipFile.OpenRead(package);
        using var stream = (archive.GetEntry(entry) ?? throw new FileNotFoundException($"{package} has no entry {entry}")).Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>
    ///     Reads an entry of a package as text.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <param name="entry">The entry name.</param>
    /// <returns>The UTF-8 text.</returns>
    internal static string EntryText(string package, string entry) => Encoding.UTF8.GetString(EntryBytes(package, entry));

    /// <summary>
    ///     Reads the embedded CycloneDX SBOM of a package.
    /// </summary>
    /// <param name="package">The package path.</param>
    /// <returns>The parsed document.</returns>
    internal static JsonDocument CycloneDx(string package) =>
        JsonDocument.Parse(EntryBytes(package, "_manifest/cyclonedx_1.6/manifest.cdx.json"));

    /// <summary>
    ///     Creates the cache folder.
    /// </summary>
    /// <returns>The folder named after the hash of the package under test.</returns>
    private static string CreateCacheFolder()
    {
        var package = FindPackage(ResolvePackagesDir());
        var hash = package == null ? "none" : Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(package)))[..16];
        var folder = Path.Join(Path.GetTempPath(), $"sbommark-pkg-cache-{hash}");
        Directory.CreateDirectory(folder);
        return folder;
    }
}
