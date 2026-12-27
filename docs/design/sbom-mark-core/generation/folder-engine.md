### FolderEngine

![Generation Structure](GenerationView.svg)

#### Purpose

`FolderEngine` builds the neutral model of a folder of files, such as the output of `dotnet publish`, the output folder
of a native build or the payload of an installer, for which no package file exists. Its single responsibility is the
folder as an input: it hashes the files, reads the `*.deps.json` files of the folder for the components, runs the
detectors that apply to a folder (the packages that a named `packages.config` lists and the restore graph of a named
`project.assets.json`, decisions D33, D41 and D45), and
attributes each file to the component that contributes it. The classification, the components, the relationships and the
attribution are the shared *DependencyGraphStage*. Everything after the model, such as the decoration, the conformance
warnings and the writers, is shared with package generation through `SbomGenerator`, which chooses the engine by
`SbomGenerationOptions.PayloadDirectory`.

The unit is in `FolderEngine.cs`, with the helper `SingleFileBundle.cs` (the marker of a single-file bundle); the reader
of the deps files is *DepsFile*.

#### Data Model

**FolderEngine**: `sealed class`, one instance per run, not thread-safe. It holds the options, the diagnostics, the
model under construction, the graph that the detectors fill, the shared `DependencyGraphStage`, the files (path,
hashes, content class), the owner component of each file that a deps file claims, and the names of the folder's own
assemblies.

The subject is a component of the kind that the options give (an application by default) with the purl
`pkg:generic/{name}@{version}` and the artifact type `Folder` of decision D8, so the identity of a folder SBOM never
equals that of a package with the same name and version. When `SbomGenerationOptions.InstallerEvidence` is not `None`
(PR 10), the folder stands for an MSI: the artifact type is `Msi`, so the identity of decision D8 differs from that of
a folder with the same name and version, and the creation context names the evidence: the installed bytes (the folder
is an administrative image), the payload that is bound into the installer, or fallback evidence (decision D30). The
subject has no file name, and is classified as neither an executable nor an archive. The subject has contains-complete
content.

#### Key Methods

**SingleFileBundle.IsBundle**: Checks whether an executable is a .NET single-file bundle (`dotnet publish
-p:PublishSingleFile=true`).

- *Parameters*: the stream of the executable, positioned at its start.
- *Returns*: true when the stream holds the 32-byte signature of the bundle header and the 8 bytes before it are not 0.

The host executable of every apphost and single-file host carries the signature, preceded by the offset of the bundle
header; a host that was never bundled has the offset 0, and the bundler writes the position of the header there. The
scan reads the stream once, front to back, in chunks that overlap by the length of the offset and the signature, and
stops at the first signature. The files that are scanned are those that the content sniffer classifies as binary with
the extension `.exe` or none (the apphost of a platform without extensions), so no library of a publish folder is read
twice.

**Run**: Generates the model.

- *Parameters*: `SbomGenerationOptions options`, with `PayloadDirectory`, `SubjectName` and `SubjectVersion`, and
  optionally `SubjectLicense`, `SubjectPurl` and `SubjectUrl`.
- *Returns*: the model and the warnings of the run.
- *Errors*: `SbomException` with SBM3007 (folder missing, name or version missing, or both a package and a folder),
  SBM3009 (timestamp), SBM3011 (namespace base), SBM3012 (paths that differ only by case) or SBM3051 (a subject
  license, package URL or home page that is not valid); `ArgumentException` for an unknown subject kind.

The steps are:

1. Validate the inputs and resolve the timestamp with the rules of package generation (decision D7); throw the errors.
2. Enumerate the files in ordinal order. A link (a symbolic link or a junction) is neither followed nor listed and is
   reported as SBM3020, so a link cannot lead the generator outside the folder or into a loop. Hash each file with
   SHA-1, SHA-256 and SHA-512 and classify it from its first bytes, as the payload reader does. An empty folder is
   SBM3008. A binary with the extension `.exe`, or none, is also scanned for the marker of a single-file bundle
   (*SingleFileBundle*, decision D45): the host executable carries a signature that is preceded by the offset of the
   bundle header, which is non-zero once the file was bundled.
