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
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     A throwaway file-system fixture for generation tests: a package folder cache, a produced <c>.nupkg</c> and a
///     <c>project.assets.json</c>, all written to a temporary folder that is deleted on disposal.
/// </summary>
/// <remarks>
///     Nothing here needs the network or a restore: the fixture reproduces what generation reads, so each test states
///     exactly the packages, files and graph that it needs.
/// </remarks>
internal sealed class PackageFixture : IDisposable
{
    /// <summary>
    ///     The nuget.org source recorded in <c>.nupkg.metadata</c>.
    /// </summary>
    public const string NuGetOrg = "https://api.nuget.org/v3/index.json";

    /// <summary>
    ///     Initializes a new instance of the <see cref="PackageFixture"/> class with an empty temporary folder.
    /// </summary>
    public PackageFixture()
    {
        Root = Path.Join(Path.GetTempPath(), "sbommark-" + Guid.NewGuid().ToString("N"));
        Packages = Path.Join(Root, "packages");
        Directory.CreateDirectory(Packages);
    }

    /// <summary>
    ///     Gets the temporary root folder.
    /// </summary>
    public string Root { get; }

    /// <summary>
    ///     Gets the package folder (the NuGet cache) of the fixture.
    /// </summary>
    public string Packages { get; }

    /// <summary>
    ///     Gets the bytes of a fake managed or native binary: a PE header followed by the name, so that two files
    ///     with the same name have the same bytes and two with different names do not.
    /// </summary>
    /// <param name="name">The name that makes the content unique.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Binary(string name) => [0x4D, 0x5A, 0x90, 0x00, .. Encoding.UTF8.GetBytes(name)];

    /// <summary>
    ///     Gets the bytes of a fake ELF shared library.
    /// </summary>
    /// <param name="name">The name that makes the content unique.</param>
    /// <returns>The bytes.</returns>
    public static byte[] ElfBinary(string name) => [0x7F, 0x45, 0x4C, 0x46, .. Encoding.UTF8.GetBytes(name)];

    /// <summary>
    ///     Gets the bytes of a text file.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The UTF-8 bytes.</returns>
    public static byte[] Text(string text) => Encoding.UTF8.GetBytes(text);

    /// <summary>
    ///     Builds nuspec XML.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version.</param>
    /// <param name="metadata">More metadata elements, as XML text.</param>
    /// <param name="dependencies">The dependencies as id to version range.</param>
    /// <returns>The nuspec XML.</returns>
    public static string Nuspec(string id, string version, string metadata = "", IDictionary<string, string>? dependencies = null)
    {
        var groups = dependencies == null || dependencies.Count == 0
            ? string.Empty
            : "<dependencies><group targetFramework=\"net10.0\">" +
              string.Concat(dependencies.Select(d => $"<dependency id=\"{d.Key}\" version=\"{d.Value}\" />")) +
              "</group></dependencies>";
        return "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
               "<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\"><metadata>" +
               $"<id>{id}</id><version>{version}</version>{metadata}{groups}</metadata></package>";
    }

