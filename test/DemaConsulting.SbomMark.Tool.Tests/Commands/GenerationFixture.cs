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

using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DemaConsulting.SbomMark.Tool.Cli;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     A temporary folder that is deleted when disposed.
/// </summary>
internal sealed class TestFolder : IDisposable
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="TestFolder"/> class and creates the folder.
    /// </summary>
    public TestFolder()
    {
        Path = System.IO.Path.Join(System.IO.Path.GetTempPath(), $"sbommark_tool_tests_{Guid.NewGuid()}");
        Directory.CreateDirectory(Path);
    }

    /// <summary>
    ///     Gets the path of the folder.
    /// </summary>
    public string Path { get; }

    /// <summary>
    ///     Combines the folder path with a relative path.
    /// </summary>
    /// <param name="relativePath">The relative path.</param>
    /// <returns>The combined path.</returns>
    public string Combine(string relativePath) => System.IO.Path.Join(Path, relativePath);

    /// <summary>
    ///     Deletes the folder and its content; a failure to delete is ignored.
    /// </summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover temporary folder does not fail a test
        }
    }
}

/// <summary>
///     Runs a command of the tool on a <see cref="Context"/> whose output goes to a log file.
/// </summary>
internal static class CommandRunner
{
    /// <summary>
    ///     Creates a silent context that logs to a file in a folder, runs a command on it and reads the log.
    /// </summary>
    /// <param name="command">The command to run, such as <c>GenerateCommand.Run</c>.</param>
    /// <param name="folder">The folder that receives the log file.</param>
    /// <param name="log">Everything the context wrote, in order, with errors included.</param>
    /// <param name="args">The command-line arguments, which must name the command.</param>
    /// <returns>The exit code of the context.</returns>
    public static int Run(Action<Context> command, TestFolder folder, out string log, params string[] args)
    {
        var logFile = folder.Combine("command.log");
        int exitCode;
        using (var context = Context.Create([.. args, "--silent", "--log", logFile]))
        {
            command(context);
            exitCode = context.ExitCode;
        }

        log = File.ReadAllText(logFile);
        return exitCode;
    }
}

/// <summary>
///     Runs the tool in process with its console output captured.
/// </summary>
internal static class InProcessTool
{
    /// <summary>
    ///     Runs <see cref="Program.Main"/> and captures what it writes to the console.
    /// </summary>
    /// <param name="output">The standard output.</param>
    /// <param name="error">The standard error.</param>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code.</returns>
    /// <remarks>
    ///     Replaces the console writers for the duration of the call, so a test class that calls it must be in
    ///     the Sequential collection.
    /// </remarks>
    public static int Run(out string output, out string error, params string[] args)
    {
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            var exitCode = Program.Main(args);
            output = outWriter.ToString();
            error = errWriter.ToString();
            return exitCode;
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }
}

/// <summary>
///     The files of a small package that the generate command can process: a <c>.nupkg</c> with a nuspec and an
///     assembly, a <c>project.assets.json</c> with a direct and a transitive dependency, and the local package
///     folder of both dependencies.
/// </summary>
/// <param name="Package">The path of the <c>.nupkg</c> file.</param>
/// <param name="Assets">The path of the <c>project.assets.json</c> file.</param>
/// <param name="PackagesFolder">The path of the package folder.</param>
internal sealed record GenerationFixture(string Package, string Assets, string PackagesFolder)
{
    /// <summary>
    ///     The package file name without its extension, which names the generated SBOM files.
    /// </summary>
    public const string BaseName = "Fixture.Lib.1.0.0";

    /// <summary>
    ///     The fixed time stamp that makes generated files reproducible.
    /// </summary>
    public const string Timestamp = "2026-01-01T00:00:00Z";

    /// <summary>
    ///     Gets the value of <c>--assets</c> that binds the assets file to <c>net10.0</c>.
    /// </summary>
    public string AssetsArgument => $"{Assets};tfm=net10.0";

