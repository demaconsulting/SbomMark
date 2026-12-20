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

using DemaConsulting.SbomMark.Generation;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of <see cref="DepsFile"/> against deps files in a temporary folder.
/// </summary>
public class DepsFileTests
{
    /// <summary>
    ///     Proves that the libraries of the runtime target are read with their dependencies and the folder-relative
    ///     paths of the files that they contribute.
    /// </summary>
    [Fact]
    public void DepsFile_Read_PublishedApp_ReadsLibrariesDependenciesAndFiles()
    {
        // Arrange
        using var fixture = new FolderFixture();

        // Act
        var deps = DepsFile.Read(Path.Join(fixture.Folder, "MyApp.deps.json"));

        // Assert: comments and trailing commas are tolerated, and the application name comes from the file name
        Assert.NotNull(deps);
        Assert.Equal("MyApp", deps.ApplicationName);
        Assert.Equal(["Lib.Core", "MyApp"], deps.ProjectNames.OrderBy(n => n, StringComparer.Ordinal));
        var app = deps.Entries.Single(e => e.Library.Name == "MyApp");
        Assert.Equal(["Newtonsoft.Json", "Lib.Core"], app.Dependencies);

        // Assert: assets land in the root, resources in their locale folder, runtime assets at their own path
        var json = deps.Entries.Single(e => e.Library.Name == "Newtonsoft.Json");
        Assert.Equal(["Newtonsoft.Json.dll", "de/Newtonsoft.Json.resources.dll"], json.Files);
        Assert.Equal(FolderFixture.JsonPackageSha512, json.Library.Sha512);
        Assert.Equal("13.0.3", json.Library.Version);
        Assert.Equal(["runtimes/win/native/native.dll"], deps.Entries.Single(e => e.Library.Name == "Native.Pkg").Files);
        Assert.Equal("reference", deps.Entries.Single(e => e.Library.Name == "Microsoft.NETCore.App.Ref").Library.Type);
    }

    /// <summary>
    ///     Proves that without a <c>runtimeTarget</c> the last target is used, which is the runtime-specific one.
    /// </summary>
    [Fact]
    public void DepsFile_Read_NoRuntimeTarget_UsesLastTarget()
    {
        using var fixture = new FolderFixture();
        var path = Path.Join(fixture.Folder, "Other.deps.json");
        File.WriteAllText(
            path,
            """
            {
              "targets": {
                ".NETCoreApp,Version=v10.0": { "A/1.0.0": {} },
                ".NETCoreApp,Version=v10.0/win-x64": { "B/2.0.0": { "runtime": { "lib/net10.0/B.dll": {} } } }
              },
              "libraries": { "A/1.0.0": { "type": "package" }, "B/2.0.0": { "type": "runtimepack", "sha512": "not a hash" } }
            }
            """);

        var deps = DepsFile.Read(path);

        var entry = Assert.Single(deps!.Entries);
        Assert.Equal("B", entry.Library.Name);
        Assert.Equal("runtimepack", entry.Library.Type);
        Assert.Null(entry.Library.Sha512);
        Assert.Equal(["B.dll"], entry.Files);
    }

    /// <summary>
    ///     Proves that a file that is not JSON, not an object or without targets does not throw.
    /// </summary>
    [Fact]
    public void DepsFile_Read_Malformed_ReturnsNullOrEmpty()
    {
        using var fixture = new FolderFixture();
        var text = Path.Join(fixture.Folder, "text.deps.json");
        var array = Path.Join(fixture.Folder, "array.deps.json");
        var empty = Path.Join(fixture.Folder, "empty.deps.json");
        File.WriteAllText(text, "this is not json");
        File.WriteAllText(array, "[1, 2]");
        File.WriteAllText(empty, "{}");

        Assert.Null(DepsFile.Read(text));
        Assert.Null(DepsFile.Read(array));
        Assert.Null(DepsFile.Read(Path.Join(fixture.Folder, "missing.deps.json")));
        Assert.Empty(DepsFile.Read(empty)!.Entries);
    }

    /// <summary>
    ///     Proves that a dependency manifest with a library key without a name is not readable, since such an entry
    ///     cannot identify a library; a key without a version is still read.
    /// </summary>
    [Fact]
    public void DepsFile_Read_LibraryKeyWithoutName_ReturnsNull()
    {
        // Arrange
        using var fixture = new FolderFixture();
        var nameless = Path.Join(fixture.Folder, "Nameless.deps.json");
        File.WriteAllText(nameless, """{"targets":{"t":{"/1.0.0":{"runtime":{"x.dll":{}}}}},"libraries":{"/1.0.0":{"type":"package"}}}""");
        var versionless = Path.Join(fixture.Folder, "Versionless.deps.json");
        File.WriteAllText(versionless, """{"targets":{"t":{"Lib":{"runtime":{"x.dll":{}}}}},"libraries":{"Lib":{"type":"package"}}}""");

        // Act
        var namelessDeps = DepsFile.Read(nameless);
        var versionlessDeps = DepsFile.Read(versionless);

        // Assert
        Assert.Null(namelessDeps);
        var entry = Assert.Single(versionlessDeps!.Entries);
        Assert.Equal("Lib", entry.Library.Name);
        Assert.Equal(string.Empty, entry.Library.Version);
    }
}
