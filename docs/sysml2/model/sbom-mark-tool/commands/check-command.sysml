package SbomMarkTool_CheckCommand {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_MarkdownText::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomDocument::*;
    private import SbomMarkTool_Context::*;
    private import SbomMarkTool_GenerateCommand::*;
    private import SbomMarkTool_PathHelpers::*;

    part def CheckCommand {
        doc /* The check command: checks an SBOM against conformance profiles and a license policy, prints the findings (and the information about skipped components that do not ship, unless --include-excluded) and exits with 1 on findings at or above --fail-on, except the upstream data-quality warning SBM7308, which --upstream-conformance (warn by default) leaves a warning that does not fail the check; it applies only the waivers that its caller gives it (--waive and the waivers of --decoration files, parsed by the code that it shares with the generate command), prints the waived findings apart from the findings and does not count them, and shows the waivers that the SBOM records as recorded and not applied without changing a finding (decision D82). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Commands/CheckCommand.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/CheckCommandTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/CheckCommandWaiverTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/CheckFixtures.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands/check-command.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands/check-command.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands/check-command.yaml");
        }
    }

    // Reads the options and writes the output and the diagnostics
    dependency CheckCommand to Context;

    // Creates the folder of the report file
    dependency CheckCommand to PathHelpers;

    // Loads the SBOM and checks it through the public API
    dependency CheckCommand to SbomDocument;
    dependency CheckCommand to SbomDiagnostic;

    // Writes the check report as inert Markdown; the tool compiles the source file of this unit
    dependency CheckCommand to MarkdownText;

    // The summary counts and the lines of ConformanceReport, and the waiver and decoration options of CommandOptions
    dependency CheckCommand to GenerateCommand;
}
