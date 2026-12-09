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


using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Corpus;

/// <summary>
///     Builds the internal models of the test corpus.
/// </summary>
/// <remarks>
///     PR 3 has no public generation, so the generated documents of the corpus are built here as internal models.
///     Each builder returns a new model, so tests share no state. The models cover the mapping rows of the Formats
///     design: BSI attributes, nested files with three hashes, a bundled component, the three dependency scopes,
///     known-empty and unknown completeness, license references with text, compound expressions, non-ASCII text and
///     a dependency cycle.
/// </remarks>
internal static class CorpusModels
{
    /// <summary>
    ///     The fixed timestamp of every corpus model.
    /// </summary>
    public static readonly DateTimeOffset Timestamp = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     Gets the names of the corpus cases with their builders.
    /// </summary>
    public static IReadOnlyList<(string Name, Func<SbomModel> Build)> Cases { get; } =
    [
        ("minimal", () => Minimal("1.0.0")),
        ("full-package", FullPackage),
        ("every-drop", EveryDropKind),
        ("cycle", Cycle),
    ];

    /// <summary>
    ///     Builds the smallest generated model: a package subject with its creator and tool.
    /// </summary>
    /// <param name="version">The subject version.</param>
    /// <returns>The model.</returns>
    public static SbomModel Minimal(string version)
    {
        var model = NewGenerated("Demo.Minimal", version);
        var subject = model.Subject!;
        subject.DependencyCompleteness = Completeness.Complete;
        subject.ContentCompleteness = Completeness.Complete;
        return model;
    }

    /// <summary>
    ///     Builds a full, BSI-attributed package model.
    /// </summary>
    /// <returns>The model.</returns>
    public static SbomModel FullPackage()
    {
        var model = NewGenerated("DemaConsulting.Sample", "1.2.3");
        var subject = model.Subject!;
        subject.Description = "A sample library with a non-ASCII description: Zürich, Ærø, 東京.";
        subject.Copyright = "Copyright DEMA Consulting";
        subject.Homepage = "https://github.com/demaconsulting/Sample";
        subject.SourceRepository = "https://github.com/demaconsulting/Sample.git";
        subject.FileName = "demaconsulting.sample.1.2.3.nupkg";
        subject.Classification.Executable = false;
        subject.Classification.Archive = true;
        subject.Classification.Structured = true;
        subject.Manufacturer = new Party { Name = "DEMA Consulting", Url = "https://www.demaconsulting.com" };
        subject.DeclaredLicense = LicenseValue.Parse("MIT");
        subject.ConcludedLicense = LicenseValue.Parse("MIT");
        subject.ConcludedProvenance = LicenseProvenance.FirstParty;
        subject.DependencyCompleteness = Completeness.Complete;
        subject.ContentCompleteness = Completeness.Complete;

        // Three payload files of the subject, with three hashes each
        AddFile(model, subject.Key, "lib/netstandard2.0/DemaConsulting.Sample.dll", "dll-ns20", FileKind.Binary, true);
        AddFile(model, subject.Key, "lib/net10.0/DemaConsulting.Sample.dll", "dll-net10", FileKind.Binary, true);
        AddFile(model, subject.Key, "README.md", "readme", FileKind.Text, false);

        // A runtime dependency with an inferred supplier, a distribution and a compound declared license
        var yaml = AddPackage(model, "YamlDotNet", "16.3.0", "YamlDotNet Contributors");
        yaml.Supplier!.Source = ValueSource.Inferred;
        yaml.DeclaredLicense = LicenseValue.Parse("MIT OR Apache-2.0");
        yaml.Distribution = new DistributionRef
        {
            Url = "https://api.nuget.org/v3-flatcontainer/yamldotnet/16.3.0/yamldotnet.16.3.0.nupkg",
        };
        yaml.Distribution.Hashes.Add(HashAlgorithmId.Sha512, Digest("yamldotnet-nupkg", 64));
        yaml.Hashes.Add(HashAlgorithmId.Sha512, Digest("yamldotnet-nupkg", 64));
        yaml.FileName = "yamldotnet.16.3.0.nupkg";
        yaml.DependencyCompleteness = Completeness.Complete;
        Depend(model, subject.Key, yaml.Key, DependencyScope.Runtime);

        // A development dependency and a build dependency
        var test = AddPackage(model, "xunit.v3", "4.0.3", "xUnit Contributors");
        test.DeclaredLicense = LicenseValue.Parse("Apache-2.0");
        Depend(model, subject.Key, test.Key, DependencyScope.Development);
        var build = AddPackage(model, "Microsoft.SourceLink.GitHub", "10.0.403", "Microsoft");
        build.DeclaredLicense = LicenseValue.Parse("MIT");
        build.DependencyCompleteness = Completeness.Complete;
        Depend(model, subject.Key, build.Key, DependencyScope.Build);

        // A bundled component with its own file and dependency, and a license reference with its text
        var bundled = AddPackage(model, "Bundled.Tool", "2.0.0", "Zürich Tools GmbH");
        bundled.Kind = ComponentKind.Application;
        bundled.DeclaredLicense = LicenseValue.Parse("LicenseRef-Bundled-Tool");
        bundled.ContentCompleteness = Completeness.Complete;
        bundled.DependencyCompleteness = Completeness.Incomplete;
        model.ExtractedLicenses["LicenseRef-Bundled-Tool"] = new ExtractedLicense
        {
            Id = "LicenseRef-Bundled-Tool",
            Name = "Bundled Tool License",
            Text = "Permission is granted to redistribute Bundled.Tool unchanged.",
        };
        model.Relationships.Add(new Relationship(subject.Key, RelationshipKind.Contains, null, bundled.Key));
        AddFile(model, bundled.Key, "tools/bundled/bundled-tool.exe", "bundled-exe", FileKind.Application, true);
        Depend(model, bundled.Key, yaml.Key, DependencyScope.Runtime);
        return model;
    }

