package SbomMarkTool {
    public import SbomMarkTool_Program::*;
    public import SbomMarkTool_CliSubsystem::*;
    public import SbomMarkTool_CommandsSubsystem::*;
    public import SbomMarkTool_SelfTestSubsystem::*;
    public import SbomMarkTool_UtilitiesSubsystem::*;
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    doc
    /*
     * SbomMarkTool is the command-line tool (package DemaConsulting.SbomMark.Tool, command sbommark). It is
     * organized into four subsystems (Cli, Commands, SelfTest, and Utilities) and one top-level unit (Program),
     * and calls SbomMarkCore through its public API.
     */

    part def SbomMarkToolSystem {
        doc /* The SbomMarkTool system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/IntegrationTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/VerifyExtractIntegrationTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Runner.cs", "test/DemaConsulting.SbomMark.Tool.Tests/AssemblyInfo.cs");
            designFiles = ("docs/design/sbom-mark-tool.md");
            verificationFiles = ("docs/verification/sbom-mark-tool.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool.yaml");
        }

        part program : Program;
        part cli : CliSubsystem;
        part commands : CommandsSubsystem;
        part selfTest : SelfTestSubsystem;
        part utilities : UtilitiesSubsystem;
        part helpCards : HelpCards;
        part testResults : TestResults;
        part nJsonSchema : NJsonSchema;
    }
}
