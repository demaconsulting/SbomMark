### DependencyClassifier

#### Verification Approach

`DependencyClassifier` needs a package, package folders with files that are byte-identical to payload files, and an
assets file with a graph, so most of its evidence comes through the generator: the integration tests of the Generation
subsystem in `GenerationSubsystemTests.cs`, with the fixtures of the `PackageFixture` helper and the ApiMark.Tool-shaped
and Speech.Cli-shaped scenarios. The classifier, the payload reader, the assets reader and the engine run together
without any test double; the tests inspect the scope, the containment edges and the diagnostics of the generated model.
The unit test class `Generation/DependencyClassifierTests.cs` proves the one rule that needs a hostile package folder
(a file name of the assets file that escapes the folder), and the exclusions of decision D75: the pack-only project of
`GenerationScenarios.PackOnlyProject` (and the declared-dependencies scenario) is generated with the options set and
not set. The unit requirements link to both.

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All the listed integration tests pass with zero failures.
- An analyzer package that nothing ships has the Build scope, and a source-only package is embedded source.
- The packages that a bundled project reference brings are recorded and classified like any other package, and the
  native binaries belong to the packages that contain them.
- Build-only packages are in the SBOM by default and are left out, with SBM3013, when the option is off.
- A project reference is a package dependency when the nuspec declares it, and an internal bundled project is a
  first-party component.
- A package that the caller names, and the implicit framework packages and what only they bring when the caller asks,
  are left out when they do not ship and named in SBM3013; a package that ships is kept (SBM3052 when it was named); a
  package that a reference of the project also brings stays; nothing changes without the options.

#### Test Scenarios

**DependencyClassifier_Classify_NoExclusion_RecordsImplicitPackages**: A pack-only project whose restore graph holds
`NETStandard.Library` (auto-referenced), `Microsoft.NETCore.Platforms` beneath it and a build tool that the project
references itself is generated without the options: all three are recorded and no SBM3013 or SBM3052 is reported. This
scenario is tested by the test of the same name.

**DependencyClassifier_Classify_ExcludeImplicitPackages_LeavesOutTheImplicitClosure**: With the implicit option, both
framework packages are left out and named in one SBM3013, the build tool stays, and there is no warning. This scenario
is tested by the test of the same name.

**DependencyClassifier_Classify_ExcludeImplicitPackages_PackageAlsoReachedByAnExplicitReference_Stays** and
**DependencyClassifier_Classify_ExcludeImplicitPackages_ReferencedExplicitlyToo_Stays**: A package that the build tool
also depends on stays while the implicit package that brought it goes, and a package that one framework adds and
another lists as a reference of the project stays. These scenarios are tested by the tests of the same names.

**DependencyClassifier_Classify_ExcludeImplicitPackages_PackageThatShips_Stays**: A package that the nuspec declares
stays although the SDK added it, with no diagnostic. This scenario is tested by the test of the same name.

**DependencyClassifier_Classify_ExcludedPackages_LeavesNamedBuildOnlyPackagesOut**: Both ids of the issue, named in
another letter case, are left out and named in SBM3013, a name that no package has is not mentioned, and the build tool
stays. This scenario is tested by the test of the same name.

**DependencyClassifier_Classify_ExcludedPackageThatShips_KeptWithSbm3052**: Of three named packages, the one that the
nuspec declares and the one that it reaches are kept and named in one SBM3052 warning, and the build-only analyzer is
left out. This scenario is tested by the test of the same name.

**GenerationSubsystem_Analyzer_BuildScope**: The analyzer package is recorded with the Build scope and the source-only
package as embedded source. This scenario is tested by `GenerationSubsystem_Analyzer_BuildScope`.

**GenerationSubsystem_ProjectReferencePackages_ClassifiedLikeOthers**: Antlr4, FileSystemGlobbing and Mono.Cecil, which
the bundled project brings, are recorded and are shipped components that contain their bundled files. This scenario is
tested by `GenerationSubsystem_ProjectReferencePackages_ClassifiedLikeOthers`.

**GenerationSubsystem_BuildDependencies_DefaultIncluded**: The default run records the build tools. This scenario is
tested by `GenerationSubsystem_BuildDependencies_DefaultIncluded`.

**GenerationSubsystem_BuildDependenciesOff_NamesThemInSbm3013**: With the option off, the build tools are omitted and
SBM3013 names them. This scenario is tested by `GenerationSubsystem_BuildDependenciesOff_NamesThemInSbm3013`.

**GenerationSubsystem_NativeBinaries_MapToTheirPackages**: The managed and native binaries of onnxruntime and portaudio
are assigned to their packages by the byte-identical match. This scenario is tested by
`GenerationSubsystem_NativeBinaries_MapToTheirPackages`.

**GenerationSubsystem_PackableReference_BuiltVersionNotRange**: A project reference that the nuspec declares is a
package dependency with the built version. This scenario is tested by
`GenerationSubsystem_PackableReference_BuiltVersionNotRange`.

**GenerationSubsystem_BundledInternalProject_FirstPartyProvenanceProperty**: A bundled internal project is a first-party
component with the provenance property. This scenario is tested by
`GenerationSubsystem_BundledInternalProject_FirstPartyProvenanceProperty`.

