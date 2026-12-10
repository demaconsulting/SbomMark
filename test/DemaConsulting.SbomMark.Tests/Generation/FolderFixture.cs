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

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     A throwaway publish folder of a small application, shaped like the output of <c>dotnet publish</c>: the
///     assemblies of the application, of a project reference and of two packages, a native library of a runtime-specific
///     asset, a file that nothing claims, and the <c>*.deps.json</c> file that describes them.
/// </summary>
internal sealed class FolderFixture : IDisposable
{
    /// <summary>
    ///     The fixed timestamp of the fixture.
    /// </summary>
    public const string Timestamp = GenerationScenarios.Timestamp;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FolderFixture"/> class and writes the folder.
    /// </summary>
    public FolderFixture()
    {
        Root = Path.Combine(Path.GetTempPath(), "sbommark-folder-" + Guid.NewGuid().ToString("N"));
        Folder = Path.Combine(Root, "publish");
        Directory.CreateDirectory(Folder);
        WriteFile("MyApp.dll", PackageFixture.Binary("app"));
        WriteFile("Lib.Core.dll", PackageFixture.Binary("lib-core"));
        WriteFile("Newtonsoft.Json.dll", PackageFixture.Binary("json"));
        WriteFile("runtimes/win/native/native.dll", PackageFixture.Binary("native"));
        WriteFile("de/Newtonsoft.Json.resources.dll", PackageFixture.Binary("json-de"));
        WriteFile("MyApp.runtimeconfig.json", PackageFixture.Text("{}"));
        WriteFile("readme.txt", PackageFixture.Text("hello"));
        WriteFile("MyApp.deps.json", PackageFixture.Text(DepsJson));
    }

    /// <summary>
    ///     Gets the SHA-512 of the package that the deps file records for Newtonsoft.Json, as lowercase hexadecimal text.
    /// </summary>
    public static string JsonPackageSha512 => string.Concat(Enumerable.Repeat("07", 64));

    /// <summary>
    ///     Gets the SHA-512 of the package that the deps file records for Native.Pkg, as lowercase hexadecimal text.
    /// </summary>
    public static string NativePackageSha512 => string.Concat(Enumerable.Repeat("11", 64));

    /// <summary>
    ///     Gets the root of the fixture, which holds the folder.
    /// </summary>
    public string Root { get; }

    /// <summary>
    ///     Gets the folder that is described.
    /// </summary>
    public string Folder { get; }

    /// <summary>
    ///     Gets the <c>*.deps.json</c> text of the application.
    /// </summary>
    public static string DepsJson => """
        {
          // a comment, which the runtime tolerates
          "runtimeTarget": { "name": ".NETCoreApp,Version=v10.0", "signature": "" },
          "compilationOptions": {},
          "targets": {
            ".NETCoreApp,Version=v10.0": {
              "MyApp/1.2.3": {
                "dependencies": { "Newtonsoft.Json": "13.0.3", "Lib.Core": "1.2.3", },
                "runtime": { "MyApp.dll": {} }
              },
              "Lib.Core/1.2.3": {
                "dependencies": { "Native.Pkg": "2.0.0" },
                "runtime": { "Lib.Core.dll": {} }
              },
              "Native.Pkg/2.0.0": {
                "runtimeTargets": {
                  "runtimes/win/native/native.dll": { "rid": "win", "assetType": "native" }
                }
              },
              "Newtonsoft.Json/13.0.3": {
                "runtime": { "lib/net6.0/Newtonsoft.Json.dll": { "assemblyVersion": "13.0.0.0" } },
                "resources": { "lib/net6.0/de/Newtonsoft.Json.resources.dll": { "locale": "de" } }
              },
              "Microsoft.NETCore.App.Ref/10.0.0": {}
            }
          },
          "libraries": {
            "MyApp/1.2.3": { "type": "project", "serviceable": false, "sha512": "" },
            "Lib.Core/1.2.3": { "type": "project", "serviceable": false, "sha512": "" },
            "Native.Pkg/2.0.0": { "type": "package", "serviceable": true, "sha512": "sha512-__NATIVE__", "path": "native.pkg/2.0.0" },
            "Newtonsoft.Json/13.0.3": { "type": "package", "serviceable": true, "sha512": "sha512-__JSON__", "path": "newtonsoft.json/13.0.3" },
            "Microsoft.NETCore.App.Ref/10.0.0": { "type": "reference", "serviceable": false, "sha512": "" }
          }
        }
        """
            .Replace("__NATIVE__", Convert.ToBase64String(Enumerable.Repeat((byte)0x11, 64).ToArray()))
            .Replace("__JSON__", Convert.ToBase64String(Enumerable.Repeat((byte)0x07, 64).ToArray()));

    /// <summary>
    ///     Writes a file into the folder, creating its subfolders.
    /// </summary>
    /// <param name="relative">The path relative to the folder, with <c>/</c> separators.</param>
    /// <param name="content">The content.</param>
    public void WriteFile(string relative, byte[] content)
    {
        var path = Path.Combine(Folder, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    /// <summary>
    ///     Creates the options of a generation run for the folder, with the fixed timestamp.
    /// </summary>
    /// <param name="evidence">What the folder stands for when it is the payload of an installer.</param>
    /// <returns>The options.</returns>
    public SbomGenerationOptions Options(SbomInstallerEvidence evidence = SbomInstallerEvidence.None) =>
        new()
        {
            PayloadDirectory = Folder,
            SubjectName = "MyApp",
            SubjectVersion = "1.2.3",
            Supplier = "Fixture Corp",
            Timestamp = Timestamp,
            InstallerEvidence = evidence,
        };

    /// <summary>
    ///     Deletes the fixture.
    /// </summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, true);
        }
        catch (IOException)
        {
            // A temporary folder that cannot be deleted is left for the operating system
        }
    }
}
