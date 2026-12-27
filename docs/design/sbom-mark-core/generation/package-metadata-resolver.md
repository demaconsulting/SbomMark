### PackageMetadataResolver

![Generation Structure](GenerationView.svg)

#### Purpose

`PackageMetadataResolver` reads the metadata of restored packages from the local package folders. Its single
responsibility is to find the folder of a package, read its nuspec and the source feed it came from, and derive the
distribution URL and the file name, without network access (decisions D11 and D27).

The unit is in `PackageMetadataResolver.cs`, which also holds the record `PackageMetadata`. The helper `NuspecInfo` (in
`NuspecInfo.cs`, with the record `NuspecDependency`) belongs to this unit: it parses a nuspec, both for the packages of
the folders and for the nuspec inside the packaged `.nupkg`.

Two neighboring units do the file reading and the trust decisions for this one: `ConfinedFiles` (see *ConfinedFiles
Design*) reads the files of a package folder whose names come from untrusted data, and `PackageFolderTrust` (see
*PackageFolderTrust Design*) decides which package folders may be read.

#### Data Model

**PackageMetadata**: `sealed record` — `Directory` (the package folder), `Nuspec` (the parsed nuspec, or null when it is
missing or malformed) and `Source` (the feed from `.nupkg.metadata`, or null). `Folder` (derived) is the package folder
as a `PackageFolder` below the trusted package cache folder, which every later read of a file of the package uses.
`IsNuGetOrg` (derived) is true when the source is an https address whose host is exactly `api.nuget.org` or
`www.nuget.org`, so that a mirror or a lookalike host is not.

**NuspecInfo**: `sealed class` — `Id`, `Version`, `Authors`, `Description`, `Copyright`, `ProjectUrl`, `LicenseType`
(`expression` or `file`), `License` (the expression or the package-relative file path), `LicenseUrl` (the deprecated
URL), `RepositoryUrl`, `DevelopmentDependency` and `Dependencies` (a list of `NuspecDependency` with `Id`, `Range`,
`Include` and `Exclude`, each package id once, over all dependency groups; the first range wins, except that the
`include` and `exclude` of a group in which the assets flow replace those of a first group in which they do not),
`PackageTypes` (the `name` of each `packageType` of `packageTypes`, trimmed, each once without regard to case, in file
order) and `IsDotnetTool` (whether `DotnetTool` is among them, in any letter case; decision D76). Empty
elements are null. `Authors` is the
trimmed text as written; the internal static `NormalizeAuthors(string?)` turns it into the text of the inferred
supplier and manufacturer. `NuspecDependency.FlowsToConsumer` (decision D69) tells whether a compile, runtime or native
asset of the dependency flows to the consumer: the assets are `include` (all when it is absent or lists `All`) without
`exclude` (an `All` removes every asset; case-insensitive, separated by commas or semicolons). The NuGet default
`exclude="Build,Analyzers"` leaves all three, so it is no evidence of a build-only dependency; only a dependency that
leaves none of them is.

Both types are immutable after construction. The resolver is stateless and thread-safe.

#### Key Methods

**Resolve**: Resolves the metadata of a package library.

- *Parameters*: `IReadOnlyList<string> packageFolders` — the package folders that may be read, that is, the folders of
  the assets file that `PackageFolderTrust` accepted (see *PackageFolderTrust Design*); `AssetsLibrary library`.
- *Returns*: `PackageMetadata?` — null when no folder holds the package.
- *Preconditions*: None.
- *Postconditions*: Nothing is written.

The relative path is the `path` of the library (`id/version`, lowercase), or built from the name and version. The first
package folder that holds the directory wins. The nuspec is `{id}.nuspec` in the directory, or else the first `*.nuspec`
in ordinal order; the source is the `source` property of `.nupkg.metadata`. Missing or malformed files give null values.

**DistributionUrl** and **PackageFileName**: Derive
`https://api.nuget.org/v3-flatcontainer/{id}/{version}/{id}.{version}.nupkg` and `{id}.{version}.nupkg`, with the id and
the normalized version in lowercase [D27]. The engine uses the URL only for a package from nuget.org; a package from
another feed gets no distribution URL and a `repository_url` qualifier on its purl.

**ReadFileText**: Reads a text file of a package folder.

- *Parameters*: `string directory`; `string relativePath`.
- *Returns*: `string?` — the text with LF line endings, or null when the file does not exist, lies outside the folder or
  is refused by a confinement rule.

The path comes from untrusted data (decision D12) and goes through `ConfinedFiles` (see *ConfinedFiles Design*),
after the lexical check `ConfinedPath`, which rejects an empty path, control characters, a rooted path, a drive letter
and any path that is not strictly inside the folder after normalization.

**ReadNoticeText**: Reads the upstream `NOTICE` file (the first file whose name starts with `NOTICE`, in ordinal order,
directly in the package folder), trimmed, or null when there is none, it is empty or it is refused [D25].

**NuspecInfo.NormalizeAuthors**: Normalizes the comma-separated authors of a nuspec for the inferred supplier and
manufacturer (decision D66).

- *Parameters*: `string? authors`.
- *Returns*: `string?` — the names joined by a comma and a space, or null when the text is null or has no name.
- *Preconditions*: None. *Postconditions*: Nothing is written.

The text is split on commas, each name is trimmed, empty names are dropped, and the names are joined with `", "`. A
single author is returned as trimmed, with its inner spaces kept; semicolons and inner white space are not touched. The
result is plain ASCII punctuation: no zero-width, non-breaking or other invisible character is added. Both readers of
the authors use it (the dependency components of `DependencyGraphStage`, and the subject of `GenerationEngine`), so the
same nuspec gives the same supplier text everywhere; a supplier of the caller, a decoration or an embedded SBOM is not
passed through it.

**NuspecInfo.Parse**: Parses a nuspec namespace-agnostically (nuspec files exist in several schema versions) with DTD
processing prohibited and no external resolver. The nuspec of a package cache is untrusted data, so at most 4 MiB
(`NuspecInfo.MaxBytes`) are read from the stream, one byte more than the limit, and a larger nuspec is an
`XmlException` like a malformed one (decision D46). The `.nupkg.metadata` is bounded the same way (a larger file has
no source), and so are the license and notice texts (see *PayloadReader Design*).

#### Error Handling

- A package that is not in any folder resolves to null; the engine reports SBM3003 and keeps the package with
  `NOASSERTION` metadata.
- A malformed nuspec in a package folder or a malformed `.nupkg.metadata` is treated as missing.
- `NuspecInfo.Parse` throws `XmlException` for content that is not well-formed XML; the callers catch it.
- A file path outside the package folder is not read (null), which protects against a license file path from package
  metadata that is not trusted; `ConfinedFiles` also refuses a link or hard link that leads outside it (see
  *ConfinedFiles Design*).

#### Dependencies

- **AssetsFile** — the `AssetsLibrary` record.
- **PayloadReader** — `ReadText` for the text normalization.
- **ConfinedFiles** — every read of a file of a package folder, and the `PackageFolder` and `FileAccessReport` types.
- **PackageFolderTrust** — the path comparison rule of the lexical check.
- **.NET BCL** — `Directory`, `File`, `System.Text.Json` and `System.Xml.Linq`.

#### Callers

- **GenerationEngine** — resolves each package, derives the URL and file name, reads license and notice texts.
- **PayloadReader** — parses the nuspec of the packaged `.nupkg` with `NuspecInfo.Parse`.
- **LicenseResolver** — reads the license, license URL and dependencies from a `NuspecInfo`.
- **ConfinedFiles** — calls the lexical check `ConfinedPath` before every confined read.
