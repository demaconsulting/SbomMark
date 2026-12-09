package SbomMarkTool {
    public import SbomMarkTool_Program::*;
    public import SbomMarkTool_CliSubsystem::*;
    public import SbomMarkTool_SelfTestSubsystem::*;
    public import SbomMarkTool_UtilitiesSubsystem::*;
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    doc
    /*
     * SbomMark is a template .NET command-line application demonstrating
     * DemaConsulting's compliance/documentation tooling conventions.
     */

    part def SbomMarkToolSystem {
        doc /* The SbomMark system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = ("test/SbomMark.Tool.Tests/IntegrationTests.cs");
            designFiles = ("docs/design/sbom-mark-tool.md");
            verificationFiles = ("docs/verification/sbom-mark-tool.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool.yaml");
        }

        part program : Program;
        part cli : CliSubsystem;
        part selfTest : SelfTestSubsystem;
        part utilities : UtilitiesSubsystem;
        part helpCards : HelpCards;
        part testResults : TestResults;
    }
}
