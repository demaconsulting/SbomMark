### FolderEngine

#### Verification Approach

`FolderEngine`, reached through `SbomGenerator.Generate` with `PayloadDirectory` set, is verified with unit tests in
`Generation/FolderEngineTests.cs`. The helper `FolderFixture` writes a small publish folder to a temporary folder: the
assemblies of an application, a project reference and two packages, a resource, a native library, a file that nothing
claims and the deps file that describes them. The tests inspect the generated model. Nothing is mocked. The restore
graph and the single-file bundle (decision D45) are verified in `Generation/FolderAssetsTests.cs` and
`Generation/SingleFileBundleTests.cs` with synthetic fixtures that have invented names.

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted after each test. The
test of links needs the privilege to create a symbolic link and is skipped where the machine lacks it (Windows without
developer mode); it is not linked to a requirement.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The packages of the deps file are NuGet components with their package SHA-512, the project reference is a first-party
  component with a generic purl and the hashes of its assembly, and the application and the reference assemblies are not
  components.
- Each file is contained by the component that contributes it, including resources and runtime-specific assets, and
  every other file by the subject; every file has three hashes.
- The subject depends on the libraries that the application lists, contains the project reference, and each library
  depends on the libraries that it lists.
- A binary that nothing claims is SBM3016.
- Two runs give identical bytes, and the CycloneDX serial number is derived from the folder identity.
- Bad inputs are rejected with their codes, and the warnings of decision D6 and D22 appear.
- With installer evidence, the document has the identity of an MSI and a creation context that names the evidence: the
  installed bytes, the payload that is bound into the installer, or fallback evidence, which is SBM3022.
- With an assets file the packages of the graph are components with their licenses and scopes, without a duplicate of
  a package of the deps file; a folder without a deps file lists the direct packages that are not development
  dependencies as runtime dependencies; a host of a single-file bundle without an assets file is SBM3043; one assets
  file with several target frameworks gives the union of the bound targets, in the list form and in the repeated form.
- With the subject options the subject has the license (declared and concluded, first-party, without SBM3010), the
  package URL and the home page of the options, which are also the fallback of the manufacturer and author URLs; a
  decoration override of the license outranks the option; an invalid value is SBM3051 that names the option; blank or
  absent options give byte-identical documents to a run without them.

#### Test Scenarios

**FolderEngine_Generate_PublishFolder_ListsDepsJsonPackages**: The model of the fixture folder has the four components,
the package hashes and the file attribution. This scenario is tested by
`FolderEngine_Generate_PublishFolder_ListsDepsJsonPackages`.

**FolderEngine_Generate_Relationships_FollowDepsGraph**: The depends-on and contains edges and the first-party component
follow the deps graph. This scenario is tested by `FolderEngine_Generate_Relationships_FollowDepsGraph`.

**FolderEngine_Generate_DepsProjectLibrary_StatesCompletenessAndCarriesHashes**: The first-party project of the deps
file has complete dependencies and contents decided on the final graph, the three hashes of its assembly (equal to those
of its file entry), its file name and classification, and the properties `sbommark:completenessSource=build` and
`sbommark:hashSource=payload`; SBM7206 and SBM7208 do not name it, and the packages of the deps file have no property.
This scenario is tested by `FolderEngine_Generate_DepsProjectLibrary_StatesCompletenessAndCarriesHashes` (decision D67).

**FolderEngine_Generate_UnclaimedBinary_WarnsSbm3016**: An extra assembly is reported once, by name. This scenario is
tested by `FolderEngine_Generate_UnclaimedBinary_WarnsSbm3016`.

**FolderEngine_Generate_CustomAssemblyName_OwnBinaryAttributed**: An assembly named after neither the subject nor a
deps file is reported as SBM3016, and is attributed when the caller passes its assembly name. This scenario is tested by
`FolderEngine_Generate_CustomAssemblyName_OwnBinaryAttributed`.

**FolderEngine_Generate_HostileDepsFileNames_ReportIsInertText**: A package name with a pipe, HTML and a script link in
a deps file reaches the dependency report escaped, with no raw HTML and no extra heading; the folder engine reads no
package folder and no path of a deps file, so it has no package root to trust. This scenario is tested by
`FolderEngine_Generate_HostileDepsFileNames_ReportIsInertText`.

