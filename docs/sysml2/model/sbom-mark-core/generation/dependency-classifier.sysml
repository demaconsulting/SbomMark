package SbomMarkCore_DependencyClassifier {
    private import SoftwareItemMetadata::*;

    part def DependencyClassifier {
        doc /* Classifies every package and project of the restore graph from evidence (shipped, build-time or development-only), decides the role of each project reference, and assigns the payload files to the dependencies that contain them. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/DependencyClassifier.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/GenerationSubsystemTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/dependency-classifier.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/dependency-classifier.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/dependency-classifier.yaml");
        }
    }
}
