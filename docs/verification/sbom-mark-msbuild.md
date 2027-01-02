# SbomMarkMsbuild

## Verification Approach

System-level verification of the MSBuild extension uses the packed `DemaConsulting.SbomMark.MSBuild` package as a
consumer gets it. The package tests in `test/DemaConsulting.SbomMark.MSBuild.PackageTests` copy a fixture under
`Fixtures/` to a temporary folder, reference the package under test from a local package source, run `dotnet pack` (or
`dotnet build`, `dotnet restore` and `dotnet nuget sign`) as separate processes, and read the packages that the pack
wrote with `System.IO.Compression`. Nothing is mocked: the task runs in the real MSBuild, the bundled tool runs as a
real process, and the packages are real. The test classes are `PackageIntegrationTests` (layout, hook, disable),
`EmbeddingTests` (project styles, output authority, incremental builds, diagnostics), `MigrationTests` (property
spellings, BSI inputs, build dependencies, formats and sidecars), `DocumentTests` (report and notices),
`ConsumptionTests` (signing, restoring in a consumer, repacking), `MultiProjectTests` (the tool-shaped repository of
decision D28) and `OwnPackageNoticesTests` (the notices of the package itself), `SiblingLicenseTests` (the licenses of
the sibling projects of one build, decision D68), `MsiTests` (WiX installers) and
`PackagesConfigTests` (projects that are not SDK-style, decision D44) and `PackageReferenceNativeTests` (the same with
`PackageReference` and the restore graph, decision D45). The fixtures are:

- `Direct`: a library that references the package. `Transitive`: `SampleApp` gets the package only through a project
  reference to `SampleLib`, so NuGet imports only the `buildTransitive/` props and targets.
- `SiblingLicenses`: a library (`MIT`) that references two packable projects of its build, one with an `Apache-2.0`
  expression and one with a license file, which do not use SbomMark (decision D68). With the global property
  `SampleDecorated` each sibling also concludes its own license in its own decoration (a variable from its project file,
  a variable item and a variable file; decision D68, 0.1.6), and `SampleConsumerDecoration` makes the library conclude
  one sibling itself.
- `MultiTarget` (`netstandard2.0` and `net10.0`), `Tool` (`PackAsTool`), `ToolRid` (a tool with two runtime
  identifiers), `Nuspec` (a `NuspecFile` pack whose id and version come from the nuspec and its properties) and
  `Consumer` (a project that restores a package from the pack output).
- `ToolShaped`: three projects of one release with the same version: `Sample.Core`, an internal library that is never
  published; `Sample.Lib`, a published library with third-party dependencies (Newtonsoft.Json and
  Microsoft.Extensions.Logging, which brings further packages); and `Sample.Tool`, a tool that bundles both.
- `BundledTool`: a repository shaped like SbomMark itself (decision D47): `Sample.BundledLib`, a published library with
  Newtonsoft.Json; `Sample.BundledTool`, a tool that references it and Microsoft.Extensions.Logging.Abstractions; and
  `Sample.BundlingTask`, a `netstandard2.0` package that publishes the tool into `tools/net10.0` with a project
  reference that only orders the build, and binds the restore data of the tool as the bundled evidence. The tests
  restore first and give the version `2.0.0` to the pack, so the restore data of every project says `0.0.0`.
- `PackagesConfig`: a stub with the shape of a Visual C++ project (the properties that a vcxproj defines, the import of
  the props and targets of the extension from `packages/{id}.{version}/build`, and a `Build` target that copies prebuilt
  files), built with `dotnet msbuild` by `PackagesConfigTests`. The test writes the `packages` folder (the extracted
  extension and three invented native packages) and the prebuilt output; no C++ toolchain is needed.
- `PackageReferenceNative`: the same stub for a project that uses `PackageReference`: it sets `ProjectAssetsFile` and
  `NuGetPackageFolders`, and `PackageReferenceNativeTests` extracts the extension into `ext`, writes the assets file
  with the target `native,Version=v0.0` and three invented native packages in a global packages folder.

All fixtures reference the package with `PrivateAssets="all"`, as `dotnet add package` does for a development
dependency. The tests that compare bytes fix the SBOM time stamp with `SbomMarkTimestamp`. FileAssert checks the layout
of the package in the CI build.

The package tests need the packed package: `build.ps1` and the CI build pack it first and name its folder in
`SBOMMARK_TEST_PACKAGES_DIR`. When no package is found the tests are skipped, and a skipped test is not evidence for a
requirement. All tests of a run share one NuGet package cache that is named after the hash of the package under test,
and every test that restores a package from a pack output uses a version that no earlier run used.

## Test Environment

The package tests run on .NET 10 on Windows, Linux, and macOS, and need the .NET SDK and network access to nuget.org
on the path (the fixtures restore a few packages, and the tool fixtures restore the apphost packs). The installer tests
of `MsiTests.cs` run on Windows only and are skipped elsewhere: they build the `Wix` fixture with the WiX SDK (restored
from nuget.org) and run `msiexec /a`, the administrative install, which extracts the files into a temporary folder
without a user interface and installs nothing. No test installs a product. The signing test creates a throwaway
self-signed code-signing certificate. The FileAssert package check runs in the CI build job after
`dotnet pack`.

## Acceptance Criteria

- The package has `developmentDependency` set, no `lib/` folder, the props and targets in `build/`,
  `buildMultiTargeting/` and `buildTransitive/`, the shared files in `buildCommon/`, the task assembly in
  `tasks/netstandard2.0/` and the published tool in `tools/net10.0/`.
- Packing a project of every supported style embeds a CycloneDX 1.6 and an SPDX 2.3 SBOM that describe the package that
  NuGet reports, and the embedded package restores and builds in a consuming project.
- `SbomMarkEnabled` and `GenerateSBOM` set to `false` stop the target; a symbol package is never changed; no reported
  package is the error SBM5001.
- The property spellings, the dead properties, the cross-checks and the BSI inputs behave as the design says, and every
  diagnostic reaches the build log with its code, so that `NoWarn`, `WarningsAsErrors` and `TreatWarningsAsErrors`
  apply.
- A repeated pack with unchanged inputs skips the target; a changed input regenerates the SBOMs; identical inputs give
  identical SBOM bytes.
- A package with embedded SBOMs can be signed and read by the NuGet tooling, and a signed package is refused.
- The report and notices files are written as asked, with the defaults of the command line, and the notices are
  embedded only when asked.
- A tool-shaped repository is described by kind, with the same identities in the sibling SBOMs and every shipped binary
  under a component.
- A component of the decoration whose hashes name a file (`hashes.sha512-file`) carries the SHA-256 and SHA-512 of that
  file in both formats, the file is not embedded, and a missing file fails the pack with SBM4011; an empty entry of
  `SbomMarkDecorationVariables` leaves the default of the decoration file, and an item with an empty value passes the
  empty value (decision D76).
- A component of the decoration that names a license text file and a copyright file (`license-text-file`,
  `copyright-file`) carries the text of those files of the package, in both formats and in the notices that the pack
  embeds; the license can be RTF; a tool package with a bundled native component and none of the old workarounds
  verifies, has no finding of the NTIA 2021 profile, and its `report --notices` has the text; a file that the package
  does not ship fails the pack with SBM4012 (decision D77).
- A sibling project of the build that is published in the same release carries the license of its own project (an
  expression or the text of a license file), never the license of the package that is built, and a change of that
  license regenerates the SBOMs (decision D68).
- A sibling project, and a package of the same release that is restored from a feed of the same run and listed in
  `SbomMarkPublishedProjects`, carries the concluded license that it states itself, with the property that names the
  source; a decoration or variable of the sibling regenerates the SBOMs, and the conclusion of the consumer wins
  (decision D68, 0.1.6).
- A WiX project gets SBOMs next to its MSI whose file hashes are those of an independent administrative install of that
  MSI, with the dependencies of the payload as components, and the installer carries SBOMs of its payload when asked.
- A project that is not SDK-style and has a `packages.config` gets SBOMs of its output folder after `Build`, with the
  packages as components and the extension as a development dependency, in a folder outside the output folder; a
  missing version is SBM5013, the switches turn the hook off, and an unchanged second build skips it.
- A project that is not SDK-style and uses `PackageReference` gets the restore graph of its assets file in the same
  SBOMs, and a WiX project that names `SbomMarkMsiAssetsFile` gets that graph in the SBOMs of its installer.
- A `SbomMarkWaive` item waives a conformance finding of a packed project: the pack passes a `warning` gate, the report
  lists the finding under `waivedFindings`, both embedded SBOMs record the waiver, an expired waiver returns the finding
  with SBM7313, a waiver on a component that does not ship is SBM7312 unless the component is evaluated, an invalid
  item fails the pack with its code, and a changed item regenerates the SBOMs (decision D82).

## Test Scenarios

**SbomMarkMsbuild_Pack_WaiveItem_WaivesFindingAndRecordsItInBothFormats**: A waiver item for a component finding makes
the pack pass the gate of that finding; the report lists it under `waivedFindings` with the reason, the reviewer and the
last day and no longer under `findings`, and both embedded SBOMs record the waiver (CycloneDX component properties, one
SPDX annotation). This scenario is tested by the test of the same name (in
`DecorationAndConformanceTests.cs` of the package tests).

**SbomMarkMsbuild_Pack_WaiveItemExpired_FindingReturnsWithSbm7313**: A waiver whose last day is before the creation time
of the SBOM has expired: the pack succeeds, the finding is reported again and the log has the warning SBM7313. This
scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_WaiveItemOnComponentThatDoesNotShip_StaleUnlessIncluded**: A waiver of a build-only package is
stale (SBM7312, which says why), and with the strict option the same item waives the finding. This scenario is tested
by the test of the same name.

