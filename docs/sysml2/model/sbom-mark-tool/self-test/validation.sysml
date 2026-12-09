package SbomMarkTool_Validation {
    private import SoftwareItemMetadata::*;

    part def Validation {
        doc /* Orchestrates the self-validation test suite and reports pass/fail results. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/SbomMark.Tool/SelfTest/Validation.cs");
            testFiles = ("test/SbomMark.Tool.Tests/SelfTest/ValidationTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/self-test/validation.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/self-test/validation.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/self-test/validation.yaml");
        }
    }

    // Writes the self-validation results as TRX or JUnit XML files
    dependency Validation to OtsDependencies::TestResults;
}