    /// <summary>
    ///     Builds a model that holds every kind of data that one of the writers must drop.
    /// </summary>
    /// <returns>The model.</returns>
    public static SbomModel EveryDropKind()
    {
        var model = NewGenerated("Demo.Drops", "3.0.0");
        var subject = model.Subject!;
        model.Creation.Organizations.Add(new Party { Name = "Second Organization" });
        model.Creation.Comment = "A free-text creation comment.";

        // Two compound licenses on one component, and a license reference inside a compound expression
        subject.DeclaredLicense = LicenseValue.Parse("MIT OR LicenseRef-Drops");
        subject.ConcludedLicense = LicenseValue.Parse("MIT AND Apache-2.0");
        subject.ConcludedProvenance = LicenseProvenance.DeclaredCopy;
        model.ExtractedLicenses["LicenseRef-Drops"] = new ExtractedLicense
        {
            Id = "LicenseRef-Drops",
            Name = "Drops License",
            Text = "The drops license text.",
        };

        // Two originators, a CycloneDX-only kind, and a component reached with two scopes
        var other = AddPackage(model, "Other.Package", "1.0.0", "Other Supplier");
        other.Originators.Add(new Party { Name = "First Author" });
        other.Originators.Add(new Party { Name = "Second Author" });
        var platform = AddPackage(model, "Platform.Package", "1.0.0", "Platform Supplier");
        platform.Kind = ComponentKind.Platform;
        Depend(model, subject.Key, other.Key, DependencyScope.Runtime, "a relationship comment");
        Depend(model, platform.Key, other.Key, DependencyScope.Build);

        // A second described element, a file with two containers, a file without SHA-1, and file kinds
        model.DescribedKeys.Add(other.Key);
        AddFile(model, subject.Key, "lib/shared.dll", "shared", FileKind.Binary, true);
        model.Relationships.Add(new Relationship(other.Key, RelationshipKind.Contains, null, "file:lib/shared.dll"));
        var noSha1 = new FileEntry { Key = "file:lib/no-sha1.dll", Path = "lib/no-sha1.dll" };
        noSha1.Hashes.Add(HashAlgorithmId.Sha256, Digest("no-sha1", 32));
        model.Files[noSha1.Key] = noSha1;
        model.Relationships.Add(new Relationship(platform.Key, RelationshipKind.Contains, null, noSha1.Key));

        // Unmapped source data of each reported category
        model.CountUnmapped("annotations", 2);
        model.CountUnmapped("relationship types", 3);
        model.CountUnmapped("hash algorithms", 1);
        return model;
    }