**SbomMarkMsbuild_Pack_WaiveItemInvalid_FailsWithItsCode**: An unknown or document-level rule, a missing reason, a
missing rule and a bad expiry date each fail the pack with SBM4009, a component that the project does not have with
SBM4005, and the same rule and component twice with SBM4006, each with the message of the library. This scenario is
tested by the test of the same name (a theory).

**SbomMarkMsbuild_Pack_WaiveItemChanged_Regenerates**: A changed waiver regenerates the SBOMs of an unchanged package.
This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Package_Layout**: FileAssert opens the packed package and checks its entries and its manifest against
the first acceptance criterion, including the absence of the JSON Schema engine: no `NJsonSchema*.dll`,
`Namotion.Reflection.dll`, `Newtonsoft.Json.dll` and no `*.deps.json` under `tools/` (decision D81), so that the bundled
tool stays free of the engine that only the tool package carries. This scenario is tested by the FileAssert test
`SbomMarkMsbuild_Package_Layout` in
`.fileassert.yaml`. **SbomMarkMsbuild_Package_LayoutEntries_AreThoseOfTheFinalLayout** reads the same entries from the
package that the tests use. This scenario is tested by `SbomMarkMsbuild_Package_LayoutEntries_AreThoseOfTheFinalLayout`.

**SbomMark_SymbolPackages_Layout**: FileAssert opens the three symbol packages next to the packages and checks that each
holds only portable symbols at the paths of its assemblies; that of the MSBuild package holds the symbols of the task
assembly under `tasks/netstandard2.0/` and those of the tool and the core library under `tools/net10.0/`, and the
package itself holds no symbol. This scenario is tested by the FileAssert test `SbomMark_SymbolPackages_Layout` in
`.fileassert.yaml`.

**SbomMarkMsbuild_NuGetPackage_PackProject_RunsSbomMarkTask**: The `Direct` project is packed; the pack exits with code
0 and the one package holds both manifest entries, which only the task writes. This scenario is tested by
`SbomMarkMsbuild_NuGetPackage_PackProject_RunsSbomMarkTask`.

**SbomMarkMsbuild_NuGetPackage_SbomMarkDisabled_SkipsSbomMarkTask**: The project is packed with
`-p:SbomMarkEnabled=false`; the pack exits with code 0, the package has no `_manifest/` entry and the output holds no
SBM code. This scenario is tested by `SbomMarkMsbuild_NuGetPackage_SbomMarkDisabled_SkipsSbomMarkTask`.

**SbomMarkMsbuild_NuGetPackage_TransitiveConsumer_RunsSbomMarkTask**: `SampleApp` of the `Transitive` fixture is packed;
the NuGet-generated targets of `SampleApp` import the `buildTransitive/` targets of the package, and the package of
`SampleApp` holds the SBOMs. This scenario is tested by
`SbomMarkMsbuild_NuGetPackage_TransitiveConsumer_RunsSbomMarkTask`.

**SbomMarkMsbuild_Pack_LibraryProject_EmbedsBothSboms**: `SampleLib` 1.0.0 is packed; the CycloneDX document is version
1.6 with the subject `SampleLib` 1.0.0 and the library file, the SPDX document is `SPDX-2.3`, and the library is still
in the package. This scenario is tested by `SbomMarkMsbuild_Pack_LibraryProject_EmbedsBothSboms`.

**SbomMarkMsbuild_Pack_EmbeddedPackage_RestoresInConsumer**: The library is packed with a unique version; a consumer
project restores it from the pack output and builds; the package folder of NuGet holds the library and both SBOMs. This
scenario is tested by `SbomMarkMsbuild_Pack_EmbeddedPackage_RestoresInConsumer`.

**SbomMarkMsbuild_Pack_MultiTarget_EmbedsOneSetOfSboms**: The multi-targeting project gives one package with the
manifest entries once and the files of both frameworks in the SBOM. This scenario is tested by
`SbomMarkMsbuild_Pack_MultiTarget_EmbedsOneSetOfSboms`.

**SbomMarkMsbuild_Pack_PackAsTool_EmbedsSbomsOfAnApplication**: The tool project's SBOM has an application as its
subject and lists the tool assembly under `tools/net10.0/any/`. This scenario is tested by
`SbomMarkMsbuild_Pack_PackAsTool_EmbedsSbomsOfAnApplication`.

**SbomMarkMsbuild_Pack_RidSpecificTool_EmbedsIntoEachPackage**: The tool with two runtime identifiers gives two
packages, each with SBOMs whose subject is the package of its own identifier. This scenario is tested by
`SbomMarkMsbuild_Pack_RidSpecificTool_EmbedsIntoEachPackage`.

**SbomMarkMsbuild_Pack_GeneratePackageOnBuild_EmbedsSboms**: `dotnet build` with `GeneratePackageOnBuild` writes a
package with the SBOMs. This scenario is tested by `SbomMarkMsbuild_Pack_GeneratePackageOnBuild_EmbedsSboms`.

**SbomMarkMsbuild_Pack_NoBuild_EmbedsSboms**: `dotnet pack --no-build` after a build writes a package with the SBOMs.
This scenario is tested by `SbomMarkMsbuild_Pack_NoBuild_EmbedsSboms`.

**SbomMarkMsbuild_Pack_SymbolPackage_LeftUntouched**: With a `.snupkg`, the symbol package has no `_manifest/` entry and
the package has. This scenario is tested by `SbomMarkMsbuild_Pack_SymbolPackage_LeftUntouched`.

**SbomMarkMsbuild_Pack_NuspecPropertiesVersion_EmbedsIntoReportedFile**: The `NuspecFile` project, with the version in
`NuspecProperties`, gives `Custom.Package.7.8.9.nupkg` and no package named after the project; the SBOM subject is
`Custom.Package` 7.8.9. This scenario is tested by
`SbomMarkMsbuild_Pack_NuspecPropertiesVersion_EmbedsIntoReportedFile`.

**SbomMarkMsbuild_Pack_NuspecIdDiffersFromProjectNameOldNuGet_EmbedsIntoNuspecPackage**: A build file makes the pack
output items name the package after the project and its `PackageVersion`, as a NuGet that does not read the nuspec of a
`NuspecFile` project does; the pack still succeeds without SBM5001, and `Custom.Package.7.8.9.nupkg`, whose id and
version the targets read from the nuspec and its `NuspecProperties`, holds the SBOMs. This scenario is tested by
`SbomMarkMsbuild_Pack_NuspecIdDiffersFromProjectNameOldNuGet_EmbedsIntoNuspecPackage`.

**SbomMarkMsbuild_Pack_TreatWarningsAsErrors_AppliesToSbomMarkWarnings**: A project with unresolved licenses packs with
warnings; with `TreatWarningsAsErrors=true` the pack fails with `error SBM3004` and no warning with that code; the codes
in `WarningsNotAsErrors` stay warnings and the codes in `NoWarn` are not reported. This scenario is tested by
`SbomMarkMsbuild_Pack_TreatWarningsAsErrors_AppliesToSbomMarkWarnings`.

**SbomMarkMsbuild_Pack_TreatWarningsAsErrorsConformance_NotPromoted**: With `TreatWarningsAsErrors` and the generation
warnings of the sample exempted, the default profile reports `SBM7xxx` findings as warnings and the pack succeeds;
`WarningsAsErrors` naming one of them fails the pack with that code as an error. This scenario is tested by
`SbomMarkMsbuild_Pack_TreatWarningsAsErrorsConformance_NotPromoted`.

**SbomMarkMsbuild_Pack_TreatWarningsAsErrorsSbm5002_NoWarnAnyCaseExempts**: A project that still references
Microsoft.Sbom.Targets gets the warning SBM5002; with `TreatWarningsAsErrors` it is an error, and a `NoWarn` that names
the code in lower case, with white space and other codes around it, keeps it from being reported. This scenario is
tested by `SbomMarkMsbuild_Pack_TreatWarningsAsErrorsSbm5002_NoWarnAnyCaseExempts`.

**SbomMarkMsbuild_Pack_NoPackageProduced_ErrorSbm5001**: A build file deletes the package after NuGet wrote it; the pack
fails with `error SBM5001`. This scenario is tested by `SbomMarkMsbuild_Pack_NoPackageProduced_ErrorSbm5001`.

**SbomMarkMsbuild_Pack_SbomGenerationNames_Honored**: The `SbomGenerationPackage*` properties that equal the nuspec give
no SBM5003 or SBM5011 and the supplier property wins over the authors, without its prefix. This scenario is tested by
`SbomMarkMsbuild_Pack_SbomGenerationNames_Honored`.

**SbomMarkMsbuild_Pack_DeadSbomPackageNames_WarnsSbm5011**: The three dead properties each give one SBM5011 warning that
names the live property and says what holds for that property (the name and the version do not set the identity; the
supplier is still the fallback of `SbomMarkSupplier`), and the supplier is still honored. This scenario is tested by
`SbomMarkMsbuild_Pack_DeadSbomPackageNames_WarnsSbm5011`.

**SbomMarkMsbuild_Pack_LegacyVersionDiffers_WarnsNuspecWins**: A legacy version of 9.9.9 gives SBM5003 and the SBOM has
the nuspec version 1.0.0. This scenario is tested by `SbomMarkMsbuild_Pack_LegacyVersionDiffers_WarnsNuspecWins`.

**SbomMarkMsbuild_Pack_GenerateSbomFalse_NoManifest**: `GenerateSBOM=false` gives a package without manifest entries.
This scenario is tested by `SbomMarkMsbuild_Pack_GenerateSbomFalse_NoManifest`.

