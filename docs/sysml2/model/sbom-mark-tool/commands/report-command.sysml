package SbomMarkTool_ReportCommand {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_SbomMarkLibrary::*;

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
}
