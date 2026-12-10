### PackageFolderTrust

![Generation Structure](GenerationView.svg)

#### Purpose

`PackageFolderTrust` decides which package folders may be read. Its single responsibility is to take the roots of every
file read from the NuGet configuration of the build, and not from the `packageFolders` of `project.assets.json`, which
is restore output that a crafted or tampered file can point at any local folder.

The unit is in `PackageFolderTrust.cs`. A package folder is the root of every read of its packages (`ConfinedFiles`
confines only the relative suffix below the root), so a root that the assets file chooses would let it direct the reads
to any local folder.

#### Data Model

`PackageFolderTrust` is a `static class`; it is stateless and thread-safe. It exposes the comparison rule of paths
(`PathComparison` and `PathComparer`: ordinal ignoring the letter case on Windows only, whose file systems are
case-insensitive, and ordinal elsewhere, so that the check can refuse a folder but never trusts another one);
`PackageMetadataResolver` uses the same rule for its lexical check.

#### Key Methods

**TrustedFolders**: Collects the trusted folders of a run.

- *Parameters*: `IEnumerable<string> configured` — the folders that the caller passes
  (`SbomGenerationOptions.PackageFolders`; MSBuild passes `NuGetPackageFolders` and `NuGetPackageRoot`, which hold the
  global packages folder, with the effect of `NUGET_PACKAGES` and a configured `globalPackagesFolder`, and the
  configured fallback folders; the tool takes `--package-folder`).
- *Returns*: `IReadOnlyList<string>` — the configured folders, the folder of the `NUGET_PACKAGES` environment variable
  and the default global packages folder of the user (`~/.nuget/packages`), normalized to full paths without a trailing
  separator, without duplicates.

**Select**: Chooses the package folders of the assets file that may be read.

- *Parameters*: `IEnumerable<string> assetsFolders` (the `packageFolders` of the assets file); `IReadOnlyList<string>
  trusted`; `bool trustAssets`; `HashSet<string> reported` (the folders already reported in this run, so that each is
  reported once); `DiagnosticList diagnostics`.
- *Returns*: `List<string>` — the folders to read.

A folder of the assets file is kept only when it is the same folder as a trusted one (comparison by the full path,
ignoring the letter case except on Linux), and then the trusted spelling is used. A subfolder or a parent of a trusted
folder is not trusted. Any other folder is skipped and reported once per run as the warning SBM3021, which names it; the
packages that it would have held are then not found (SBM3003). A value that is not a usable path is skipped and reported
with SBM3019. With `SbomGenerationOptions.TrustAssetsPackageFolders` (tool: `--trust-assets-package-folders`; MSBuild:
`SbomMarkTrustAssetsPackageFolders`) every folder of the assets file is trusted as it is, for an assets file that the
caller controls. It is off by default.

#### Error Handling

A warning and not an error is raised for an untrusted folder because the SBOM remains correct and complete for what it
does read, and the unresolved packages are already flagged (SBM3003); a build that treats warnings as errors still
fails. A value that is not a path is reported and skipped, and nothing throws.

#### Dependencies

- **DiagnosticList** (Api) — receives SBM3019 and SBM3021.
- **.NET BCL** — `Path`, `Environment` and `OperatingSystem`.

#### Callers

- **GenerationEngine** — collects the trusted folders and selects the package folders of each assets file before it
  resolves any package.
- **PackageMetadataResolver** — uses the path comparison rule for its lexical check.
