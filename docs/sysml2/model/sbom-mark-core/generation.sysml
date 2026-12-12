package SbomMarkCore_GenerationSubsystem {
    public import SbomMarkCore_PayloadReader::*;
    public import SbomMarkCore_ContentSniffer::*;
    public import SbomMarkCore_AssetsFile::*;
    public import SbomMarkCore_PackageMetadataResolver::*;
    public import SbomMarkCore_ConfinedFiles::*;
    public import SbomMarkCore_PackageFolderTrust::*;
    public import SbomMarkCore_LicenseResolver::*;
    public import SbomMarkCore_DependencyClassifier::*;
    public import SbomMarkCore_GenerationEngine::*;
    public import SbomMarkCore_FolderEngine::*;
    public import SbomMarkCore_DepsFile::*;
    public import SbomMarkCore_DetectorSelection::*;
    public import SbomMarkCore_AssetsDetector::*;
    public import SbomMarkCore_NuspecDetector::*;
    public import SbomMarkCore_PackagesConfigDetector::*;
    public import SbomMarkCore_DependencyGraphStage::*;
    public import SbomMarkCore_DetectorCombiner::*;
    public import SbomMarkCore_EmbeddedSbomDetector::*;
    public import SbomMarkCore_EmbeddedSbomMerger::*;
    public import SbomMarkCore_InputSbomDetector::*;
    private import SoftwareItemMetadata::*;

    part def GenerationSubsystem {
        doc /* The SBOM generator: reads the package payload, the restore graph and the package metadata offline, or the files and deps files of a folder, and produces the neutral model with licenses, suppliers, classification and BSI fields. Units: PayloadReader, ContentSniffer, AssetsFile, PackageMetadataResolver, ConfinedFiles, PackageFolderTrust, LicenseResolver, DependencyClassifier, DependencyGraphStage, GenerationEngine, FolderEngine, DepsFile, DetectorSelection, AssetsDetector, NuspecDetector, PackagesConfigDetector, DetectorCombiner, EmbeddedSbomDetector, EmbeddedSbomMerger, InputSbomDetector. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/GenerationSubsystemTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/FolderGenerationTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/GenerationScenarios.cs", "test/DemaConsulting.SbomMark.Tests/Generation/PackageFixture.cs", "test/DemaConsulting.SbomMark.Tests/Generation/NativePackageTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/PackagesConfigDetectorTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/InputSbomDetectorTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/FolderFixture.cs", "test/DemaConsulting.SbomMark.Tests/Generation/FolderAssetsTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation.yaml");
        }

        part payloadReader : PayloadReader;
        part contentSniffer : ContentSniffer;
        part assetsFile : AssetsFile;
        part packageMetadataResolver : PackageMetadataResolver;
        part confinedFiles : ConfinedFiles;
        part packageFolderTrust : PackageFolderTrust;
        part licenseResolver : LicenseResolver;
        part dependencyClassifier : DependencyClassifier;
        part generationEngine : GenerationEngine;
        part folderEngine : FolderEngine;
        part depsFile : DepsFile;
        part detectorSelection : DetectorSelection;
        part assetsDetector : AssetsDetector;
        part nuspecDetector : NuspecDetector;
        part packagesConfigDetector : PackagesConfigDetector;
        part dependencyGraphStage : DependencyGraphStage;
        part detectorCombiner : DetectorCombiner;
        part embeddedSbomDetector : EmbeddedSbomDetector;
        part embeddedSbomMerger : EmbeddedSbomMerger;
        part inputSbomDetector : InputSbomDetector;
    }
}
