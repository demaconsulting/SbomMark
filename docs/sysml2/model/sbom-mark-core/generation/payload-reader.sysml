package SbomMarkCore_PayloadReader {
    private import SoftwareItemMetadata::*;

    part def PayloadReader {
        doc /* Reads the payload of a .nupkg: applies the exclusion list and the path safety rules, hashes and classifies each file, and reads the nuspec and the license file. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/PayloadReader.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/GenerationUnitTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/payload-reader.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/payload-reader.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/payload-reader.yaml");
        }
    }
}