**SbomMarkMsbuild_Pack_Defaults_AuthorUrlFromProjectUrl**: With only a project URL, the SBOM creator and the subject's
manufacturer use it; with the author inputs, the creator has the given name, URL and email and the manufacturer has the
given URL. This scenario is tested by `SbomMarkMsbuild_Pack_Defaults_AuthorUrlFromProjectUrl`.

**SbomMarkMsbuild_Pack_UnresolvedLicense_WarningSbm3004InLog**: A package without a license gives `warning SBM3004` for
the project, and `-warnaserror:SBM3004` makes the pack fail with `error SBM3004`. This scenario is tested by
`SbomMarkMsbuild_Pack_UnresolvedLicense_WarningSbm3004InLog`.

**SbomMarkMsbuild_Pack_Twice_SecondRunSkipped**: A second pack with the same inputs skips the `SbomMarkGenerate` target
and leaves the package with the same bytes and time. This scenario is tested by
`SbomMarkMsbuild_Pack_Twice_SecondRunSkipped`.

**SbomMarkMsbuild_Pack_SourceDateEpochChanged_Regenerates**: A second pack with another `SOURCE_DATE_EPOCH` regenerates
the SBOM with the new time, and the manifest is embedded once. This scenario is tested by
`SbomMarkMsbuild_Pack_SourceDateEpochChanged_Regenerates`.

**SbomMarkMsbuild_Pack_RepackedFromScratch_IdenticalSbomBytes**: After all build outputs are deleted, a second pack with
the fixed time stamp embeds SBOMs with the same bytes. This scenario is tested by
`SbomMarkMsbuild_Pack_RepackedFromScratch_IdenticalSbomBytes`.

**SbomMarkMsbuild_Pack_ThenSignAndVerify_Succeeds**: The packed package is signed with a throwaway certificate; the
package has `.signature.p7s` and the SBOMs, and `dotnet nuget verify` reads the signature with no integrity error (the
untrusted self-signed root is the only error it may report). This scenario is tested by
`SbomMarkMsbuild_Pack_ThenSignAndVerify_Succeeds`.

**SbomMarkMsbuild_Pack_SignedPackage_ErrorSbm5007**: A pack that runs on the signed package fails with `error SBM5007`
and leaves the signed bytes. This scenario is tested by `SbomMarkMsbuild_Pack_SignedPackage_ErrorSbm5007`.

**SbomMarkMsbuild_Pack_GenerationFails_DeletesPackageUnlessKept**: A project without a license packed with
`TreatWarningsAsErrors` fails with `error SBM3004`, the log says that the package was deleted from the pack output, and
the output folder holds no package and no symbol package; the same pack with `SbomMarkKeepPackageOnError=true` fails
and keeps the package. This scenario is tested by `SbomMarkMsbuild_Pack_GenerationFails_DeletesPackageUnlessKept`
(decision D51).

**SbomMarkMsbuild_Pack_ConsumerNuspec_HasNoSbomMarkDependency**: The nuspec of the packed library does not mention
SbomMark. This scenario is tested by `SbomMarkMsbuild_Pack_ConsumerNuspec_HasNoSbomMarkDependency`.

**SbomMarkMsbuild_Package_NoticesCoverOwnSbomComponents**: The tool of the package generates the SBOMs and the notices
for a copy of the package itself; every shipped third-party component of the SBOM is named in the notices, none with its
version. This scenario is tested by `SbomMarkMsbuild_Package_NoticesCoverOwnSbomComponents`.

**SbomMarkMsbuild_Package_EmbeddedNotices_GeneratedFromPackageSbom**: The embedded notices equal what the `report`
command generates from the SBOM embedded in the same copy. This scenario is tested by
`SbomMarkMsbuild_Package_EmbeddedNotices_GeneratedFromPackageSbom`.

**SbomMarkMsbuild_Pack_ReportFileSet_WritesDependencyReport**: `SbomMarkReportFile` in a folder that does not exist gets
a level-2 report with LF line endings and no byte order mark. This scenario is tested by
`SbomMarkMsbuild_Pack_ReportFileSet_WritesDependencyReport`.

**SbomMarkMsbuild_Pack_ReportDefaults_DirectDependenciesOnly**: The default report lists the direct third-party
dependencies and neither the packages that Microsoft.Extensions.Logging brings nor the SbomMark package; with the two
options it lists both. This scenario is tested by `SbomMarkMsbuild_Pack_ReportDefaults_DirectDependenciesOnly`.

**SbomMarkMsbuild_Pack_NoticesFileSet_WritesNotices**: `SbomMarkNoticesFile` gets notices that name Newtonsoft.Json and
its license, without its version. This scenario is tested by `SbomMarkMsbuild_Pack_NoticesFileSet_WritesNotices`.

**SbomMarkMsbuild_Pack_EmbedNotices_PackageHasNotices**: With `SbomMarkEmbedNotices`, the package holds the notices
entry, byte-identical to the notices file of the same pack. This scenario is tested by
`SbomMarkMsbuild_Pack_EmbedNotices_PackageHasNotices`.

**SbomMarkMsbuild_Pack_EmbedNoticesOff_PackageHasNoNotices**: Without it, the package has no notices entry. This
scenario is tested by `SbomMarkMsbuild_Pack_EmbedNoticesOff_PackageHasNoNotices`.