**GenerationSubsystem_BundledProjectReferenceDlls_EachMapsToComponent**: Every assembly of the bundled project is
assigned to it, so that every DLL maps to a component. This scenario is tested by
`GenerationSubsystem_BundledProjectReferenceDlls_EachMapsToComponent`.

**DependencyClassifier_Classify_FileNameEscapesPackageFolder_NotAttributed**: A file name of the assets file that
escapes the package folder through a traversal is not opened, so a payload file with the same bytes as a file outside
the folder is not attributed to the package, it is reported as unattributed (SBM3016), and the package stays build-only.
This scenario is tested by `DependencyClassifier_Classify_FileNameEscapesPackageFolder_NotAttributed`.

**Linkage_RestoreGraph_InferredFromPackageContent** and **Linkage_OrdinaryPackage_NoLinkageAndNoInformation**: A package
with a static library below `lib/native` is `static`, one with headers only is `embedded-source` (both with the basis
`package-content`), a managed package that is copied to the payload and one with documentation only get no linkage,
SBM3039 counts the two, and both formats write the link; the fixture package of an ordinary build raises no SBM3039 and
has no linkage property. These scenarios are tested by the tests of the same names.

**PackagesConfigDetector_SharedLibraryInPayload_DynamicWithPayloadBasis**: A shared library of a native folder that is
identical to a payload file makes its package `dynamic` with the basis `payload`, although it also holds an import
library. This scenario is tested by the test of the same name.

**PackagesConfigDetector_DevelopmentDependency_DevelopmentScope**: A package that its entry marks as a development
dependency, and one whose nuspec does, are development (not build) although they hold `tools/` and `analyzers/` files,
and are left out with SBM3013 when build dependencies are off. This scenario is tested by the test of the same name.

**PayloadOwnership_BuildExtensionWithIdenticalAssembly_RuntimePackageOwnsIt**,
**PayloadOwnership_BuildExtensionWithEmbeddedSbom_NotMerged** and
**PayloadOwnership_IdenticalDocuments_StayWithSubjectUnlessThePathMatches**: A tool package restores a build extension
(a development dependency that sorts first, carries an SBOM and ships an assembly and an icon that are byte-identical to
files of the payload) and the runtime package of the assembly. The runtime package owns the assembly and is shipped, the
extension owns nothing, is not shipped and its SBOM is not merged (a control with the development marking removed does
merge it), the icon stays with the subject, and a document is a package's only when the path is the same. These
scenarios are tested by the tests of the same names (decision D48).

**PayloadOwnership_RuntimeIdentifierPackagesWithIdenticalBytes_EachOwnsItsOwnPath**: Two runtime-identifier packages
ship the same native library bytes below their own identifier; each owns the file below its identifier, whatever their
names sort like, and both are shipped with the linkage dynamic. This scenario is tested by the test of the same name.

**PayloadOwnership_BundledProjectWithItsOwnAssemblies_OwnsThem**: A task package that bundles its tool through an assets
file bound as bundled has the tool as a component that owns the assembly, the apphost, the manifest and the other
files that carry its name, with the identity of the published package, next to its libraries and packages, and nothing
is unattributed. This scenario is tested by the test of the same name.

**PayloadOwnership_BundledToolNamedByPackageId_OwnsItsAssembliesUnderItsFileName**: The restore data names the bundled
tool by its package id while the project file and the assemblies carry a shorter name, and the payload has the layout of
a published tool (`tools/net10.0/any`: assembly, apphost, manifest, runtime configuration, documentation, symbols). The
tool owns all of them, and a bundled library owns its assembly, documentation and symbols, so no symbol file belongs to
the subject; it is a first-party component with the generic purl, the release version and the SHA-512 of its assembly,
and nothing is unattributed (decisions D51 and D53). This scenario is tested by the test of the same name.

**PayloadOwnership_IdenticalCopiesInFrameworkFolders_AllFilesHaveTheSameHashSet**: The assemblies of a tool and of its
bundled library ship in the folders of two target frameworks; every file entry of the model has the SHA-1, SHA-256 and
SHA-512 of its bytes, so no copy is described more weakly than another (decision D53). This scenario is tested by the
test of the same name.

**PayloadOwnership_BundledToolWithCustomAssemblyName_IsFoundInItsProjectFile**: The project file next to the `obj`
folder of the bound assets file sets another `AssemblyName`; the tool owns the files of that name. This scenario is
tested by the test of the same name.

**PayloadOwnership_BundledToolListedByProjectFileName_IsPublished**: A published-project setting that names the tool by
its project file name gives it the `pkg:nuget` identity of its package id. This scenario is tested by the test of the
same name.

**PayloadOwnership_BundledLibraryWithDocsSymbolsAndSatellite_HashesTheAssemblyOnly**: The satellite assemblies
(`de/{name}.resources.dll` and `fr-CA/{name}.resources.dll`, in culture folders next to the assembly) of a bundled
project are claimed by the project with its documentation and symbols, and are not the subject's. This scenario is
tested by the test of the same name (decision D67).

**PayloadOwnership_BundledLibrarySatelliteOutsideCultureFolder_IsNotClaimedByTheProject**: A file named like a satellite
assembly of a bundled project (`{name}.resources.dll`) at the root of the payload, in an unrelated folder, beside the
assembly, too deep below the assembly's folder or in a folder that is not a culture is not claimed by the project: the
subject keeps it, and the project's statements are unchanged. This scenario is tested by the test of the same name
(decision D67).
