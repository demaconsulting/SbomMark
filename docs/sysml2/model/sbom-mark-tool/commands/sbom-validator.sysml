package SbomMarkTool_SbomValidator {
    private import SoftwareItemMetadata::*;
    private import SbomMarkTool_SchemaValidator::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def SbomValidator {
        doc /* The entry point of the validate command for validating a CycloneDX or SPDX JSON file or stream against the official JSON schema of its format and version: reads at most 16 MiB, detects the format from the content by the rules of the core library (which the tool repeats, because it uses only the public API), hands the text to the SchemaValidator unit and returns an SbomValidationResult whose findings are SBM8001 (at most 100, with the total count), SBM8002, SBM8003 and SBM1002 to SBM1004; a missing file is a FileNotFoundException. A unit of the tool: the core library does not contain it. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Commands/SbomValidator.cs", "src/DemaConsulting.SbomMark.Tool/Commands/SbomValidationResult.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/SbomValidatorTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands/sbom-validator.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands/sbom-validator.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands/sbom-validator.yaml");
        }
    }

    // Applies the schema of the detected format and version
    dependency SbomValidator to SchemaValidator;

    // Uses the format family of the public API
    dependency SbomValidator to SbomDiagnostic;
}
