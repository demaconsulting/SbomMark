### FolderEngine

#### Verification Approach

`FolderEngine`, reached through `SbomGenerator.Generate` with `PayloadDirectory` set, is verified with unit tests in
`Generation/FolderEngineTests.cs`. The helper `FolderFixture` writes a small publish folder to a temporary folder: the
assemblies of an application, a project reference and two packages, a resource, a native library, a file that nothing
claims and the deps file that describes them. The tests inspect the generated model. Nothing is mocked.

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted after each test. The
test of links needs the privilege to create a symbolic link and is skipped where the machine lacks it (Windows without
developer mode); it is not linked to a requirement.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The packages of the deps file are NuGet components with their package SHA-512, the project reference is a first-party
  component without a NuGet purl, and the application and the reference assemblies are not components.
- Each file is contained by the component that contributes it, including resources and runtime-specific assets, and
  every other file by the subject; every file has three hashes.
- The subject depends on the libraries that the application lists, contains the project reference, and each library
  depends on the libraries that it lists.
- A binary that nothing claims is SBM3016.
- Two runs give identical bytes, and the CycloneDX serial number is derived from the folder identity.
- Bad inputs are rejected with their codes, and the warnings of decision D6 and D22 appear.
- With installer evidence, the document has the identity of an MSI and a creation context that names the evidence: the
  installed bytes, the payload that is bound into the installer, or fallback evidence, which is SBM3022.

#### Test Scenarios

**FolderEngine_Generate_PublishFolder_ListsDepsJsonPackages**: The model of the fixture folder has the four components,
the package hashes and the file attribution. This scenario is tested by
`FolderEngine_Generate_PublishFolder_ListsDepsJsonPackages`.

**FolderEngine_Generate_Relationships_FollowDepsGraph**: The depends-on and contains edges and the first-party component
follow the deps graph. This scenario is tested by `FolderEngine_Generate_Relationships_FollowDepsGraph`.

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
folder that names a package detector (`project-assets`, `nuspec`) gets the warning SBM3028 and nothing else; a plugin
detector runs for a folder and is given the subject. These scenarios are tested by the tests of the same names.

**PackagesConfigDetector_FolderAndInstallerSubjects_ListThePackages**: The output folder of a native build, and the same
folder as the payload of an installer, are described from a named `packages.config`: the subject is a generic firmware
component with the identity of a folder or of an MSI, the listed packages are direct dependencies with their static
linkage and the vendored tree of their SBOM, and the dependencies of the subject are complete. This scenario is tested
by the test of the same name (see *PackagesConfigDetector Verification* for the fixtures).

**PackagesConfigDetector_SharedLibraryInPayload_DynamicWithPayloadBasis**: A shared library of a native package that is
identical to a file of the folder is contained by its package with the linkage `dynamic` and the basis `payload`, and a
binary that nothing attributes is still SBM3016. This scenario is tested by the test of the same name.
