package SbomMarkCore_JsonOutput {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    part def JsonOutput {
        doc /* Normalizes the JSON text of both writers to deterministic bytes: LF line endings, one final newline, UTF-8 without a byte order mark. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Formats/JsonOutput.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Formats/JsonOutputTests.cs");
            designFiles = ("docs/design/sbom-mark-core/formats/json-output.md");
            verificationFiles = ("docs/verification/sbom-mark-core/formats/json-output.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/formats/json-output.yaml");
        }
    }

    // Argument guards on netstandard2.0
    dependency JsonOutput to Polyfill;
}
