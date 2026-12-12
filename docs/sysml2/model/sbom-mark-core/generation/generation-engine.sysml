package SbomMarkCore_GenerationEngine {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_AssetsDetector::*;
    private import SbomMarkCore_ConfinedFiles::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_DependencyClassifier::*;
    private import SbomMarkCore_DependencyGraphStage::*;
    private import SbomMarkCore_DetectorCombiner::*;
    private import SbomMarkCore_DetectorSelection::*;
    private import SbomMarkCore_EmbeddedSbomDetector::*;
    private import SbomMarkCore_LicenseResolver::*;
    private import SbomMarkCore_NuspecDetector::*;
    private import SbomMarkCore_PackagesConfigDetector::*;
    private import SbomMarkCore_PackageFolderTrust::*;
    private import SbomMarkCore_PackageMetadataResolver::*;
    private import SbomMarkCore_PackageUrl::*;
    private import SbomMarkCore_PayloadReader::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomMarkLibrary::*;
    private import SbomMarkCore_SbomModel::*;

    part def GenerationEngine {
        doc /* Runs the generation pipeline for one package: validates the inputs, reads the payload, runs the detectors, resolves metadata and licenses, builds the subject and the creation information, and builds the neutral model with the components and the relationships through the shared graph stage. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/GenerationEngine.cs", "src/DemaConsulting.SbomMark/Generation/GenerationProperties.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/GenerationEngineTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/NativePackageTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/generation-engine.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/generation-engine.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/generation-engine.yaml");
        }
    }

    // The steps of the pipeline
    dependency GenerationEngine to PayloadReader;
    dependency GenerationEngine to DetectorSelection;
    dependency GenerationEngine to AssetsDetector;
    dependency GenerationEngine to NuspecDetector;
    dependency GenerationEngine to PackagesConfigDetector;
    dependency GenerationEngine to EmbeddedSbomDetector;
    dependency GenerationEngine to DetectorCombiner;
    dependency GenerationEngine to PackageMetadataResolver;
    dependency GenerationEngine to LicenseResolver;
    dependency GenerationEngine to DependencyClassifier;
    dependency GenerationEngine to DependencyGraphStage;

    // Chooses the package folders that may be read, and owns the report of the folders that were read with reduced guarantees
    dependency GenerationEngine to PackageFolderTrust;
    dependency GenerationEngine to ConfinedFiles;

    // Builds the neutral model with its purls and hashes, and reports coded diagnostics
    dependency GenerationEngine to SbomModel;
    dependency GenerationEngine to PackageUrl;
    dependency GenerationEngine to ContentHashes;
    dependency GenerationEngine to SbomDiagnostic;

    // Records the version of the library as the tool of the creation information
    dependency GenerationEngine to SbomMarkLibrary;
}
