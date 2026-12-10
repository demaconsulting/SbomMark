package SbomMarkCore_DependencyClassifier {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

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

    // Confined reads of the package files that are hashed to attribute payload files (net10.0 and net11.0)
    dependency DependencyClassifier to FileScope;
}