**SbomMarkMsbuild_Pack_EmbedNoticesWithExceptionLicense_NoticesCarryTheExceptionText**: A decoration declares a
component contained by the package under `Apache-2.0 WITH LLVM-exception` (GitHub issue #98); with
`SbomMarkEmbedNotices` and `SbomMarkNoticesFile`, the notices file and the embedded entry are the same text, with the
subsections `### Apache-2.0` and `### LLVM-exception`, the text of the exception and `Used by: Pandoc.`. This scenario
is tested by the test of the same name.

**SbomMarkMsbuild_Pack_Default_SbomHoldsBuildDependencies**: By default the SBOM has the SbomMark package as a component
with the scope `excluded`. This scenario is tested by `SbomMarkMsbuild_Pack_Default_SbomHoldsBuildDependencies`.

**SbomMarkMsbuild_Pack_IncludeBuildDependenciesFalse_SbomOmitsThem**: With `SbomMarkIncludeBuildDependencies=false`, the
component is in neither SBOM. This scenario is tested by
`SbomMarkMsbuild_Pack_IncludeBuildDependenciesFalse_SbomOmitsThem`.

**SbomMarkMsbuild_Pack_DetectorsStandard_ProvenanceWithDefaultAndNamed** and
**SbomMarkMsbuild_Pack_DetectorsUnknown_FailsWithDetectorCode**: A pack with the default and with
`SbomMarkDetectors=project-assets` embeds an SBOM whose dependencies record `sbommark:detector`; a pack with
`SbomMarkDetectors=vendor-list` fails with SBM3024. These scenarios are tested by the two tests of the same names.

**SbomMarkMsbuild_Pack_ToolShaped_BundledProjectsAreRecordedByKind**: The tool SBOM has `Sample.Core` under the generic
purl `pkg:generic/Sample.Core@2.0.0`, with its binary; `Sample.Lib` under `pkg:nuget/Sample.Lib@2.0.0`; and
Newtonsoft.Json. This scenario is tested by `SbomMarkMsbuild_Pack_ToolShaped_BundledProjectsAreRecordedByKind`.

**SbomMarkMsbuild_Pack_BundledLibrary_StatesCompletenessAndCarriesHashes**: A real pack of the task package that bundles
a tool and a library that are both published in the release: the CycloneDX component of the library has the SHA-1,
SHA-256 and SHA-512 of the `.dll` that the package holds, the properties `sbommark:completenessSource=build` and
`sbommark:hashSource=payload` and the file name of the assembly, the compositions say complete for its dependencies and
assemblies, the SPDX package has the same SHA-512 checksum, a third-party package has no such property, and the build
output has no SBM7206 or SBM7208 that names the library. This scenario is tested by
`SbomMarkMsbuild_Pack_BundledLibrary_StatesCompletenessAndCarriesHashes` (decision D67).

**SbomMarkMsbuild_Pack_ToolShaped_EveryShippedDllMapsToAComponent**: Every dll of the tool package is a file of the
SBOM, the dlls of the two projects and of Newtonsoft.Json are under their own components, and generation reported no
unattributed binary (SBM3016). This scenario is tested by
`SbomMarkMsbuild_Pack_ToolShaped_EveryShippedDllMapsToAComponent`.

**SbomMarkMsbuild_Pack_ToolShaped_CustomAssemblyNames_NoUnattributedBinaries**: The tool and the internal library are
packed with a custom `AssemblyName` each (`Sample.Cli` and `Sample.Engine`), so that the binaries are named after
neither the package id nor the project; the package holds both binaries and generation reported no unattributed binary
(SBM3016). This scenario is tested by `SbomMarkMsbuild_Pack_ToolShaped_CustomAssemblyNames_NoUnattributedBinaries`.

**SbomMarkMsbuild_Pack_ToolShaped_SiblingSbomsShareIdentities**: The purl and bom-ref of `Sample.Lib` are the same in
its own SBOM and in the tool SBOM, and so are those of Newtonsoft.Json. This scenario is tested by
`SbomMarkMsbuild_Pack_ToolShaped_SiblingSbomsShareIdentities`.

**SbomMarkMsbuild_Pack_ToolShaped_PayloadIsThatOfThePack**: The tool package has the tool settings and the tool assembly
that the SDK packs. This scenario is tested by `SbomMarkMsbuild_Pack_ToolShaped_PayloadIsThatOfThePack`.

**SbomMarkMsbuild_Pack_ToolShaped_BundledPublishedSiblingCarriesItsOwnLicense**: The published library of the
tool-shaped fixture declares `Apache-2.0` in its project while the tool declares `MIT`. The tool SBOM states
`Apache-2.0` for the bundled library, as the library's own SBOM does for its subject, the internal library keeps `MIT`,
and no SBM3004 is reported. This scenario is tested by the test of the same name (decision D68).

**SbomMarkMsbuild_Pack_SiblingLicenses_EachSiblingCarriesItsOwnLicense**: The `SiblingLicenses` fixture packs a library
(`MIT`) that references two packable projects of its build, which do not use SbomMark: one declares `Apache-2.0` and one
declares a license file that it packs at the root of its package. The SBOM of the library lists the first under
`pkg:nuget/Sample.Shared@2.0.0` with `Apache-2.0` and the second with a `LicenseRef-sbommark-Sample.Data-` whose text is
the content of the file, neither with `MIT`, and reports no SBM3004. This scenario is tested by the test of the same
name.

**SbomMarkMsbuild_Pack_SiblingLicenseChanged_SbomRegenerated**: After a first pack, a global property changes the
expression of one sibling and the pack runs again, and then the text of the license file of the other sibling is changed
and the pack runs again: each change regenerates the SBOM, which then holds the new expression (`BSD-3-Clause`, no
`Apache-2.0`) and the new text. This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_LicenseFilePathWithSemicolon_SiblingCarriesItsLicense**: The license file of the sibling that
declares one is moved into a folder named `legal;terms` (a semicolon is legal in a file name and is the separator of an
MSBuild list) and packed from there. The SBOM of the library still holds the text of that file for the sibling, and no
SBM3004 or SBM3015 is reported: the probe does not split the path. This scenario is tested by the test of the same
name.

**SbomMarkMsbuild_Pack_SiblingConcludedByOwnDecoration_ProjectReference_CarriesAndExpression**: The siblings of the
`SiblingLicenses` fixture conclude their own licenses in their own decorations when the test sets `SampleDecorated`
(`Apache-2.0 AND BSD-3-Clause` with a variable of the project file, and `MIT AND CC-BY-4.0` for the sibling with the
license file with a variable item and a variable file). The CycloneDX SBOM of the library lists the concluded licenses
of both next to their declared ones with the property `sbommark:concludedSource=sibling-decoration`, the library has
none, the SPDX package of the sibling states `MIT AND CC-BY-4.0` and the comment line, and the BSI profile reports
`SBM7207` for the sibling with the license file only in the run without the decorations. This scenario is tested by the
test of the same name (decision D68, 0.1.6).

**SbomMarkMsbuild_Pack_SiblingDecorationChanged_SbomRegenerated**: The decoration of one sibling is kept in a folder
named `legal;terms`, so the probe must not split the encoded path. After a first pack, a changed decoration regenerates
the SBOM with the new conclusion (`Apache-2.0 AND Zlib`), and a changed variable file of the other sibling regenerates
it again (`MIT AND CC0-1.0`). This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_SiblingConcludedByOwnDecoration_ConsumerOverrideWins**: A decoration of the library that
concludes one sibling replaces the carried conclusion (`ISC`, no marker), and the other sibling keeps its own. This
scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_SamePackageSibling_ListedAsPublished_CarriesConcludedLicenseOfItsSbom**: Three libraries are
packed into a local feed, `Contoso.Widgets` with a decoration that concludes `MIT AND Apache-2.0`, and the consumer
restores them. With `SbomMarkPublishedProjects=Contoso.Widgets` the SBOM of the consumer carries that conclusion for the
library with the property `sbommark:concludedSource=embedded-sbom` in both formats and nothing for its dependency;
without the list the concluded license is not copied; with a decoration of the consumer that concludes the library it is
`ISC` without the property. This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_BundledToolWithEvidence_ToolLibraryAndPackagesAreComponents**: The SBOM of `Sample.BundlingTask`
has `Sample.BundledTool` under `pkg:nuget/Sample.BundledTool@2.0.0` and `Sample.BundledLib` under
`pkg:nuget/Sample.BundledLib@2.0.0` (the version of the pack, although the restore said `0.0.0`), each with its binary
under `tools/net10.0`; Newtonsoft.Json under its purl with the MIT license and its binary;
Microsoft.Extensions.Logging.Abstractions with its binary; no file of `tools/` stays with the subject; and the output
has no SBM3016. This scenario is tested by
`SbomMarkMsbuild_Pack_BundledToolWithEvidence_ToolLibraryAndPackagesAreComponents`.

**SbomMarkMsbuild_Pack_BundledToolWithEvidence_RelationshipsFollowTheRestoreGraph**: The tool depends on the library and
on Microsoft.Extensions.Logging.Abstractions, and the library on Newtonsoft.Json. This scenario is tested by
`SbomMarkMsbuild_Pack_BundledToolWithEvidence_RelationshipsFollowTheRestoreGraph`.

**SbomMarkMsbuild_Pack_BundledToolFromOtherWorkingDirectory_FindsRelativeAssetsFile**: With the process started in the
parent folder of the project and the project path relative to it, the relative `Include` of the bundled assets item is
found (the task passes full paths), the tool is a component and the output has no SBM3001. This scenario is tested by
`SbomMarkMsbuild_Pack_BundledToolFromOtherWorkingDirectory_FindsRelativeAssetsFile`.

**SbomMarkMsbuild_Pack_BundledToolWithoutEvidence_ReportsUnattributedBinaries**: Without the bundled assets file the
pack reports SBM3016 and the SBOM has no Newtonsoft.Json component, which is what the evidence is for. This scenario is
tested by `SbomMarkMsbuild_Pack_BundledToolWithoutEvidence_ReportsUnattributedBinaries`.

**SbomMarkMsbuild_Pack_TaskHost_SbomsAreTheSameAsInProcess**: A pack with `SbomMarkTaskHost=true` succeeds and gives the
bundled tool and Newtonsoft.Json their purls, so the extra assets item and its metadata reach the task in the task host
process. This scenario is tested by `SbomMarkMsbuild_Pack_TaskHost_SbomsAreTheSameAsInProcess`.

**SbomMarkMsbuild_Pack_TaskHostWithNodeReuse_NextBuildReplacesTaskAssembly**: A parallel solution pack with MSBuild node
reuse on loads the task assembly from a copy in the workspace (`SbomMarkTaskAssembly`) with `SbomMarkTaskHost=true`; the
copy is then replaced, which does not fail, and a second pack with a changed supplier regenerates the SBOMs (the first
has the first supplier and the second only the second one). That a kept node locks the assembly without the task host
depends on the operating system and is not asserted. The nodes that the run leaves end by themselves when idle. This
scenario is tested by `SbomMarkMsbuild_Pack_TaskHostWithNodeReuse_NextBuildReplacesTaskAssembly`.

**SbomMarkMsbuild_Pack_SolutionInParallel_CompletesWithEveryPackageEmbedded**: The tool-shaped fixture, packed as a
solution with four build nodes within the time limit of the harness (ten minutes, after which the run is ended and
fails), gives the library and the tool their packages with both SBOMs, the tool records the library by its package
identity, the internal library has no package, and no SBM3016 is reported. Two builds of one checkout at the same time
are not part of the contract (decision D62). This scenario is tested by
`SbomMarkMsbuild_Pack_SolutionInParallel_CompletesWithEveryPackageEmbedded`.

**SbomMarkMsbuild_Pack_SupplierWithSpecialFirstCharacter_ReachesToolWhole**: A supplier that starts with `#`, with `@`
or with `@@`, and an author that starts with `#`, are not lines of the settings file; the real tool reads them and the
SBOM holds them as given. This scenario is tested by
`SbomMarkMsbuild_Pack_SupplierWithSpecialFirstCharacter_ReachesToolWhole`.

**SbomMarkMsbuild_Pack_UnicodeAndSpacePath_WritesEveryOutput**: The `Direct` fixture in a workspace below
`build space/Δ checkout`, with a sidecar folder, a report and a notices file whose names hold a blank and a Greek
letter, gets its SBOMs in the package, byte-identical sidecars and both documents; the settings file is in the
intermediate folder. This scenario is tested by `SbomMarkMsbuild_Pack_UnicodeAndSpacePath_WritesEveryOutput`.

**SbomMarkMsbuild_Pack_OrdinaryPackageReference_ExtensionFlowsAsDependency**: A hand-written reference without
`PrivateAssets` makes the extension a dependency in the nuspec of the packed project. This scenario is tested by
`SbomMarkMsbuild_Pack_OrdinaryPackageReference_ExtensionFlowsAsDependency`.

**SbomMarkMsbuild_Pack_PrivateAssetsReference_ExtensionDoesNotFlow**: A reference with `PrivateAssets="all"` leaves the
extension out of the nuspec. This scenario is tested by
`SbomMarkMsbuild_Pack_PrivateAssetsReference_ExtensionDoesNotFlow`.

**SbomMarkMsbuild_AddPackage_WritesPrivateAssets_ExtensionDoesNotFlow**: `dotnet add package` writes the reference with
`PrivateAssets` set to `all`, and the project then packs without the extension as a dependency. This scenario is tested
by `SbomMarkMsbuild_AddPackage_WritesPrivateAssets_ExtensionDoesNotFlow`.

**SbomMarkMsbuild_Package_Layout (self-hosting)**: The package layout check (FileAssert, after the three packages were
packed with the self-hosted hook) requires the CycloneDX and the SPDX manifest in each package. The build also runs
`sbommark verify`, `sbommark check --profile ntia-2021` and `sbommark check --profile bsi-tr-03183-2 --fail-on error` on
each package with the tool of the same build. This scenario is tested by `SbomMarkMsbuild_Package_Layout`,
`SbomMarkCore_Package_Layout` and `SbomMarkTool_Package_Layout`.

**SbomMarkMsbuild_Pack_FormatsProperty_EmbedsOnlyTheNamedFormat**: `SbomMarkFormats=SPDX` embeds only the SPDX SBOM.
This scenario is tested by `SbomMarkMsbuild_Pack_FormatsProperty_EmbedsOnlyTheNamedFormat`.

**SbomMarkMsbuild_Pack_SidecarDirectory_HoldsByteCopiesOfEmbeddedSboms**: The sidecar folder holds both SBOMs,
byte-identical to the embedded ones. This scenario is tested by
`SbomMarkMsbuild_Pack_SidecarDirectory_HoldsByteCopiesOfEmbeddedSboms`.

**SbomMarkMsbuild_Pack_OutputNameProperty_NamesSidecarFiles**: A pack with `SbomMarkSidecarDirectory` and
`SbomMarkOutputName={subject}_{version}.{format}` writes `SampleLib_1.0.0.cdx.json` and `SampleLib_1.0.0.spdx.json`; a
second pack with `bom-{version}.{format}` changes the settings file, regenerates the SBOMs, and adds
`bom-1.0.0.cdx.json` and `bom-1.0.0.spdx.json`, which are byte-identical to the
embedded SBOMs; a third pack with `sub/{subject}.{format}` fails with the message of the tool (`has a path separator`)
and, as any failed pack does, deletes the package. This scenario is tested by
`SbomMarkMsbuild_Pack_OutputNameProperty_NamesSidecarFiles` (decision D79).

**SbomMarkMsbuild_Pack_OutputNameSidecarDeleted_RegeneratesIt**: A pack with `SbomMarkSidecarDirectory` and
`SbomMarkOutputName={subject}_{version}.{format}` is followed by a pack with nothing changed, which skips the target
`SbomMarkGenerate` (the files that the tool reported are its outputs). After `SampleLib_1.0.0.cdx.json` is deleted, the
next pack does not skip the target and writes the file again, byte-identical to the first one (the timestamp is fixed),
next to the other sidecar. This scenario is tested by `SbomMarkMsbuild_Pack_OutputNameSidecarDeleted_RegeneratesIt`
(decision D79).

**SbomMarkMsbuild_Pack_ConformanceVerboseProperty_KeepsWarningsByDefaultAndQuietsOnRequest**: A pack at normal verbosity
has the `warning SBM72xx` lines of the findings and the summary line `Conformance bsi-tr-03183-2: `; a pack with
`SbomMarkConformanceVerbose=false` has the summary line with its counts and no `warning SBM7xxx` line, and both succeed.
This scenario is tested by `SbomMarkMsbuild_Pack_ConformanceVerboseProperty_KeepsWarningsByDefaultAndQuietsOnRequest`
(decision D80).

**SbomMarkMsbuild_Pack_ConformanceReportFileProperty_WritesReportAndRegeneratesWhenMissing**: A pack with
`SbomMarkConformanceReportFile=reports/conformance.json` writes the report in the folder of the project, which names
`sbommark-conformance-report/1` and the profile `bsi-tr-03183-2`; after the file is deleted, a pack with unchanged
inputs writes it again with the same content, because the file is an output of the target. This scenario is tested by
`SbomMarkMsbuild_Pack_ConformanceReportFileProperty_WritesReportAndRegeneratesWhenMissing`.

**SbomMarkMsbuild_Pack_ConformanceFailOnProperty_FailsOnlyWhenAsked**: A pack with no gate and one with
`SbomMarkConformanceFailOn=error` succeed with the warnings of the sample; a pack with
`SbomMarkConformanceFailOn=warning` fails with `error SBM7311` after it wrote the report, which says `"failed": true`.
This scenario is tested by `SbomMarkMsbuild_Pack_ConformanceFailOnProperty_FailsOnlyWhenAsked`.

**SbomMarkMsbuild_Pack_DecorationFileSet_AddsDeclaredComponent**: The decoration file, given relative to the project
with the variable property, adds the Pandoc component with the version of the variable. This scenario is tested by
`SbomMarkMsbuild_Pack_DecorationFileSet_AddsDeclaredComponent`.

**SbomMarkMsbuild_Pack_DecorationVariableItem_ReplacesVariable**: A `SbomMarkDecorationVariable` item replaces the
default of the file. This scenario is tested by `SbomMarkMsbuild_Pack_DecorationVariableItem_ReplacesVariable`.

**SbomMarkMsbuild_Pack_DecorationChanged_Regenerates**: A changed decoration file and a changed variable each give new
SBOMs for the same package. This scenario is tested by `SbomMarkMsbuild_Pack_DecorationChanged_Regenerates`.

**SbomMarkMsbuild_Pack_InvalidDecoration_FailsWithDecorationCode**: A decoration file without the schema line fails the
pack with an `SBM40xx` error, and no package is left in the output folder (decision D51). This scenario is tested by
`SbomMarkMsbuild_Pack_InvalidDecoration_FailsWithDecorationCode`.

**SbomMarkMsbuild_Pack_EmbeddedDataDecoration_SucceedsUnderTreatWarningsAsErrors**: The `EmbeddedData` fixture is the
neutral `Contoso.Lexicon` library, which compiles two data files into its assembly as embedded resources; its decoration
file adds the two files as `data` components that the subject contains, with comments, and an upstream word list that
both derive from. The pack with `TreatWarningsAsErrors` succeeds (it failed with SBM2018 for the data kind and SBM2002
for the comment before decision D59), the output has neither code, CycloneDX has the type `data` for the three
components, the subject carries the relationship comments and the lexicon the `sbommark:derivedFrom` property, and SPDX
has the purpose `OTHER`, the kind line, a `DESCENDANT_OF` relationship with its comment and the `CONTAINS` comments.
This scenario is tested by `SbomMarkMsbuild_Pack_EmbeddedDataDecoration_SucceedsUnderTreatWarningsAsErrors`.

**SbomMarkMsbuild_Pack_EmbeddedDataBsi_ExemptUnlessFileNameStated**: The same sample is packed with its decoration and
with a copy in which the lexicon states `filename: lexicon.bin`; with the first the BSI findings SBM7205, SBM7208 and
SBM7209 do not name the embedded data or its source, and with the second SBM7208 and SBM7209 name the lexicon, which now
claims a file, and SBM7205 does not. This scenario is tested by
`SbomMarkMsbuild_Pack_EmbeddedDataBsi_ExemptUnlessFileNameStated`.

**SbomMarkMsbuild_Pack_ConformanceDefault_WarnsOncePerRule**: By default the pack succeeds with BSI `SBM72xx` warnings,
one message per rule. This scenario is tested by `SbomMarkMsbuild_Pack_ConformanceDefault_WarnsOncePerRule`.

**SbomMarkMsbuild_Pack_ConformanceNone_NoWarnings**: `SbomMarkConformance=none` gives no conformance warning and the
SBOMs are embedded. This scenario is tested by `SbomMarkMsbuild_Pack_ConformanceNone_NoWarnings`.

**SbomMarkMsbuild_Pack_ConformanceProfileChosen_OnlyThatProfile**: With `ntia-2021` no BSI warning is given. This
scenario is tested by `SbomMarkMsbuild_Pack_ConformanceProfileChosen_OnlyThatProfile`.

**SbomMarkMsbuild_Pack_ConformanceUnknownProfile_Fails**: An unknown profile fails the pack with SBM7306. This scenario
is tested by `SbomMarkMsbuild_Pack_ConformanceUnknownProfile_Fails`.

**SbomMarkMsbuild_Pack_BuildOnlyPackage_ConformanceSkipsItByDefault**: The `Direct` fixture, whose build-only package is
the SbomMark MSBuild package itself (a `PrivateAssets` reference), is packed at normal verbosity; no conformance
warning names the package, one `info SBM7307:` line does, and the embedded CycloneDX SBOM still lists it with
`scope: excluded`. This scenario is tested by `SbomMarkMsbuild_Pack_BuildOnlyPackage_ConformanceSkipsItByDefault`.

**SbomMarkMsbuild_Pack_ConformanceIncludeExcluded_FindingsNameBuildOnlyPackage**: The same pack with
`-p:SbomMarkConformanceIncludeExcluded=true` has a conformance warning that names the package and no SBM7307. This
scenario is tested by `SbomMarkMsbuild_Pack_ConformanceIncludeExcluded_FindingsNameBuildOnlyPackage`.

**SbomMarkMsbuild_Pack_UpstreamConformanceProperty_DefaultWarnAndReachesTheTool**: The `Direct` fixture is packed with
`-p:SbomMarkUpstreamConformance=ignore` (a valid value, the pack succeeds; the default is `warn`) and with
`-p:SbomMarkUpstreamConformance=maybe`, which reaches the tool as `--upstream-conformance` and fails the pack with the
tool's message that the value must be warn, error or ignore (decision D69). This scenario is tested by
`SbomMarkMsbuild_Pack_UpstreamConformanceProperty_DefaultWarnAndReachesTheTool`.

**SbomMarkMsbuild_Pack_CodelessNuspecProject_OmitsImplicitFrameworkPackages**: The `NativeTool` fixture (a
`netstandard2.0` project with a `NuspecFile` and no source file, without `DisableImplicitFrameworkReferences` or
`GenerateAssemblyInfo`) is really packed with the packed extension. Its embedded CycloneDX has neither
`NETStandard.Library` nor `Microsoft.NETCore.Platforms`, still has the SbomMark package that the project references
itself, and the pack output has neither CS2008 nor CS8021. This scenario is tested by the test of the same name
(decision D75).

**SbomMarkMsbuild_Pack_NuspecProjectWithSource_KeepsImplicitPackages**: The same project with one source file keeps both
implicit packages, so the SBOM of an existing project does not change. This scenario is tested by the test of the same
name.

**SbomMarkMsbuild_Pack_NuspecProjectWithSourceAndEmptyIntermediatePath_KeepsImplicitPackages**: The same project with
one source file (compiled explicitly, because the SDK's default items cannot be evaluated with an empty path) is packed
with `BaseIntermediateOutputPath` set to an empty value on the command line. An empty path is not excluded from the
source files (it would exclude every file), so the project still counts as one with code and its SBOM keeps both
implicit packages. An empty `IntermediateOutputPath` cannot be tested, because the SDK itself fails the build with it
before the pack reaches the SbomMark target. This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_ExcludeImplicitPackagesProperty_OverridesTheDetection**:
`-p:SbomMarkExcludeImplicitPackages=false` keeps the implicit packages of the project without source, and `true` leaves
them out of the project with source. This scenario is tested by the test of the same name (a theory).

**SbomMarkMsbuild_Pack_ExcludePackageItem_LeavesNamedPackagesOut**: A `Directory.Build.props` with
`SbomMarkExcludePackage` items for both implicit packages and for a name that no package has leaves the two out of the
SBOM of the project with source, ignores the other name, and keeps the SbomMark package. This scenario is tested by the
test of the same name.

**SbomMarkMsbuild_Pack_MultiTargetNuspecProject_DetectsCodeInTheOuterBuild**: The fixture with
`TargetFrameworks=netstandard2.0;net10.0`, which packs in the outer build where no `Compile` item exists, leaves the
implicit packages out without source files and keeps them with one, because the pack target asks the inner projects.
This scenario is tested by the test of the same name (a theory). The package tests run against the packed extension
(`build.ps1` packs it into `test/packages` first); a run that skips them is no evidence.

**SbomMarkMsbuild_Pack_NuspecDotnetTool_SubjectIsApplicationWithoutProperty**: The `NativeTool` fixture, whose nuspec
declares the package type `DotnetTool` and whose project sets no `SbomMarkSubjectKind`, is really packed with the packed
extension and `-p:SbomMarkConformance=ntia-2021`. The subject is CycloneDX type `application` and SPDX
`primaryPackagePurpose` `APPLICATION`, the settings file has no `--kind` line, the subject records no `DotnetTool`
property, and the pack output has no SBM70xx finding. This scenario is tested by the test of the same name (decision
D76).

**SbomMarkMsbuild_Pack_NuspecDotnetToolWithExplicitKind_ExplicitWins**: The same pack with
`-p:SbomMarkSubjectKind=library` gives CycloneDX `library` and SPDX `LIBRARY`. This scenario is tested by the test of
the same name.

**SbomMarkMsbuild_Pack_NuspecWithoutDotnetTool_SubjectStaysLibrary**: The same project with another package type in the
nuspec gives `library` and `LIBRARY`. This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_KindOfOrdinaryProjects_Unchanged**: The `Direct` fixture (a library) is packed and the subject is
`library` with no `--kind` in the settings file, so its SBOM does not change; the `Tool` fixture (`PackAsTool`) is an
`application` and its settings file still names the kind. This scenario is tested by the test of the same name (a
theory).

**SbomMarkMsbuild_Pack_DecorationHashFile_MatchesCiHashes**: The `NativeTool` fixture, whose decoration
`native.decoration.yaml` declares the bundled native component with `hashes.sha512-file: downloads/...`, is really
packed with the packed extension and `-p:SbomMarkConformance=ntia-2021`, after the test replaced the download by a
200,000-byte binary file next to the project (outside the files of the nuspec). The embedded CycloneDX component and the
SPDX package carry the SHA-256 and the SHA-512 that the .NET hash functions give for that file, no more hashes, the
package has no entry for the download, the file is still there, and the pack output has no SBM3016 (the native binary
is accounted for by the decoration), no SBM4011 and no SBM70xx finding. This scenario is tested by the test of the same
name (decision D76).

**SbomMarkMsbuild_Pack_DecorationHashFileMissing_FailsWithSbm4011**: The same pack with the download deleted fails and
the output has SBM4011 and the name of the file. This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_NativeToolWithHashFile_VerifyPasses**: The same project is packed and the tool that the packed
extension carries (`tools/net10.0/DemaConsulting.SbomMark.Tool.dll` in the package cache of the run) runs `verify` on
the package: it exits 0, and the pack output has no SBM3016. This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_EmptyDecorationVariable_UsesYamlDefault**: The project passes `channel=$(NativeChannel)` in
`SbomMarkDecorationVariables` and never sets `NativeChannel`. The embedded description of the native component has the
default `stable` of the `variables:` section; with `-p:NativeChannel=beta` it has `beta`. This scenario is tested by the
test of the same name (a theory; decision D76).

**SbomMarkMsbuild_Pack_EmptyDecorationVariableItem_PassesEmptyValue**: An `SbomMarkDecorationVariable` item named
`channel` with an empty `Value` gives the description with the empty value instead of the default. This scenario is
tested by the test of the same name.

**SbomMarkMsbuild_Pack_NativeToolTextFiles_LicenseTextAndCopyrightFromTheShippedFiles**: The `NativeTool` fixture ships
`docs/COPYING.rtf`, `docs/COPYING.txt` and `docs/COPYRIGHT.txt` (synthetic texts with the control words of the real
Pandoc `COPYING.rtf`), and its decoration declares the native component with `license-text-file: docs/${license-file}`,
`copyright-file: docs/COPYRIGHT.txt` and `copyright-pattern: "^Copyright"`; the project passes the variable from an
MSBuild property that is not set (the default is the RTF) or is `COPYING.txt`. The project is really packed with the
packed extension, `-p:SbomMarkEmbedNotices=true` and `-p:SbomMarkConformance=ntia-2021`. The embedded CycloneDX
component has the first copyright line of the file (not the second), the GPL license object has the text of the file
without RTF control words (the typographic characters of the RTF, the plain ones of the text file), SPDX has an entry
named `LicenseRef-sbommark-text-GPL-2.0-or-later-` and 12 hex digits with the same text, which the package of the native
component names in its comment, and the copyright in the package, the embedded notices
have the text and the copyright and no link in place of the text, and the pack output has no SBM70xx finding and no
SBM4012. This scenario is tested by the test of the same name (a theory; decisions D77 and D84).

**SbomMarkMsbuild_Pack_NativeToolAcceptance_VerifyNtiaAndNoticesWithoutWorkarounds**: The fixture project is checked
to set none of `DisableImplicitFrameworkReferences`, `GenerateAssemblyInfo` and `SbomMarkSubjectKind` (as properties,
not in comments) and is packed. The tool that the packed extension carries runs `verify` (exit 0), `check --profile
ntia-2021` (exit 0, which needs no finding at all, and no SBM70xx in the output) and `report --notices` on the package,
whose output has the license text of the RTF file and the copyright of the shipped file and no link in place of the
text. This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_LicenseTextFileMissingFromThePackage_FailsWithSbm4012**: The nuspec of the fixture no longer
ships `COPYING.rtf`, which the decoration names. The pack fails, the output has SBM4012 and the path `docs/COPYING.rtf`,
and no package is produced. This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_ConcludeItem_ConcludesLicenseWithReviewProvenance**: The `Direct` fixture gets an
`SbomMarkConclude` item for the SbomMark package (the one component of its graph) through a `Directory.Build.props`,
with the license `Apache-2.0` and a reason with `;`, `&` and `%`, once without and once with the resolved version. The
embedded CycloneDX component has a concluded license object with the provenance review and the reason property, the SPDX
package has `licenseConcluded` `Apache-2.0` and the reason in its license comments, and there is no SBM3046 or SBM3047.
This scenario is tested by the test of the same name (a theory; decision D54).

**SbomMarkMsbuild_Pack_ConcludeItemStaleOrUnused_WarnsAndDoesNotApply** and
**SbomMarkMsbuild_Pack_ConcludeItemStaleWithTreatWarningsAsErrors_Fails**: An item for the version `9.9.9` is the
warning SBM3046 and an item for an unknown package the warning SBM3047, the pack succeeds and the SBOM holds no
conclusion; with `-p:TreatWarningsAsErrors=true` the stale item fails the pack. These scenarios are tested by the tests
of the same names.

**SbomMarkMsbuild_Pack_ConcludeItemInvalid_FailsWithSbm3048**: A theory over an item with a license that is not an SPDX
expression, a `LicenseRef-`, no reason, no license, and the same id twice in another letter case: each fails the pack
with `error SBM3048:` and the problem, and leaves no package in the output folder. This scenario is tested by the test
of the same name.

**SbomMarkMsbuild_Pack_ConcludeItemRangeAndDeclared_AppliedAndRecordedInBothFormats**: The `Direct` fixture gets an item
for the SbomMark package with the version range of the major version of the packed package (`[N.0.0-0, N+1.0.0-0)`), the
declared license `mit` (the package declares MIT) and the license `Apache-2.0`. The embedded CycloneDX component has the
concluded license with the provenance review, the reason and the property `sbommark:licenseReviewedDeclared` `MIT`; the
SPDX package has `licenseConcluded` `Apache-2.0` and the comment line `sbommark:licenseReviewedDeclared=MIT`; the log
has none of SBM3046 to SBM3049. This scenario is tested by the test of the same name (decision D55).

**SbomMarkMsbuild_Pack_ConcludeItemDeclaredMismatch_WarnsSbm3049AndDoesNotApply**: The same item with the declared
license `Apache-2.0` is the warning `SBM3049` that says "declared license changed since review: was Apache-2.0, now
MIT", the pack succeeds and the SBOM holds no conclusion and no reviewed declared property; with
`-p:TreatWarningsAsErrors=true` the pack fails with SBM3049 (decision D49). This scenario is tested by the test of the
same name.

**SbomMarkMsbuild_Pack_StaleReviewsWithWarningsNotAsErrors_StayWarnings**: A stale exact version and a range whose
declared license changed, with `TreatWarningsAsErrors` set and `WarningsNotAsErrors` naming `SBM3046;SBM3049` as the
user guide recommends, give the warnings `SBM3046` and `SBM3049` and a successful pack. This scenario is tested by the
test of the same name.

**SbomMarkMsbuild_Pack_ConcludeItemAndExpression_LicenseObjectsAndNoSbm2003UnderTreatWarningsAsErrors**: An item that
concludes `MIT AND BSD-3-Clause` for the package that declares `MIT`, with `TreatWarningsAsErrors` set and no
suppression of `SBM2003`, gives a successful pack without `SBM2003`. The embedded CycloneDX SBOM has three license
objects (`declared:MIT`, `concluded:MIT`, `concluded:BSD-3-Clause`, the concluded ones with the provenance `review`)
and no `expression`; the SPDX SBOM has `licenseConcluded` `MIT AND BSD-3-Clause` and `licenseDeclared` `MIT`. This
scenario is tested by the test of the same name (decision D56).

**SbomMarkMsbuild_Pack_ConcludeItem_MultiTargetProject_Applied**: The `MultiTarget` fixture (`netstandard2.0` and
`net10.0`, packed in the outer build) with the same kind of item has the conclusion and the reason in its embedded
CycloneDX SBOM. This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_ConcludeItemChanged_Regenerates**,
**SbomMarkMsbuild_Pack_ConcludeItemAndDecoration_DecorationWins** and
**SbomMarkMsbuild_Pack_ConcludeItemAndConcludeFromDeclared_ItemWins**: Changing the license and the reason of the item
and packing again changes the SBOM (the settings file is the incremental input); a decoration that states a concluded
license replaces the conclusion and removes the reason; the item outranks `SbomMarkConcludeFromDeclared=true`. These
scenarios are tested by the tests of the same names. **SbomMarkMsbuild_BuildWixProject_SidecarHashesMatchAdminInstall**:
Windows only. The `Wix` project, an installer for a payload of a deps file, a package, a runtime pack and loose files,
is built with a fixed timestamp. The test makes its own administrative image of the MSI and hashes every extracted file
except the copy of the MSI. The CycloneDX and SPDX sidecars next to the MSI list exactly those files with exactly those
SHA-256 hashes, say that the hashes are those of the installed bytes, and have the package and the runtime pack as
components. This scenario is tested by `SbomMarkMsbuild_BuildWixProject_SidecarHashesMatchAdminInstall`.

**SbomMarkMsbuild_BuildWixProject_InstallSboms_InstallerCarriesPayloadSboms**: Windows only. With
`SbomMarkMsiInstallSboms`, the administrative image holds both SBOMs of the payload in `_manifest`; the hashes in the
installed SBOM are those of the installed payload files, the document says that the payload is bound into the installer,
and the sidecar next to the MSI lists the installed SBOM files too. This scenario is tested by
`SbomMarkMsbuild_BuildWixProject_InstallSboms_InstallerCarriesPayloadSboms`.

**SbomMarkMsbuild_BuildWixProject_ExternalCabinet_SidecarListsOnlyInstalledFiles**: Windows only. The same installer
with an external cabinet (`EmbedCab="no"`, which leaves `cab1.cab` next to the MSI) gets sidecars that list exactly the
seven installed files of an independent administrative image and no cabinet. This scenario is tested by
`SbomMarkMsbuild_BuildWixProject_ExternalCabinet_SidecarListsOnlyInstalledFiles`.

**SbomMarkMsbuild_BuildWixProject_NoVersionOrDisabled_FailsOrWritesNothing**: Windows only. A project without a subject
version fails with SBM5013; with `SbomMarkEnabled` set to `false` the MSI is built and no SBOM is written. This scenario
is tested by `SbomMarkMsbuild_BuildWixProject_NoVersionOrDisabled_FailsOrWritesNothing`.

**SbomMarkMsbuild_Pack_NoProjectUrl_AuthorUrlFromRepositoryUrl**: With only a repository URL, the SBOM creator and the
subject's manufacturer use it. This scenario is tested by
`SbomMarkMsbuild_Pack_NoProjectUrl_AuthorUrlFromRepositoryUrl`.

**SbomMarkMsbuild_Pack_ConcludeFromDeclared_ConcludesThirdPartyLicense**: A pack without the property leaves the license
of the third-party component without a concluded license; a pack with `SbomMarkConcludeFromDeclared=true` concludes it.
This scenario is tested by `SbomMarkMsbuild_Pack_ConcludeFromDeclared_ConcludesThirdPartyLicense`.

**SbomMarkMsbuild_Pack_ReportGrouping_GroupsByLicenseAndSupplier**: The report of the tool-shaped package has no group
heading by default, a `MIT` group with `SbomMarkReportGrouping=license` and supplier groups with
`SbomMarkReportGrouping=supplier`; the grouped tables leave out the License column (grouped by license) or the Supplier
column (grouped by supplier), and the ungrouped table keeps all four columns. This scenario is tested by
`SbomMarkMsbuild_Pack_ReportGrouping_GroupsByLicenseAndSupplier`.

**SbomMarkMsbuild_Pack_ReportThirdPartyOnly_LeavesFirstPartyOut**: The first-party library is a row of the default
report and not of the report with `SbomMarkReportThirdPartyOnly=true`, while a third-party package stays. This scenario
is tested by `SbomMarkMsbuild_Pack_ReportThirdPartyOnly_LeavesFirstPartyOut`.

**SbomMarkMsbuild_Pack_ReportPurl_AddsPurlColumnOnlyWhenAsked**: The report of the tool-shaped package has the columns
Name, Version, License and Supplier by default, and with `SbomMarkReportPurl=true` a Purl column with the purl of
`Newtonsoft.Json`. This scenario is tested by `SbomMarkMsbuild_Pack_ReportPurl_AddsPurlColumnOnlyWhenAsked`.

**SbomMarkMsbuild_Pack_SeveralDecorationFilesAndVariableFile_Combined**: `SbomMarkDecorationFile` lists two files and
`SbomMarkVariableFile` a VersionMark capture; the embedded SBOM holds the component of each file with the versions of
the capture. This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_InputSbomItem_MergesVendoredCode**: A `SbomMarkInputSbom` item with the role `contained` merges
the vendored component into the embedded SBOM. This scenario is tested by the test of the same name.

**SbomMarkMsbuild_Pack_ConsumerOfLibraryWithRuntimeDependencies_MergesGraphCompletenessSupplierAndProvenance**: The
`EmbeddedMerge` fixture packs three libraries into one feed (`Contoso.Primitives`, `Contoso.Formatting`, which
references it, and `Contoso.Widgets`, which references `Contoso.Formatting` and `Newtonsoft.Json` and states the
supplier `Contoso Ltd.`), each with its SBOMs, and the `EmbeddedMergeConsumer` fixture packs a tool that restores
`Contoso.Widgets` from the feed. The consumer's CycloneDX SBOM has `Contoso.Widgets` depending on `Contoso.Formatting`
and `Newtonsoft.Json` and `Contoso.Formatting` on `Contoso.Primitives`; the three Contoso libraries are listed in the
`complete` compositions for both their dependencies and their assemblies and `Newtonsoft.Json`, which carries no SBOM,
is not in the assemblies; `Contoso.Widgets` has the supplier `Contoso Ltd.` with `sbommark:supplierSource`
`embedded-sbom` (and `Newtonsoft.Json` the supplier inferred from its authors); `sbommark:sourceSbom` is the package
URL, `cyclonedx-1.6`, `_manifest/cyclonedx_1.6/manifest.cdx.json` and the `serialNumber` of the library's own SBOM, with
no date; and the SPDX package carries the supplier source and the source entry as comment lines. This scenario is tested
by the test of the same name.

**SbomMarkMsbuild_BuildNonSdkProject_PackagesConfig_WritesSbomsAfterBuild**: The `PackagesConfig` fixture, a stub with
the shape of a Visual C++ project (properties `ConfigurationType`, `TargetName`, `OutDir` and `IntDir`; the props and
targets of the extracted extension imported as a `packages.config` install does; a `Build` target that copies a prebuilt
executable and library), is built with `dotnet msbuild`. Both sidecars are in `obj/x64/Release/sbommark/`, the output
folder holds only the two copied files, there is no SBM3016, the subject is `Native` 1.2.3 as an application with the
executable as a file, the three native packages are components, the extension itself is a component with the scope
`excluded` (a development dependency) and the others are `required`. This scenario is tested by
`SbomMarkMsbuild_BuildNonSdkProject_PackagesConfig_WritesSbomsAfterBuild`.

**SbomMarkMsbuild_BuildNonSdkProject_PackagesConfig_UsesPackageEvidence**: The static library of a package is recorded
as `static`, the library that equals a file of the output as `dynamic` with the basis `payload`, and the dependency that
the nuspec of the platform package lists is a component that it depends on. This scenario is tested by
`SbomMarkMsbuild_BuildNonSdkProject_PackagesConfig_UsesPackageEvidence`.

**SbomMarkMsbuild_BuildNonSdkProject_NoVersionOrNamedSubject_FailsOrUsesIdentity**: With an empty `Version` the build
fails with SBM5013; with `SbomMarkSubjectName`, `SbomMarkSubjectVersion` and `ConfigurationType` `DynamicLibrary` the
SBOM is named after the properties and its subject is a library. This scenario is tested by
`SbomMarkMsbuild_BuildNonSdkProject_NoVersionOrNamedSubject_FailsOrUsesIdentity`.

**SbomMarkMsbuild_BuildNonSdkProject_OptOut_WritesNothing**: `SbomMarkEnabled=false`, `GenerateSBOM=false` and
`SbomMarkPackagesConfigSbom=false` each build the output and write no SBOM, and neither does a project whose
`packages.config` was deleted. This scenario is tested by `SbomMarkMsbuild_BuildNonSdkProject_OptOut_WritesNothing`.

**SbomMarkMsbuild_BuildNonSdkProject_Twice_SecondRunSkipped**: A second build with the same inputs skips the target and
leaves the SBOM bytes and time stamp; a changed prebuilt executable and an edited decoration file each regenerate. This
scenario is tested by `SbomMarkMsbuild_BuildNonSdkProject_Twice_SecondRunSkipped`. The test sets the time stamps of the
extracted package to the time of the extraction, as a restore does; the entries of the zip hold UTC times that
`ZipFile` extraction reads as local time.

**SbomMarkMsbuild_BuildNonSdkProject_SidecarsNeverInsidePayload**: A sidecar folder named below the output folder is
SBM5014, and an `IntDir` that equals the `OutDir` moves the work folder and the SBOMs to `obj/sbommark/Release/x64/`,
so the output folder holds still only the two copied files. This scenario is tested by
`SbomMarkMsbuild_BuildNonSdkProject_SidecarsNeverInsidePayload`.

**SbomMarkMsbuild_BuildNonSdkProject_SelectionChanged_Regenerates**: After a build that a second build skips, each of
these regenerates: a payload file that is deleted, another payload folder whose file is older than the SBOMs, a named
packages folder, and a `packages.config` that is another, older file. None changes a file that the target compares by
time stamp; the selection lines of the settings file carry them. This scenario is tested by
`SbomMarkMsbuild_BuildNonSdkProject_SelectionChanged_Regenerates`.

**SbomMarkMsbuild_BuildNonSdkProject_ObjInsidePayload_ErrorSbm5014**: With an output folder that is the project folder,
the obj folder is inside the payload, so the build fails with SBM5014 and writes nothing there. This scenario is tested
by `SbomMarkMsbuild_BuildNonSdkProject_ObjInsidePayload_ErrorSbm5014`.

**SbomMarkMsbuild_BuildNonSdkProject_ObjInsidePayloadThroughLink_ErrorSbm5014**: The same output folder spelled through
a link to the project folder (a symbolic link, or a junction on Windows) is SBM5014 too, because the check also looks
for a marker file in the payload and does not rely on the path text alone; macOS builds reach their temporary folders
through `/var` for `/private/var`, which made the first version of the check pass there. This scenario is tested by
`SbomMarkMsbuild_BuildNonSdkProject_ObjInsidePayloadThroughLink_ErrorSbm5014`.

**SbomMarkMsbuild_BuildNonSdkProject_SubjectNameDiffersFromTargetName_AttributesByTargetName**: With a subject name that
differs from `TargetName`, the output of the project gets no SBM3016 and the settings pass `TargetName` as the only
assembly name. This scenario is tested by
`SbomMarkMsbuild_BuildNonSdkProject_SubjectNameDiffersFromTargetName_AttributesByTargetName`.

**SbomMarkMsbuild_BuildNonSdkProject_SubjectNameWithInvalidFileNameCharacter_SecondRunSkipped**: A subject name with a
`/` gives SBOM files with an underscore in its place, and a second build is skipped, so the declared outputs carry the
file name that the tool wrote. This scenario is tested by
`SbomMarkMsbuild_BuildNonSdkProject_SubjectNameWithInvalidFileNameCharacter_SecondRunSkipped`.

**SbomMarkMsbuild_BuildNonSdkProject_RecordBuildTools_RecordsEngineAndToolset**: By default no toolset component is in
the SBOM; with `SbomMarkRecordBuildTools=true` the toolset (`VCToolsVersion` of the stub) and the MSBuild version are
components with the scope `excluded`. This scenario is tested by
`SbomMarkMsbuild_BuildNonSdkProject_RecordBuildTools_RecordsEngineAndToolset`.

**SbomMarkMsbuild_BuildNonSdkProject_PackageReference_ListsRestoreGraph**: The `PackageReferenceNative` fixture, a stub
with the shape of a Visual C++ project that uses `PackageReference` (it sets `ProjectAssetsFile` and
`NuGetPackageFolders` as the generated `nuget.g.props` of a restore does, and has no `packages.config`), is built with
`dotnet msbuild`. The test writes the assets file that a native restore writes, with the only target
`native,Version=v0.0`, and three invented native packages in a folder of the layout of the global packages folder. The
SBOM has the packages as components, the platform package `static` and its headers `embedded-source`, found by the
detector `project-assets`, the development dependency with the scope `excluded`, the dependency edge from the platform
package to its headers, and no SBM3001 or SBM3002. This scenario is tested by
`SbomMarkMsbuild_BuildNonSdkProject_PackageReference_ListsRestoreGraph`.

**SbomMarkMsbuild_BuildNonSdkProject_PackageReference_OptOutOrPackagesConfig_NoAssets**: With
`SbomMarkProjectAssets=false` the project has no evidence and no SBOM; with a `packages.config` in the project folder
the assets file is not bound and the SBOM lists the packages of the file. This scenario is tested by
`SbomMarkMsbuild_BuildNonSdkProject_PackageReference_OptOutOrPackagesConfig_NoAssets`.

**SbomMarkMsbuild_BuildNonSdkProject_PackageReference_AssetsChanged_Regenerates**: A second build with the same inputs
skips the target, and a changed assets file regenerates. This scenario is tested by
`SbomMarkMsbuild_BuildNonSdkProject_PackageReference_AssetsChanged_Regenerates`.

**SbomMarkMsbuild_BuildWixProject_AssetsFile_AddsRestoreGraph**: With `SbomMarkMsiAssetsFile` that names an assets file
(Windows only, the `Wix` fixture) the SBOM next to the MSI gets the package of the file that the deps file of the
payload does not list, and the detector `project-assets` for the package that both list; without the property the extra
package is absent, and the changed build regenerates the SBOMs. The assets file has one target, so no framework is
named. This scenario is tested by `SbomMarkMsbuild_BuildWixProject_AssetsFile_AddsRestoreGraph`.

### Known Limitation of 0.1.0: Real Visual Studio and C++ Builds

The `packages.config` and `PackageReference` hooks of native projects are verified with stub projects only, and no test
builds a real `vcxproj` with Visual Studio (decision D62). The support claim of 0.1.0 for them is the contract that the
stubs prove; the points below stay unverified until a pilot builds a real project.

The stub proves the hook, the settings, the tool call and the SBOM, and runs on every platform. It cannot prove how
Visual Studio and `Microsoft.Cpp.targets` behave, so these points are guesses until the pilot with a real `vcxproj`:

- `OutDir`, `IntDir` and `TargetName` are assumed to be defined, with the usual values, when `AfterTargets="Build"` runs
  (`$(OutDir)` absolute or relative to the project folder, `$(IntDir)` relative to it); both are normalized against the
  project folder, and an empty `OutDir` is SBM5013.
- A `vcxproj` has no `Version`; the project must set `SbomMarkSubjectVersion` or `Version`.
- `ConfigurationType` is assumed to be defined by the project body before the targets of the package are imported (a
  `packages.config` install imports them at the end of the project, after `Microsoft.Cpp.targets`).
- `MSBuildVersion`, `PlatformToolset` and `VCToolsVersion` are assumed to be defined in a Visual Studio build as they
  are documented (`VCToolsVersion` comes from the default props of the C++ toolset); a build that does not define one
  records nothing for it, so a wrong assumption shows as a missing component, not as a wrong version.
- A NuGet restore of a vcxproj with `PackageReference` is assumed to set `ProjectAssetsFile` (to
  `obj/project.assets.json` of the project) and `NuGetPackageFolders` before the targets of the package run, and the
  only target of a native assets file is assumed to be `native,Version=v0.0` (the normalization of decision D39 makes
  `native`, `native0.0` and that name one framework); the stub sets the properties and the test writes the file, so a
  difference in a real C++ build shows as SBM3001 (no file) or SBM3002 (several targets, name one with
  `SbomMarkAssetsTargetFramework`), or as packages that are not found in the package folders (SBM3003).
- The WiX test of `SbomMarkMsiAssetsFile` uses a hand-written assets file and a payload whose deps file already lists
  the packages; the assets file of a real published project, and the same installer built from a project reference,
  are not tried until the pilot.
- NuGet imports `build/{id}.props` and `build/{id}.targets` of a `packages.config` package and the project then
  needs the .NET 10 runtime for the tool; a Visual Studio build image without it fails with SBM5004.
- A solution-wide `OutDir` shared between projects describes every project's binaries in each SBOM (SBM3016 for the
  foreign ones); the user guide says to set `SbomMarkPayloadDirectory` or a per-project `OutDir`.