    /// <summary>
    ///     Writes the fixture files into a folder.
    /// </summary>
    /// <param name="directory">The folder that receives the files.</param>
    /// <param name="declareLicense">Whether the package declares a license in its nuspec.</param>
    /// <param name="withSibling">
    ///     Whether the package depends on <c>Fixture.Sibling</c>, a project of the same build that the restore data lists as
    ///     a project reference (a package of the same release).
    /// </param>
    /// <returns>The fixture.</returns>
    public static GenerationFixture Create(string directory, bool declareLicense = true, bool withSibling = false)
    {
        // The package folders of the dependencies, as NuGet restores them
        var packages = System.IO.Path.Join(directory, "packages");
        WritePackageFolder(packages, "Fixture.Dep", "1.2.3", "MIT", "Fixture Dependency Author");
        WritePackageFolder(packages, "Fixture.Transitive", "0.5.0", "Apache-2.0", "Fixture Transitive Author");

        // Fixture.Dep is bundled: the package ships an assembly that is byte-identical to the one in its package folder
        byte[] bundled = [(byte)'M', (byte)'Z', .. "Fixture.Dep"u8.ToArray()];
        var bundledFolder = System.IO.Path.Join(packages, "fixture.dep", "1.2.3", "lib", "net10.0");
        Directory.CreateDirectory(bundledFolder);
        File.WriteAllBytes(System.IO.Path.Join(bundledFolder, "Fixture.Dep.dll"), bundled);

        // The package: a nuspec, an assembly (the MZ signature marks it as a binary) and a readme
        var package = System.IO.Path.Join(directory, BaseName + ".nupkg");
        var license = declareLicense ? "<license type=\"expression\">MIT</license>" : string.Empty;
        var siblingDependency = withSibling ? "<dependency id=\"Fixture.Sibling\" version=\"1.0.0\" />" : string.Empty;
        using (var archive = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            AddEntry(
                archive,
                "Fixture.Lib.nuspec",
                Encoding.UTF8.GetBytes(
                    $"""
                    <?xml version="1.0" encoding="utf-8"?>
                    <package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
                      <metadata>
                        <id>Fixture.Lib</id>
                        <version>1.0.0</version>
                        <authors>Fixture Author</authors>
                        <description>Fixture library</description>
                        {license}
                        <dependencies>
                          <group targetFramework="net10.0">
                            <dependency id="Fixture.Dep" version="1.2.3" />
                            {siblingDependency}
                          </group>
                        </dependencies>
                      </metadata>
                    </package>
                    """));
            AddEntry(archive, "lib/net10.0/Fixture.Lib.dll", [(byte)'M', (byte)'Z', .. new byte[62]]);
            AddEntry(archive, "lib/net10.0/Fixture.Dep.dll", bundled);
            AddEntry(archive, "README.md", "Fixture library"u8.ToArray());
        }

        // The restore result: Fixture.Dep is direct and needs Fixture.Transitive
        var assets = System.IO.Path.Join(directory, "project.assets.json");
        File.WriteAllText(
            assets,
            $$"""
            {
              "version": 3,
              "targets": {
                "net10.0": {
                  "Fixture.Dep/1.2.3": {
                    "type": "package",
                    "dependencies": { "Fixture.Transitive": "0.5.0" },
                    "compile": { "lib/net10.0/Fixture.Dep.dll": {} },
                    "runtime": { "lib/net10.0/Fixture.Dep.dll": {} }
                  },
                  "Fixture.Transitive/0.5.0": {
                    "type": "package",
                    "compile": { "lib/net10.0/Fixture.Transitive.dll": {} },
                    "runtime": { "lib/net10.0/Fixture.Transitive.dll": {} }
                  }
                }
              },
              "libraries": {
                "Fixture.Dep/1.2.3": {
                  "sha512": "AAAA",
                  "type": "package",
                  "path": "fixture.dep/1.2.3",
                  "files": [ "fixture.dep.nuspec", "lib/net10.0/Fixture.Dep.dll" ]
                },
                "Fixture.Transitive/0.5.0": {
                  "sha512": "BBBB",
                  "type": "package",
                  "path": "fixture.transitive/0.5.0",
                  "files": [ "fixture.transitive.nuspec", "lib/net10.0/Fixture.Transitive.dll" ]
                }
              },
              "projectFileDependencyGroups": { "net10.0": [ "Fixture.Dep >= 1.2.3" ] },
              "packageFolders": { {{JsonSerializer.Serialize(packages)}}: {} },
              "project": {
                "version": "1.0.0",
                "restore": { "projectName": "Fixture.Lib" },
                "frameworks": {
                  "net10.0": {
                    "targetAlias": "net10.0",
                    "dependencies": { "Fixture.Dep": { "target": "Package", "version": "[1.2.3, )" } }
                  }
                }
              }
            }
            """);

        if (withSibling)
        {
            var root = JsonNode.Parse(File.ReadAllText(assets))!;
            root["targets"]!["net10.0"]!["Fixture.Sibling/1.0.0"] = new JsonObject
            {
                ["type"] = "project",
                ["runtime"] = new JsonObject { ["bin/placeholder/Fixture.Sibling.dll"] = new JsonObject() },
            };
            root["libraries"]!["Fixture.Sibling/1.0.0"] = new JsonObject
            {
                ["type"] = "project",
                ["path"] = @"..\Fixture.Sibling\Fixture.Sibling.csproj",
            };
            File.WriteAllText(assets, root.ToJsonString(), new UTF8Encoding(false));
        }

        return new GenerationFixture(package, assets, packages);
    }