    /// <summary>
    ///     Builds a model whose dependencies form a cycle.
    /// </summary>
    /// <returns>The model.</returns>
    public static SbomModel Cycle()
    {
        var model = NewGenerated("Demo.Cycle", "1.0.0");
        var a = AddPackage(model, "Cycle.A", "1.0.0", "Cycle Supplier");
        var b = AddPackage(model, "Cycle.B", "1.0.0", "Cycle Supplier");
        Depend(model, model.Subject!.Key, a.Key, DependencyScope.Runtime);
        Depend(model, a.Key, b.Key, DependencyScope.Runtime);
        Depend(model, b.Key, a.Key, DependencyScope.Runtime);
        return model;
    }

    /// <summary>
    ///     Creates a generated package model with a subject, a creator organization and a tool.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="version">The package version.</param>
    /// <returns>The model.</returns>
    public static SbomModel NewGenerated(string id, string version)
    {
        var model = new SbomModel
        {
            ArtifactType = ArtifactType.Nupkg,
            Timestamp = Timestamp,
        };
        model.Creation.Organizations.Add(new Party
        {
            Name = "DEMA Consulting",
            Url = "https://www.demaconsulting.com",
            Email = "sbom@demaconsulting.com",
        });
        model.Creation.Tools.Add(new ToolInfo { Name = "SbomMark", Version = "0.0.0", Vendor = "DEMA Consulting" });
        model.Creation.Lifecycle = SbomMark.Model.LifecyclePhase.PostBuild;
        model.Creation.Context = "Generated by the SbomMark test corpus";

        var subject = AddPackage(model, id, version, "DEMA Consulting");
        model.DescribedKeys.Add(subject.Key);
        return model;
    }

    /// <summary>
    ///     Adds a NuGet package component keyed by its purl key (the id in lowercase).
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version.</param>
    /// <param name="supplier">The supplier organization name.</param>
    /// <returns>The component.</returns>
    public static SbomMark.Model.Component AddPackage(SbomModel model, string id, string version, string supplier)
    {
        var purl = $"pkg:nuget/{id}@{version}";
        var component = new SbomMark.Model.Component
        {
            Key = PackageUrl.Parse(purl).Key,
            Name = id,
            Version = version,
            Purl = purl,
            Supplier = new Party { Name = supplier },
        };
        model.Components[component.Key] = component;
        return component;
    }

    /// <summary>
    ///     Adds a file with SHA-1, SHA-256 and SHA-512 hashes of fixed content, contained by a component.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="container">The container key.</param>
    /// <param name="path">The package-relative path.</param>
    /// <param name="content">The content to hash.</param>
    /// <param name="kind">The file kind.</param>
    /// <param name="executable">Whether the file is executable.</param>
    /// <returns>The file.</returns>
    public static FileEntry AddFile(
        SbomModel model,
        string container,
        string path,
        string content,
        FileKind kind,
        bool executable)
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(content));
        var file = new FileEntry { Key = "file:" + path, Path = path };
        file.Hashes.AddMissing(ContentHashes.ComputeFileHashes(stream));
        file.Kinds.Add(kind);
        file.Classification.Executable = executable;
        file.Classification.Archive = false;
        file.Classification.Structured = false;
        model.Files[file.Key] = file;
        model.Relationships.Add(new Relationship(container, RelationshipKind.Contains, null, file.Key));
        return file;
    }

    /// <summary>
    ///     Adds a depends-on relationship.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="from">The dependent key.</param>
    /// <param name="to">The dependency key.</param>
    /// <param name="scope">The scope.</param>
    /// <param name="comment">A comment, or null.</param>
    public static void Depend(SbomModel model, string from, string to, DependencyScope scope, string? comment = null) =>
        model.Relationships.Add(new Relationship(from, RelationshipKind.DependsOn, scope, to, comment));

    /// <summary>
    ///     Creates a deterministic hexadecimal digest of a given byte length from a seed.
    /// </summary>
    /// <param name="seed">The seed text.</param>
    /// <param name="bytes">The digest length in bytes (at most 64).</param>
    /// <returns>The lowercase hexadecimal digest.</returns>
    public static string Digest(string seed, int bytes)
    {
        using var sha512 = System.Security.Cryptography.SHA512.Create();
        var hash = sha512.ComputeHash(System.Text.Encoding.UTF8.GetBytes(seed));
        return ContentHashes.ToHex(hash.Take(bytes).ToArray());
    }
}
