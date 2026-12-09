package SbomMarkTool_HelpCommand {
    private import SoftwareItemMetadata::*;

    part def HelpCommand {
        doc /* Built-in help command: answers the help verb from the help cards embedded in the assembly. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Cli/HelpCommand.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Cli/HelpCommandTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/cli/help-command.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/cli/help-command.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/cli/help-command.yaml");
        }
    }

    // Serves the help command from the cards embedded in the assembly
    dependency HelpCommand to OtsDependencies::HelpCards;
}