    /// <summary>
    ///     Adds a build-only analyzer package to the restore result: Fixture.Analyzer is a direct package reference that
    ///     the nuspec does not declare and that holds only an analyzer, so the SBOM records it as excluded.
    /// </summary>
    /// <returns>The fixture.</returns>
    public GenerationFixture WithBuildOnlyAnalyzer()
    {
        WritePackageFolder(PackagesFolder, "Fixture.Analyzer", "4.0.0", "MIT", "Fixture Analyzer Author");
        var root = JsonNode.Parse(File.ReadAllText(Assets))!;
        root["targets"]!["net10.0"]!["Fixture.Analyzer/4.0.0"] = new JsonObject { ["type"] = "package" };
        root["libraries"]!["Fixture.Analyzer/4.0.0"] = new JsonObject
        {
            ["sha512"] = "CCCC",
            ["type"] = "package",
            ["path"] = "fixture.analyzer/4.0.0",
            ["files"] = new JsonArray("fixture.analyzer.nuspec", "analyzers/dotnet/cs/Fixture.Analyzer.dll"),
        };
        root["projectFileDependencyGroups"]!["net10.0"]!.AsArray().Add("Fixture.Analyzer >= 4.0.0");
        root["project"]!["frameworks"]!["net10.0"]!["dependencies"]!["Fixture.Analyzer"] = new JsonObject
        {
            ["target"] = "Package",
            ["version"] = "[4.0.0, )",
        };
        File.WriteAllText(Assets, root.ToJsonString(), new UTF8Encoding(false));
        return this;
    }

    /// <summary>
    ///     Puts an SBOM into the package folder of <c>Fixture.Dep</c>, as its vendor would embed it: a flat CycloneDX document
    ///     whose root lists <c>upstream-js</c>, an npm package that has no authors and no supplier and that the nuspec
    ///     of <c>Fixture.Dep</c> cannot declare, so that only the upstream SBOM describes it (decision D69).
    /// </summary>
    /// <returns>The fixture.</returns>
    public GenerationFixture WithUpstreamSbom()
    {
        var folder = System.IO.Path.Join(PackagesFolder, "fixture.dep", "1.2.3", "_manifest", "cyclonedx");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            System.IO.Path.Join(folder, "bom.cdx.json"),
            """
            {
              "bomFormat": "CycloneDX",
              "specVersion": "1.6",
              "serialNumber": "urn:uuid:7c1c2d4e-5a6b-47c8-9d0e-1f2a3b4c5d6e",
              "version": 1,
              "metadata": {
                "timestamp": "2026-01-01T00:00:00Z",
                "component": {
                  "type": "library", "bom-ref": "root", "name": "Fixture.Dep", "version": "1.2.3",
                  "purl": "pkg:nuget/Fixture.Dep@1.2.3"
                }
              },
              "components": [
                { "type": "library", "bom-ref": "pkg:npm/upstream-js@1.0.0", "name": "upstream-js", "version": "1.0.0", "purl": "pkg:npm/upstream-js@1.0.0" }
              ],
              "dependencies": [ { "ref": "root", "dependsOn": [ "pkg:npm/upstream-js@1.0.0" ] } ]
            }
            """,
            new UTF8Encoding(false));
        return this;
    }

    /// <summary>
    ///     Builds the arguments of the generate command for the fixture.
    /// </summary>
    /// <param name="outputFolder">The value of <c>--output</c>.</param>
    /// <param name="extra">More arguments to append.</param>
    /// <returns>The arguments, starting with the command.</returns>
    public string[] GenerateArguments(string outputFolder, params string[] extra) =>
    [
        "generate",
        "--nupkg", Package,
        "--assets", AssetsArgument,
        "--package-folder", PackagesFolder,
        "--output", outputFolder,
        "--timestamp", Timestamp,
        .. extra
    ];

    /// <summary>
    ///     Writes a package into a zip archive entry.
    /// </summary>
    /// <param name="archive">The archive.</param>
    /// <param name="name">The path of the entry.</param>
    /// <param name="content">The content of the entry.</param>
    internal static void AddEntry(ZipArchive archive, string name, byte[] content)
    {
        using var stream = archive.CreateEntry(name).Open();
        stream.Write(content, 0, content.Length);
    }

    /// <summary>
    ///     Writes the folder of one restored package.
    /// </summary>
    /// <param name="packages">The package folder.</param>
    /// <param name="id">The package id.</param>
    /// <param name="version">The package version.</param>
    /// <param name="license">The license expression.</param>
    /// <param name="authors">The authors.</param>
    private static void WritePackageFolder(string packages, string id, string version, string license, string authors)
    {
        var folder = System.IO.Path.Join(packages, id.ToLowerInvariant(), version);
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            System.IO.Path.Join(folder, id.ToLowerInvariant() + ".nuspec"),
            $"""
            <?xml version="1.0" encoding="utf-8"?>
            <package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
              <metadata>
                <id>{id}</id>
                <version>{version}</version>
                <authors>{authors}</authors>
                <description>{id} description</description>
                <license type="expression">{license}</license>
              </metadata>
            </package>
            """,
            new UTF8Encoding(false));
        File.WriteAllText(
            System.IO.Path.Join(folder, ".nupkg.metadata"),
            """{"version":2,"contentHash":"AAAA","source":"https://api.nuget.org/v3/index.json"}""");
    }
}
