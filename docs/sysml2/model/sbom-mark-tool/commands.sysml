package SbomMarkTool_CommandsSubsystem {
    public import SbomMarkTool_GenerateCommand::*;
    public import SbomMarkTool_ReportCommand::*;
    public import SbomMarkTool_CheckCommand::*;
    public import SbomMarkTool_ValidateCommand::*;
    public import SbomMarkTool_SbomValidator::*;
    public import SbomMarkTool_SchemaValidator::*;
    public import SbomMarkTool_VerifyCommand::*;
    public import SbomMarkTool_ExtractCommand::*;
    private import SoftwareItemMetadata::*;

    part def CommandsSubsystem {
        doc /* The SBOM commands of the tool: generate, check, report, validate, verify and extract, each a thin caller of the public API of SbomMarkCore, and the SbomValidator and SchemaValidator units behind validate, which hold the official JSON schemas and the NJsonSchema engine that only the tool carries. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/CommandsSubsystemTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/VerifyExtractSubsystemTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/PackageTools.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands.yaml");
        }

        part generateCommand : GenerateCommand;
        part reportCommand : ReportCommand;
        part checkCommand : CheckCommand;
        part validateCommand : ValidateCommand;
        part sbomValidator : SbomValidator;
        part schemaValidator : SchemaValidator;
        part verifyCommand : VerifyCommand;
        part extractCommand : ExtractCommand;
    }
}
