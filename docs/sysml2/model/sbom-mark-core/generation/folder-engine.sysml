package SbomMarkCore_FolderEngine {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_ContentSniffer::*;
    private import SbomMarkCore_DepsFile::*;
    private import SbomMarkCore_DependencyGraphStage::*;
    private import SbomMarkCore_DetectorSelection::*;
    private import SbomMarkCore_GenerationEngine::*;
    private import SbomMarkCore_PackageMetadataResolver::*;
    private import SbomMarkCore_PackageUrl::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomMarkLibrary::*;
    private import SbomMarkCore_SbomModel::*;

    part def FolderEngine {
        doc /* Builds the neutral model of a folder of files, such as a publish folder or the payload of an installer: hashes and classifies every file, takes the components from the deps files of the folder and from the detectors that apply to a folder, builds the model through the shared graph stage, gives the first-party projects of the deps files the statements and hashes of a bundled project (decision D67), takes the license, package URL and home page of the subject from the options (decision D74), and gives the document the identity of a folder. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/FolderEngine.cs", "src/DemaConsulting.SbomMark/Generation/SingleFileBundle.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/FolderEngineTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/PackagesConfigDetectorTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/FolderAssetsTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/SingleFileBundleTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/folder-engine.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/folder-engine.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/folder-engine.yaml");
        }
    }

    // Reads the deps files of the folder, and classifies every file by its content
    dependency FolderEngine to DepsFile;
    dependency FolderEngine to ContentSniffer;

    // Selects and runs the detectors of a folder, and builds the model through the shared stage
    dependency FolderEngine to DetectorSelection;
    dependency FolderEngine to DependencyGraphStage;

    // Shares the property names and the nuspec parsing of the package engine
    dependency FolderEngine to GenerationEngine;
    dependency FolderEngine to PackageMetadataResolver;

    // Builds the neutral model with its purls and hashes, and reports coded diagnostics
    dependency FolderEngine to SbomModel;
    dependency FolderEngine to PackageUrl;
    dependency FolderEngine to ContentHashes;
    dependency FolderEngine to SbomDiagnostic;

    // Records the version of the library as the tool of the creation information
    dependency FolderEngine to SbomMarkLibrary;
}
