package SbomMarkTool_ValidateCommand {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomDocument::*;
    private import SbomMarkTool_SbomValidator::*;
    private import SbomMarkTool_Context::*;

    part def ValidateCommand {
        doc /* The validate command: validates SBOM files against the official JSON schemas of their formats (CycloneDX 1.4 to 1.7, SPDX 2.2 and 2.3) without a network, prints one result per file with the violations, optionally checks a valid file against conformance profiles, and exits with 0 (valid), 1 (invalid) or 2 (usage error, found before any file is validated). It is the command word, not the self-test flag --validate. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Commands/ValidateCommand.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/ValidateCommandTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands/validate-command.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands/validate-command.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands/validate-command.yaml");
        }
    }

    // Reads the options and writes the output and the diagnostics
    dependency ValidateCommand to Context;

    // Validates each file through the SbomValidator unit of the tool, and checks the valid ones against the profiles through the public API
    dependency ValidateCommand to SbomValidator;
    dependency ValidateCommand to SbomDocument;
    dependency ValidateCommand to SbomDiagnostic;
}