**FolderEngine_Generate_Twice_IdenticalDocumentsWithFolderIdentity**: Two runs are byte-identical and the serial number
is the UUID of the folder derivation. This scenario is tested by
`FolderEngine_Generate_Twice_IdenticalDocumentsWithFolderIdentity`.

**FolderEngine_Generate_NoDepsFile_OnlySubjectWithUnknownDependencies**: Without a deps file the model has only the
subject, whose dependencies are unknown and whose content is complete. This scenario is tested by
`FolderEngine_Generate_NoDepsFile_OnlySubjectWithUnknownDependencies`.

**FolderEngine_Generate_InvalidDepsFile_WarnsSbm3019**: A deps file that is not JSON is SBM3019 and gives no components.
This scenario is tested by `FolderEngine_Generate_InvalidDepsFile_WarnsSbm3019`.

**FolderEngine_Generate_NoSupplier_WarnsSbm3006AndSbm3010**: Without a supplier the generation warns about the supplier
and the license. This scenario is tested by `FolderEngine_Generate_NoSupplier_WarnsSbm3006AndSbm3010`.

**FolderEngine_Generate_EmptyFolder_WarnsSbm3008**: An empty folder is a warning and the model has no file. This
scenario is tested by `FolderEngine_Generate_EmptyFolder_WarnsSbm3008`.

**FolderEngine_Generate_BadInput_Rejected**: A missing folder, name or version, both inputs, a bad namespace base or
timestamp are rejected with SBM3007, SBM3011 and SBM3009, and an unknown kind is an `ArgumentException`. This scenario
is tested by `FolderEngine_Generate_BadInput_Rejected`.

**FolderEngine_Generate_SubjectKind_ChosenOrApplication**: The kind that the caller names is used, and the default is an
application. This scenario is tested by `FolderEngine_Generate_SubjectKind_ChosenOrApplication`.

**FolderEngine_Generate_SubjectOptions_SetLicensePurlAndHomepage**: A folder that is shaped like a tool wrapper with a
bundled native tool (a zip of a .NET tool wrapper, invented names) is generated with a license, a package URL and a home
page. The subject has the license as declared and concluded license with first-party provenance, the package URL as
purl and key, and the home page; SBM3010 is not reported; the home page is the URL of the manufacturer and of the SBOM
author. This scenario is tested by `FolderEngine_Generate_SubjectOptions_SetLicensePurlAndHomepage` (decision D74).

**FolderEngine_Generate_SubjectUrlWithManufacturerAndAuthorUrl_TheirOptionsWin**: With a manufacturer URL and an author
URL as well, they are the URLs of the manufacturer and of the author, and the home page stays the one of the subject.
This scenario is tested by `FolderEngine_Generate_SubjectUrlWithManufacturerAndAuthorUrl_TheirOptionsWin`.

**FolderEngine_Generate_NoSubjectOptions_OutputUnchanged**: Without the options, and with blank values, the subject has
the generic purl, no license and no home page, the warning SBM3010 is reported, and the CycloneDX and the SPDX documents
are byte-identical. This scenario is tested by `FolderEngine_Generate_NoSubjectOptions_OutputUnchanged`.

**FolderEngine_Generate_InvalidSubjectOptions_ErrorSbm3051**: A license that is not an SPDX license expression (also
NOASSERTION), a package URL without the `pkg:` scheme, a home page without a scheme and a home page with the scheme ftp
are each the one error SBM3051 whose message names the option. This scenario is tested by
`FolderEngine_Generate_InvalidSubjectOptions_ErrorSbm3051`.

**FolderEngine_Generate_SubjectLicenseAndDecorationOverride_DecorationWins**: With the license MIT in the options and a
decoration override of the subject that states Apache-2.0 as declared and concluded license, both licenses are
Apache-2.0 with the provenance of the decoration, the package URL and the home page are those of the options, and no
SBM3010, SBM3051 or SBM4009 is reported. This scenario is tested by
`FolderEngine_Generate_SubjectLicenseAndDecorationOverride_DecorationWins`.

**FolderEngine_Generate_InstalledBytes_HasMsiIdentityAndInstalledContext**: With the evidence of the installed bytes the
serial number is the UUID of the MSI derivation, which differs from that of a folder of the same name and version, and
the creation context of both formats says that the hashes are those of the installed bytes, without SBM3022. This
scenario is tested by `FolderEngine_Generate_InstalledBytes_HasMsiIdentityAndInstalledContext`.

