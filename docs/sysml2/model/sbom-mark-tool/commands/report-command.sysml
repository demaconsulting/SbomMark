package SbomMarkTool_ReportCommand {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_SbomMarkLibrary::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomDocument::*;
    private import SbomMarkTool_Context::*;
    private import SbomMarkTool_PathHelpers::*;

    part def ReportCommand {
        doc /* The report command: writes the Markdown dependency report or third-party notices of an SBOM, or of the SBOM embedded in a package, through the public API of SbomMarkCore. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Commands/ReportCommand.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/ReportCommandTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands/report-command.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands/report-command.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands/report-command.yaml");
        }
    }

    dependency ReportCommand to SbomMarkLibrary;

    // Reads the options and writes the output and the diagnostics
    dependency ReportCommand to Context;

    // Creates the folder of an output file
    dependency ReportCommand to PathHelpers;

    // Loads the SBOM and writes the report and the notices through the public API
    dependency ReportCommand to SbomDocument;
    dependency ReportCommand to SbomDiagnostic;
}
