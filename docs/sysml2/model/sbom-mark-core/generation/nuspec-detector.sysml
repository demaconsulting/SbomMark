package SbomMarkCore_NuspecDetector {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_ConfinedFiles::*;
    private import SbomMarkCore_DependencyClassifier::*;
    private import SbomMarkCore_PackageFolderTrust::*;
    private import SbomMarkCore_PackageMetadataResolver::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def NuspecDetector {
        doc /* The standard detector nuspec: turns the dependencies that the nuspec of the package declares into direct dependencies at the lowest version that the trusted package folders hold and the range allows, with the package metadata and the package hash, for a package without restore evidence; the dependencies are of unknown completeness. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/NuspecDetector.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/NuspecDetectorTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/NativePackageTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/NativePackageScenarios.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/nuspec-detector.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/nuspec-detector.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/nuspec-detector.yaml");
        }
    }

    // Lists the version folders of a package in the trusted package folders
    dependency NuspecDetector to ConfinedFiles;
    dependency NuspecDetector to PackageFolderTrust;
    dependency NuspecDetector to PackageMetadataResolver;

    // Creates the nodes of the dependency graph, which the classifier completes
    dependency NuspecDetector to DependencyClassifier;

    // Reports coded diagnostics
    dependency NuspecDetector to SbomDiagnostic;
}
