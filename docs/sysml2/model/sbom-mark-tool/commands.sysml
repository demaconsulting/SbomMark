package SbomMarkTool_CommandsSubsystem {
    public import SbomMarkTool_GenerateCommand::*;
    public import SbomMarkTool_ReportCommand::*;
    public import SbomMarkTool_CheckCommand::*;
    private import SoftwareItemMetadata::*;

    part def CommandsSubsystem {
        doc /* The SBOM commands of the tool: generate, check and report, each a thin caller of the public API of SbomMarkCore. Planned units, documented in the subsystem design until implemented: VerifyCommand, ExtractCommand. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/CommandsSubsystemTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands.yaml");
        }

        part generateCommand : GenerateCommand;
        part reportCommand : ReportCommand;
        part checkCommand : CheckCommand;
    }
}