3. Create the subject. With installer evidence the diagnostic is SBM3022 for `FallbackFolder` (a warning: the hashes are
   those of the payload files and not verified against the installed bytes) and SBM3023 for `PayloadFolder`
   (information: the payload that is bound into an installer); `InstalledBytes` adds none. Without a supplier the
   warning is SBM3006. The license of a folder, which nothing in it declares, is the `SubjectLicense` of the options
   when it is given (declared and concluded, first-party, as the license of a package, decision D23) and SBM3010
   otherwise; a decoration override of the license outranks the option (D51, D74). `SubjectPurl`, when given, replaces
   the generic purl `pkg:generic/{name}@{version}` and is the key of the subject; `SubjectUrl` is its home page and the
   fallback of the manufacturer and author URLs (decision D74).
4. Read each `*.deps.json` file with `DepsFile`; a file that cannot be read is SBM3019. For each library of type
   `package` or `runtimepack` create a NuGet component with its package SHA-512 as the deployable hash; for each project
   other than the application of the deps file create a first-party component with the generic purl
   `pkg:generic/{name}@{version}`, no NuGet purl and the hashes of the one `.dll` that it owns (`AddProjectHashes`,
   decisions D51 and D67: all hashes of the payload entry, with the file name and classification of the assembly and
   `sbommark:hashSource=payload`), with the version of the subject and the provenance `built-from-source`, as the
   project references of decision D28. `AddProjectHashes` also records, through
   `DependencyGraphStage.RecordBuiltStatements`, the statements that the build makes about each such project that owns
   files (its dependencies and contents complete), to be decided on the final graph by
   `EmbeddedSbomMerger.ApplyCarried`; the packages of the deps files get none. The library of the application itself,
   and the libraries of type `reference`, are not components.
5. Add the dependencies: the subject depends on the libraries that the application entry lists (or, without an
   application entry, on those that no other library lists) and contains the first-party projects; each library depends
   on the libraries that it lists.
6. Select and run the detectors (decision D41; see *DetectorSelection Design*): the default set of a folder is
   `project-assets` when an assets file is named (decision D45), `packages-config` when a file is named, the embedded
   SBOM detector with either, `input-sbom` when SBOMs are named, and
   every plugin; a named detector that cannot apply is SBM3028. The detectors run with the state that lets an assets
   binding stand for the only target of its file. The packages that a graph or a list names become nodes and unify
   with the components of a deps file by canonical package URL; the component of the node wins. A bundle that was found
   in step 2 and no assets file is the information SBM3043. The packages that the deps files list as direct
   dependencies of the application are the declared dependencies of the folder; without a deps file the direct
   packages of the graph that are not development dependencies ship by declaration.
7. Classify the nodes against the files and let the stage build: the components of the nodes, each file as contained
   by the node or deps component that contributes it (the paths that the deps file gives, relative to the folder of the
   deps file) else by the subject, the relationships, and the merge of the embedded SBOMs of the packages that a list
   names, and then the SBOMs that the caller names (decision D38; an unusable one, SBM3041, ends the run). The subject's
   dependencies are complete when a source of them was read (a deps file, an assets graph, or a list) and every package
   of the list could be read, and unknown otherwise.
8. Report each binary that no component contains and that is not an assembly of the folder's own projects (the subject,
   the application of a deps file, its project libraries and the assembly names that the caller passes, a custom
   `AssemblyName`) as SBM3016, the rule of decision D6. A static library in a folder is an ordinary file (decision D41).

#### Error Handling

