package SbomMarkCore_AssetsDetector {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_AssetsFile::*;
    private import SbomMarkCore_DependencyClassifier::*;
    private import SbomMarkCore_PackageFolderTrust::*;
    private import SbomMarkCore_PackageMetadataResolver::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def AssetsDetector {
        doc /* The standard detector project-assets: reads the bound project.assets.json files into the restore graph with the package metadata of the trusted package folders and the project references of the packaged project, and records itself as the detector of every node. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/AssetsDetector.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/GenerationSubsystemTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/GenerationIntegrationTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/FolderAssetsTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/UntrustedPackageDataTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/assets-detector.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/assets-detector.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/assets-detector.yaml");
        }
    }

    // Reads the assets files, resolves the package metadata and chooses the package folders that may be read
    dependency AssetsDetector to AssetsFile;
    dependency AssetsDetector to PackageMetadataResolver;
    dependency AssetsDetector to PackageFolderTrust;

    // Creates the nodes of the restore graph, which the classifier completes
    dependency AssetsDetector to DependencyClassifier;

    // Reports coded diagnostics
    dependency AssetsDetector to SbomDiagnostic;
}