**FolderEngine_Generate_PayloadFolder_LabelsPayloadEvidence**: With the evidence of a payload that is bound into an
installer, the context says so and the message is SBM3023, not the warning of a fallback. This scenario is tested by
`FolderEngine_Generate_PayloadFolder_LabelsPayloadEvidence`.

**FolderEngine_Generate_FallbackFolder_LabelsFallbackEvidence**: With the evidence of a fallback folder, the warning is
SBM3022 and the context says that the hashes are fallback evidence, not verified against the installed bytes. This
scenario is tested by `FolderEngine_Generate_FallbackFolder_LabelsFallbackEvidence`.

**FolderEngine_Generate_UndefinedInstallerEvidence_Rejected**: An evidence value that is not defined is an
`ArgumentException`. This scenario is tested by `FolderEngine_Generate_UndefinedInstallerEvidence_Rejected`.

**FolderEngine_Generate_Symlink_NotFollowedWarnsSbm3020**: A link in the folder is not listed and is SBM3020; skipped
where links cannot be created.

**GenerationSubsystem_Detectors_Folder_IgnoredWithSbm3028** and **GenerationSubsystem_Detectors_Folder_PluginRuns**: A
folder that names a package detector (`project-assets` without an assets file, `nuspec`) gets the warning SBM3028 and
nothing else; a plugin
detector runs for a folder and is given the subject. These scenarios are tested by the tests of the same names.

**FolderAssets_Generate_PublishFolderWithAssets_AddsRestoreGraph**,
**FolderAssets_Generate_SingleFilePublish_InformsAndListsPackagesWithAssets** and
**FolderAssets_Generate_NativeProjectWithPackageReference_ListsNativePackages**: The restore graph of a named assets
file is read for a folder (decision D45). The synthetic fixtures are a framework-dependent publish folder with its deps
file and assets file, a single-file publish shape (a host with the bundle marker and no deps file) whose packages are
listed as runtime dependencies of the subject with their licenses, a development dependency that is build-time and can
be left out, and the output of a native project (an executable and symbols, no deps file) whose assets file has only the
target `native,Version=v0.0` and whose packages get the linkage of their content. These scenarios are tested by the
tests of the same names.

**FolderAssets_Generate_OneFileSeveralFrameworks_UnionOfTargets**: One assets file with a `net8.0` and a `net10.0`
target, with a package in both targets and one package in each (the project of a tool wrapper that is released as a zip
for each framework, invented names), is bound to a folder without a deps file in the list form (both frameworks in one
binding) and in the repeated form (one binding each): both give the three packages once each, without SBM3002, SBM3003
or SBM3028; binding one framework gives the packages of that target only. This scenario is tested by
`FolderAssets_Generate_OneFileSeveralFrameworks_UnionOfTargets` (decision D74).

**SingleFileBundle_IsBundle_OffsetOfHeader_DecidesBundle**,
**SingleFileBundle_IsBundle_NoOrPartialSignature_NotBundle**, **SingleFileBundle_IsBundle_SignatureAtChunkBorder_Found**
and **FolderAssets_Generate_NoBundle_NoInformation**: The host of a bundle has a non-zero offset before the signature
and an apphost that was never bundled has 0; a file without the signature, one that ends inside it and an empty file are
not bundles; the signature is found wherever it falls against the borders of the chunks that the scan reads; a host
without the offset and a library with the marker give no SBM3043. These scenarios are tested by the tests of the same
names. The shape of the marker was checked against the output of `dotnet publish -p:PublishSingleFile=true` and of a
plain publish on the development machine: the single-file publish leaves only the executable and its symbols (no deps
file, no runtime configuration), and the offset is non-zero only in the bundle.

**PackagesConfigDetector_FolderAndInstallerSubjects_ListThePackages**: The output folder of a native build, and the same
folder as the payload of an installer, are described from a named `packages.config`: the subject is a generic firmware
component with the identity of a folder or of an MSI, the listed packages are direct dependencies with their static
linkage and the vendored tree of their SBOM, and the dependencies of the subject are complete. This scenario is tested
by the test of the same name (see *PackagesConfigDetector Verification* for the fixtures).

**PackagesConfigDetector_SharedLibraryInPayload_DynamicWithPayloadBasis**: A shared library of a native package that is
identical to a file of the folder is contained by its package with the linkage `dynamic` and the basis `payload`, and a
binary that nothing attributes is still SBM3016. This scenario is tested by the test of the same name.