- Input errors are collected, not thrown one at a time: SBM3007 (folder missing, name or version missing, or both a
  package and a folder), SBM3009 (timestamp), SBM3011 (namespace base) and SBM3051 (a subject license that is not an
  SPDX license expression, a subject purl that is not a package URL, a subject URL that is not an absolute http or https
  URL) are added to the diagnostics, and the engine
  throws one `SbomException` with all of them before it reads any file. SBM3012 (paths that differ only by case) is an
  error that stops the run in the same way.
- An unknown installer evidence value is a programming error and throws `ArgumentException`.
- Problems with the content of the folder are warnings or information in the model's diagnostics and do not stop the
  run: SBM3008 (empty folder), SBM3020 (a link that is skipped), SBM3019 (a `*.deps.json` file that cannot be read),
  SBM3016 (a binary that no component contains), SBM3017 (a component without a resolvable version), SBM3006 (no
  supplier), SBM3010 (no license), SBM3043 (a single-file bundle without an assets file) and, for an installer, SBM3022
  and SBM3023. A missing assets file is the error SBM3001 and an assets binding without a unique target is SBM3002.
- File system errors while the files are listed or hashed (`IOException`, `UnauthorizedAccessException`) are not
  handled here. They propagate to `SbomGenerator.Generate`, which reports them as SBM9001.
- `DepsFile.Read` never throws, so a damaged deps file cannot stop the run.

#### Dependencies

- **DepsFile**: reads the `*.deps.json` files (see *DepsFile Design*).
- **DependencyGraphStage**, **DetectorSelection** and the standard detectors **AssetsDetector**,
  **PackagesConfigDetector** and
  **EmbeddedSbomDetector**: the shared stage and the detectors that apply to a folder (see *DependencyGraphStage Design*
  and *DetectorSelection Design*).
- **SingleFileBundle**: a helper of this unit (`SingleFileBundle.cs`) that reads the marker of a single-file bundle
  from a host executable (see *SingleFileBundle* below).
- **ContentSniffer** and **ContentHashes**: classify each file from its first bytes and compute its SHA-1, SHA-256 and
  SHA-512 hashes (see *ContentSniffer Design* and *ContentHashes Design*).
- **NuGetVersion**, **PackageUrl** and **PackageMetadataResolver**: normalize versions, build the purls and find the
  package file names of the components (see *AssetsFile Design*, *PackageUrl Design* and *PackageMetadataResolver
  Design*).
- **GenerationEngine**: the timestamp, namespace base and subject kind rules are shared with it (see *GenerationEngine
  Design*).
- **DiagnosticList**: the aggregation of diagnostics (see *SbomDiagnostic Design*).
- **.NET BCL**: `DirectoryInfo` and `FileStream`.

#### Callers

- **SbomGenerator**: `SbomGenerator.Generate` chooses this engine when `SbomGenerationOptions.PayloadDirectory` is set
  (see *SbomGenerator Design*).

#### Design Decisions

- A deps file is untrusted data like an assets file, so the engine uses it only as data: it reads no package folder (see
  *PackageFolderTrust Design* and *ConfinedFiles Design*, which do not apply to the deps file) and no path that the file
  names, only the files that it enumerated itself, links excluded. The packages that a named `packages.config` lists
  are read from their folder through the confined reads (see *PackagesConfigDetector Design*). The names that the engine
  takes from either reach the Markdown documents through the escaping of `MarkdownText` (see *MarkdownText Design*).
- A deps file records no license, supplier or description, and the engine does not look into the global package folder:
  the result would depend on the machine. The components keep NOASSERTION, which the conformance warnings show, and a
  decoration supplies the rest. The packages of a list are different: their folder is named, so their metadata is read.
- A component's files are matched by their path in the folder and not by hash: a deps file has the hash of the package,
  not of the files, and a published folder is flat.
- A subject name and version are required, because a folder has neither a nuspec nor a version of its own.
- Links are skipped rather than resolved. The folder is the caller's own, but a publish folder can be a build output
  that holds links, and following them could list files that do not ship.
