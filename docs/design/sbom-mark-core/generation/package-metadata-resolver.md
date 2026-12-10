### PackageMetadataResolver

![Generation Structure](GenerationView.svg)

#### Purpose

`PackageMetadataResolver` reads the metadata of restored packages from the local package folders. Its single
responsibility is to find the folder of a package, read its nuspec and the source feed it came from, and derive the
distribution URL and the file name, without network access (decisions D11 and D27).

The unit is in `PackageMetadataResolver.cs`, which also holds the record `PackageMetadata`. The helper `NuspecInfo` (in
`NuspecInfo.cs`, with the record `NuspecDependency`) belongs to this unit: it parses a nuspec, both for the packages of
the folders and for the nuspec inside the packaged `.nupkg`. So does the helper `ConfinedFiles` (in `ConfinedFiles.cs`),
which reads the files of a package folder whose names come from untrusted data (see *Confined Reads*). So does the
helper `FileAccessReport` (in `FileAccessReport.cs`), which collects the folders that were read with reduced
guarantees for the SBM3018 diagnostic.

`PackageFolderTrust` (in `PackageFolderTrust.cs`) is the fourth helper: it decides which package folders may be read
(see *Trusted Package Folders*).

#### Data Model

**PackageMetadata**: `sealed record` — `Directory` (the package folder), `Nuspec` (the parsed nuspec, or null when it is
missing or malformed) and `Source` (the feed from `.nupkg.metadata`, or null). `IsNuGetOrg` (derived) is true when the
source contains `nuget.org`.

**NuspecInfo**: `sealed class` — `Id`, `Version`, `Authors`, `Description`, `Copyright`, `ProjectUrl`, `LicenseType`
(`expression` or `file`), `License` (the expression or the package-relative file path), `LicenseUrl` (the deprecated
URL), `RepositoryUrl`, `DevelopmentDependency` and `Dependencies` (a list of `NuspecDependency` with `Id` and `Range`,
each package id once, over all dependency groups; the first range wins). Empty elements are null.

Both types are immutable after construction. The resolver is stateless and thread-safe.

#### Key Methods

**Resolve**: Resolves the metadata of a package library.

- *Parameters*: `IReadOnlyList<string> packageFolders` — the package folders that may be read, that is, the folders of
  the assets file that `PackageFolderTrust` accepted (see *Trusted Package Folders*); `AssetsLibrary library`.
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

The path comes from untrusted data (decision D12) and goes through `ConfinedFiles` (see *Confined Reads*).

**ReadNoticeText**: Reads the upstream `NOTICE` file (the first file whose name starts with `NOTICE`, in ordinal order,
directly in the package folder), trimmed, or null when there is none, it is empty or it is refused [D25].

**NuspecInfo.Parse**: Parses a nuspec namespace-agnostically (nuspec files exist in several schema versions) with DTD
processing prohibited and no external resolver.

#### Confined Reads

The helper `ConfinedFiles` (in `ConfinedFiles.cs`) is the only code of the unit that touches the file system for a path
that comes from untrusted data: the package path of the assets file, the nuspec, the license file, the notice file and
`.nupkg.metadata` (decision D12; `DependencyClassifier` uses it too, to hash the package files that attribute payload
files). Its members are `DirectoryExists`, `ReadFile` (the reader runs while the file is open) and `ListFiles`.

- **Pre-check, every target**: `ConfinedPath` rejects an empty path, control characters, a rooted path, a drive letter
  and any path that is not strictly inside the folder after normalization.
- **`net10.0` and `net11.0`** (`#if NET10_0_OR_GREATER`): the read then goes through a FileScope `Scope` rooted at the
  trusted package cache folder, not at the package folder (`PackageFolder` carries both), created per call with the
  `within` link mode and `ReadOnly`. The package folder path comes from the untrusted assets file, so a scope rooted at
  it could be moved by replacing the folder with a link between two reads. A link is followed only when its final
  target lies under the cache folder; a hard-linked file, a mount crossing and a path outside the root are refused, and
  the decision is made on the opened file and not on the path text, so a link swapped in after the check cannot
  redirect the read. A link counts as a file in a listing, and reading it decides.
