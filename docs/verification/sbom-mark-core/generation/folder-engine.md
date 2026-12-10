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

**FolderEngine_Generate_Symlink_NotFollowedWarnsSbm3020**: A link in the folder is not listed and is SBM3020; skipped
where links cannot be created.
