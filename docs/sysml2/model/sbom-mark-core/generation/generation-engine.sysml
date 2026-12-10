package SbomMarkCore_GenerationEngine {
    private import SoftwareItemMetadata::*;

    part def GenerationEngine {
        doc /* Runs the generation pipeline for one package: validates the inputs, reads the payload and the restore graph, resolves metadata and licenses, classifies the dependencies, and builds the neutral model with the subject, the creation information, the components and the relationships. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/GenerationEngine.cs", "src/DemaConsulting.SbomMark/Generation/GenerationProperties.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/GenerationSubsystemTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/generation-engine.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/generation-engine.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/generation-engine.yaml");
        }
    }
}