- **`netstandard2.0`**: only the pre-check applies; the target has no FileScope.

A refusal for a link, an escape or a hard link is reported like a missing file, so the existing diagnostics apply: the
engine reports SBM3003 for a package folder that is refused, the classifier leaves a payload file unattributed
(SBM3016), and a license file that is refused gives no license text (SBM3015 and SBM3010).

A root that FileScope refuses only because its file system is not classified as local (`NetworkRefused`: a network
share, a FUSE file system, the overlay file system of a container) is not a refusal of the data. The scope is created
again with the reduced-guarantees option, still in the `within` mode and read-only, so a build in a container keeps a
complete SBOM, and the folder is recorded in the `FileAccessReport` of the run. The engine turns the report into one
information diagnostic per generation, SBM3018, which names the folders. The reduced scope keeps the native operations,
so a link, an escape or a hard link is still refused in it; only the race and file-system guarantees that a non-local
file system cannot give are lost. The threat that the scope addresses is a malicious path in the assets file or the
package data, not an attacker who races the build.

#### Trusted Package Folders

The `packageFolders` of `project.assets.json` are restore output, which a crafted or tampered file can point at any
local folder, and a package folder is the root of every read of its packages (`ConfinedFiles` confines only the relative
suffix below the root). So the assets file does not choose the roots. `PackageFolderTrust` works from the NuGet
configuration of the build instead:

- **`TrustedFolders`** collects the trusted folders of a run: the folders that the caller passes
  (`SbomGenerationOptions.PackageFolders`; MSBuild passes `NuGetPackageFolders` and `NuGetPackageRoot`, which hold the
  global packages folder, with the effect of `NUGET_PACKAGES` and a configured `globalPackagesFolder`, and the
  configured fallback folders; the tool takes `--package-folder`), the folder of the `NUGET_PACKAGES` environment
  variable, and the default global packages folder of the user (`~/.nuget/packages`). They are normalized to full paths
  without a trailing separator.
- **`Select`** keeps a folder of the assets file only when it is the same folder as a trusted one (comparison by the
  full path, ignoring the letter case except on Linux), and then uses the trusted spelling. A subfolder or a parent of a
  trusted folder is not trusted. Any other folder is skipped and reported once per run as the warning SBM3021, which
  names it; the packages that it would have held are then not found (SBM3003).
- **Opt-in**: `SbomGenerationOptions.TrustAssetsPackageFolders` (tool: `--trust-assets-package-folders`; MSBuild:
  `SbomMarkTrustAssetsPackageFolders`) trusts the folders of the assets file as they are, for an assets file that the
  caller controls. It is off by default.

A warning and not an error is raised because the SBOM remains correct and complete for what it does read, and the
unresolved packages are already flagged (SBM3003); a build that treats warnings as errors still fails.

#### Error Handling

- A package that is not in any folder resolves to null; the engine reports SBM3003 and keeps the package with
  `NOASSERTION` metadata.
- A malformed nuspec in a package folder or a malformed `.nupkg.metadata` is treated as missing.
- `NuspecInfo.Parse` throws `XmlException` for content that is not well-formed XML; the callers catch it.
- A file path outside the package folder, and on `net10.0` and `net11.0` a link or hard link that leads outside it, is
  not read (null), which protects against a license file path from package metadata that is not trusted.
- A package folder on a file system that FileScope cannot identify as local is read with reduced guarantees on
  `net10.0` and `net11.0` and reported once as SBM3018; its packages resolve as usual.

#### Dependencies

- **AssetsFile** — the `AssetsLibrary` record.
- **PayloadReader** — `ReadText` for the text normalization.
- **FileScope** (OTS, `net10.0` and `net11.0` only) — the confined scope behind `ConfinedFiles`.
- **.NET BCL** — `Directory`, `File`, `System.Text.Json` and `System.Xml.Linq`.

#### Callers

- **GenerationEngine** — resolves each package, derives the URL and file name, reads license and notice texts.
- **PayloadReader** — parses the nuspec of the packaged `.nupkg` with `NuspecInfo.Parse`.
- **LicenseResolver** — reads the license, license URL and dependencies from a `NuspecInfo`.
