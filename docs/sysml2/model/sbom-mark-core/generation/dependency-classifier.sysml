package SbomMarkCore_DependencyClassifier {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_AssetsFile::*;
    private import SbomMarkCore_ConfinedFiles::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_PackageMetadataResolver::*;
    private import SbomMarkCore_PayloadReader::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomModel::*;

    part def DependencyClassifier {
        doc /* Classifies every package and project of the restore graph from evidence (shipped, build-time or development-only), decides the role of each project reference, infers how a package that ships is linked, and assigns the payload files to the dependencies that contain them, and leaves out the packages that the caller names and the implicit framework packages of the SDK when they do not ship. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/DependencyClassifier.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/DependencyClassifierTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/LinkageTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/dependency-classifier.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/dependency-classifier.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/dependency-classifier.yaml");
        }
    }

    // Confined reads of the package files that are hashed to attribute payload files
    dependency DependencyClassifier to ConfinedFiles;

    // The payload and the restore graph that it classifies, and the package metadata of each package
    dependency DependencyClassifier to PayloadReader;
    dependency DependencyClassifier to AssetsFile;
    dependency DependencyClassifier to PackageMetadataResolver;

    // The hashes, the dependency scopes and the diagnostics
    dependency DependencyClassifier to ContentHashes;
    dependency DependencyClassifier to SbomModel;
    dependency DependencyClassifier to SbomDiagnostic;
}
