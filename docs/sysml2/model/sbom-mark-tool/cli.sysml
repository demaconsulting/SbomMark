package SbomMarkTool_CliSubsystem {
    public import SbomMarkTool_Context::*;
    public import SbomMarkTool_HelpCommand::*;
    private import SoftwareItemMetadata::*;

    part def CliSubsystem {
        doc /* Command-line argument parsing, output-channel management, exit-code tracking, and the built-in help command. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Cli/CliSubsystemTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/cli.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/cli.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/cli.yaml");
        }

        part context : Context;
        part helpCommand : HelpCommand;
    }
}
