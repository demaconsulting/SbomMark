package SbomMarkTool_VerifyCommand {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_NupkgSbom::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomDocument::*;
    private import SbomMarkTool_Context::*;

    part def VerifyCommand {
        doc /* The verify command: checks that the SBOMs of a package still describe its payload, prints the findings and exits with 1 on an error finding. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Commands/VerifyCommand.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/VerifyCommandTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands/verify-command.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands/verify-command.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands/verify-command.yaml");
        }
    }

    // Reads the options and writes the output and the diagnostics
    dependency VerifyCommand to Context;

    // Verifies the package through the public API
    dependency VerifyCommand to NupkgSbom;
    dependency VerifyCommand to SbomDocument;
    dependency VerifyCommand to SbomDiagnostic;
}