    /// <summary>
    ///     Adds a restored package to the package folder.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version.</param>
    /// <param name="metadata">More nuspec metadata elements, as XML text.</param>
    /// <param name="files">The package files by package-relative path.</param>
    /// <param name="source">The feed in <c>.nupkg.metadata</c>.</param>
    public void AddCachedPackage(
        string id,
        string version,
        string metadata,
        IDictionary<string, byte[]>? files = null,
        string source = NuGetOrg)
    {
        var directory = Path.Join(Packages, id.ToLowerInvariant(), version.ToLowerInvariant());
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Join(directory, id.ToLowerInvariant() + ".nuspec"), Nuspec(id, version, metadata));
        File.WriteAllText(
            Path.Join(directory, ".nupkg.metadata"),
            JsonSerializer.Serialize(new Dictionary<string, object> { ["version"] = 2, ["contentHash"] = "x", ["source"] = source }));
        foreach (var pair in files ?? new Dictionary<string, byte[]>())
        {
            var path = Path.Join(directory, pair.Key.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, pair.Value);
        }
    }

    /// <summary>
    ///     Writes a <c>.nupkg</c> with its nuspec, the OPC parts and the given payload entries.
    /// </summary>
    /// <param name="fileName">The file name inside the fixture folder.</param>
    /// <param name="nuspec">The nuspec XML.</param>
    /// <param name="payload">The payload by entry name.</param>
    /// <param name="nuspecName">The nuspec entry name.</param>
    /// <returns>The path of the package.</returns>
    public string WriteNupkg(string fileName, string nuspec, IDictionary<string, byte[]> payload, string nuspecName)
    {
        var path = Path.Join(Root, fileName);
        using (var file = File.Create(path))
        using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
        {
            AddEntry(archive, "[Content_Types].xml", Text("<Types />"));
            AddEntry(archive, "_rels/.rels", Text("<Relationships />"));
            AddEntry(archive, "package/services/metadata/core-properties/x.psmdcp", Text("<coreProperties />"));
            AddEntry(archive, nuspecName, Text(nuspec));
            foreach (var pair in payload)
            {
                AddEntry(archive, pair.Key, pair.Value);
            }
        }

        return path;
    }

    /// <summary>
    ///     Writes a <c>.nupkg</c> from raw entries only (no automatic nuspec or OPC parts), for path safety tests.
    /// </summary>
    /// <param name="fileName">The file name inside the fixture folder.</param>
    /// <param name="entries">The entries by name.</param>
    /// <returns>The path of the package.</returns>
    public string WriteRawZip(string fileName, IDictionary<string, byte[]> entries)
    {
        var path = Path.Join(Root, fileName);
        using var file = File.Create(path);
        using var archive = new ZipArchive(file, ZipArchiveMode.Create);
        foreach (var pair in entries)
        {
            AddEntry(archive, pair.Key, pair.Value);
        }

        return path;
    }

    /// <summary>
    ///     Starts a <c>project.assets.json</c> for the given target frameworks.
    /// </summary>
    /// <param name="projectName">The project name.</param>
    /// <param name="frameworks">The target frameworks (alias form).</param>
    /// <returns>The builder.</returns>
    public AssetsBuilder Assets(string projectName, params string[] frameworks) =>
        new(this, projectName, frameworks.Length == 0 ? ["net10.0"] : frameworks);

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, true);
        }
        catch (IOException)
        {
            // A temporary folder that cannot be deleted is left for the operating system to clean up
        }
        catch (UnauthorizedAccessException)
        {
            // See above
        }
    }

    /// <summary>
    ///     Adds an entry to an archive.
    /// </summary>
    /// <param name="archive">The archive.</param>
    /// <param name="name">The entry name.</param>
    /// <param name="content">The content.</param>
    private static void AddEntry(ZipArchive archive, string name, byte[] content)
    {
        var entry = archive.CreateEntry(name);
        using var stream = entry.Open();
        stream.Write(content, 0, content.Length);
    }

    /// <summary>
    ///     Builds a <c>project.assets.json</c> from the libraries and targets that a test declares.
    /// </summary>
    internal sealed class AssetsBuilder
    {
        /// <summary>
        ///     The fixture that owns the package folder.
        /// </summary>
        private readonly PackageFixture _fixture;

        /// <summary>
        ///     The project name.
        /// </summary>
        private readonly string _projectName;

        /// <summary>
        ///     The target frameworks.
        /// </summary>
        private readonly string[] _frameworks;

        /// <summary>
        ///     The entries to write.
        /// </summary>
        private readonly List<Entry> _entries = [];

        /// <summary>
        ///     The version of the project that the file belongs to.
        /// </summary>
        private string _projectVersion = "1.0.0";

        /// <summary>
        ///     The path of the project file that the restore recorded, or null for none.
        /// </summary>
        private string? _projectPath;

        /// <summary>
        ///     Initializes a new instance of the <see cref="AssetsBuilder"/> class.
        /// </summary>
        /// <param name="fixture">The fixture.</param>
        /// <param name="projectName">The project name.</param>
        /// <param name="frameworks">The target frameworks.</param>
        public AssetsBuilder(PackageFixture fixture, string projectName, string[] frameworks)
        {
            _fixture = fixture;
            _projectName = projectName;
            _frameworks = frameworks;
        }

        /// <summary>
        ///     Adds a package.
        /// </summary>
        /// <param name="id">The package id.</param>
        /// <param name="version">The version.</param>
        /// <param name="files">The package files, as in <c>libraries[].files</c>.</param>
        /// <param name="dependencies">The dependencies as id to range.</param>
        /// <param name="direct">True when the project references the package directly.</param>
        /// <param name="suppress">True for <c>PrivateAssets=all</c> (<c>suppressParent</c>).</param>
        /// <param name="compiles">True when the package has content files that are compiled in.</param>
        /// <param name="frameworks">The target frameworks that list the package; all by default.</param>
        /// <param name="autoReferenced">True when the SDK adds the package (<c>autoReferenced</c> of the direct dependency).</param>
        /// <returns>This builder.</returns>
        public AssetsBuilder Package(
            string id,
            string version,
            string[]? files = null,
            IDictionary<string, string>? dependencies = null,
            bool direct = false,
            bool suppress = false,
            bool compiles = false,
            string[]? frameworks = null,
            bool autoReferenced = false)
        {
            _entries.Add(new Entry(id, version, false, files ?? [], dependencies ?? new Dictionary<string, string>(), direct, suppress, compiles, frameworks ?? _frameworks)
            {
                AutoReferenced = autoReferenced,
            });
            return this;
        }

        /// <summary>
        ///     Adds a project reference.
        /// </summary>
        /// <param name="name">The project (package) name.</param>
        /// <param name="version">The project version.</param>
        /// <param name="assemblies">The assembly file names of the project.</param>
        /// <param name="dependencies">The dependencies as id to range.</param>
        /// <param name="direct">True when the packaged project references the project directly.</param>
        /// <returns>This builder.</returns>
        public AssetsBuilder Project(
            string name,
            string version,
            string[] assemblies,
            IDictionary<string, string>? dependencies = null,
            bool direct = true)
        {
            _entries.Add(new Entry(name, version, true, assemblies, dependencies ?? new Dictionary<string, string>(), direct, false, false, _frameworks));
            return this;
        }

        /// <summary>
        ///     Sets the version that the restore recorded for the project of the file (<c>1.0.0</c> by default).
        /// </summary>
        /// <param name="version">The version.</param>
        /// <returns>This builder.</returns>
        public AssetsBuilder ProjectVersion(string version)
        {
            _projectVersion = version;
            return this;
        }

        /// <summary>
        ///     Sets the project file that the restore recorded (<c>project.restore.projectPath</c>), whose name differs from
        ///     the project name when the project is named by its package id.
        /// </summary>
        /// <param name="path">The path of the project file.</param>
        /// <returns>This builder.</returns>
        public AssetsBuilder ProjectFile(string path)
        {
            _projectPath = path;
            return this;
        }

        /// <summary>
        ///     Writes the assets file.
        /// </summary>
        /// <param name="fileName">The file name inside the fixture folder.</param>
        /// <returns>The path of the file.</returns>
        public string Write(string fileName = "project.assets.json")
        {
            var targets = new Dictionary<string, object>();
            var projectFrameworks = new Dictionary<string, object>();
            var restoreFrameworks = new Dictionary<string, object>();
            foreach (var framework in _frameworks)
            {
                var target = new Dictionary<string, object>();
                var dependencies = new Dictionary<string, object>();
                var projects = new Dictionary<string, object>();
                foreach (var entry in _entries.Where(e => e.Frameworks.Contains(framework)))
                {
                    target[entry.Id + "/" + entry.Version] = entry.ToTarget();
                    if (entry.Direct && !entry.IsProject)
                    {
                        var dependency = new Dictionary<string, object> { ["target"] = "Package", ["version"] = "[" + entry.Version + ", )" };
                        if (entry.Suppress)
                        {
                            dependency["suppressParent"] = "All";
                        }

                        if (entry.AutoReferenced)
                        {
                            dependency["autoReferenced"] = true;
                        }

                        dependencies[entry.Id] = dependency;
                    }
                    else if (entry.Direct)
                    {
                        projects[@"..\" + entry.Id + @"\" + entry.Id + ".csproj"] = new Dictionary<string, object>();
                    }
                }

                targets[framework] = target;
                projectFrameworks[framework] = new Dictionary<string, object> { ["dependencies"] = dependencies };
                restoreFrameworks[framework] = new Dictionary<string, object> { ["projectReferences"] = projects };
            }

            var libraries = new Dictionary<string, object>();
            foreach (var entry in _entries)
            {
                libraries[entry.Id + "/" + entry.Version] = entry.ToLibrary();
            }

            var root = new Dictionary<string, object>
            {
                ["version"] = 3,
                ["targets"] = targets,
                ["libraries"] = libraries,
                ["packageFolders"] = new Dictionary<string, object> { [_fixture.Packages + Path.DirectorySeparatorChar] = new Dictionary<string, object>() },
                ["project"] = new Dictionary<string, object>
                {
                    ["version"] = _projectVersion,
                    ["restore"] = RestoreSection(restoreFrameworks),
                    ["frameworks"] = projectFrameworks,
                },
            };
            var path = Path.Join(_fixture.Root, fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(root));
            return path;
        }

        /// <summary>
        ///     Creates the <c>project.restore</c> section.
        /// </summary>
        /// <param name="restoreFrameworks">The restore frameworks.</param>
        /// <returns>The section.</returns>
        private Dictionary<string, object> RestoreSection(Dictionary<string, object> restoreFrameworks)
        {
            var section = new Dictionary<string, object> { ["projectName"] = _projectName, ["frameworks"] = restoreFrameworks };
            if (_projectPath != null)
            {
                section["projectPath"] = _projectPath;
            }

            return section;
        }

        /// <summary>
        ///     One package or project of the assets file.
        /// </summary>
        private sealed class Entry
        {
            /// <summary>
            ///     Initializes a new instance of the <see cref="Entry"/> class.
            /// </summary>
            /// <param name="id">The id or name.</param>
            /// <param name="version">The version.</param>
            /// <param name="isProject">True for a project reference.</param>
            /// <param name="files">The package files, or the assembly names of a project.</param>
            /// <param name="dependencies">The dependencies.</param>
            /// <param name="direct">True when referenced directly.</param>
            /// <param name="suppress">True for private assets.</param>
            /// <param name="compiles">True for compiled-in content files.</param>
            /// <param name="frameworks">The target frameworks that list the entry.</param>
            public Entry(
                string id,
                string version,
                bool isProject,
                string[] files,
                IDictionary<string, string> dependencies,
                bool direct,
                bool suppress,
                bool compiles,
                string[] frameworks)
            {
                Id = id;
                Version = version;
                IsProject = isProject;
                Files = files;
                Dependencies = dependencies;
                Direct = direct;
                Suppress = suppress;
                Compiles = compiles;
                Frameworks = frameworks;
            }

            /// <summary>Gets the id or name.</summary>
            public string Id { get; }

            /// <summary>Gets the version.</summary>
            public string Version { get; }

            /// <summary>Gets whether the entry is a project reference.</summary>
            public bool IsProject { get; }

            /// <summary>Gets the package files, or the assembly names of a project.</summary>
            public string[] Files { get; }

            /// <summary>Gets the dependencies.</summary>
            public IDictionary<string, string> Dependencies { get; }

            /// <summary>Gets whether the project references the entry directly.</summary>
            public bool Direct { get; }

            /// <summary>Gets whether the entry has private assets.</summary>
            public bool Suppress { get; }

            /// <summary>Gets whether the entry has compiled-in content files.</summary>
            public bool Compiles { get; }

            /// <summary>Gets the target frameworks that list the entry.</summary>
            public string[] Frameworks { get; }

            /// <summary>Gets whether the SDK adds the entry (<c>autoReferenced</c>).</summary>
            public bool AutoReferenced { get; init; }

            /// <summary>
            ///     Creates the target entry.
            /// </summary>
            /// <returns>The JSON object.</returns>
            public Dictionary<string, object> ToTarget()
            {
                var value = new Dictionary<string, object> { ["type"] = IsProject ? "project" : "package" };
                if (Dependencies.Count > 0)
                {
                    value["dependencies"] = Dependencies.ToDictionary(d => d.Key, d => (object)d.Value);
                }

                var assemblies = IsProject
                    ? Files.ToDictionary(f => "bin/placeholder/" + f, _ => (object)new Dictionary<string, object>())
                    : Files.Where(f => f.StartsWith("lib/", StringComparison.Ordinal))
                        .ToDictionary(f => f, _ => (object)new Dictionary<string, object>());
                if (assemblies.Count > 0)
                {
                    value["runtime"] = assemblies;
                }

                if (Compiles)
                {
                    value["contentFiles"] = new Dictionary<string, object>
                    {
                        ["contentFiles/cs/any/Poly.cs"] = new Dictionary<string, object> { ["buildAction"] = "Compile" },
                    };
                }

                return value;
            }

            /// <summary>
            ///     Creates the library entry.
            /// </summary>
            /// <returns>The JSON object.</returns>
            public Dictionary<string, object> ToLibrary()
            {
                if (IsProject)
                {
                    return new Dictionary<string, object> { ["type"] = "project", ["path"] = @"..\" + Id + @"\" + Id + ".csproj" };
                }

                var hash = Convert.ToBase64String(CryptographicOperations.HashData(HashAlgorithmName.SHA512, Encoding.UTF8.GetBytes(Id + Version)));
                return new Dictionary<string, object>
                {
                    ["sha512"] = hash,
                    ["type"] = "package",
                    ["path"] = Id.ToLowerInvariant() + "/" + Version.ToLowerInvariant(),
                    ["files"] = Files,
                };
            }
        }
    }
}
