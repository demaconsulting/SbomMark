package SbomMarkCore_ContentSniffer {
    private import SoftwareItemMetadata::*;

    part def ContentSniffer {
        doc /* Classifies a file as executable, archive or structured from its first bytes, offline and deterministically. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/ContentSniffer.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/GenerationUnitTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/content-sniffer.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/content-sniffer.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/content-sniffer.yaml");
        }
    }
}
