package SbomMarkTool_Program {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_SbomMarkLibrary::*;
    private import SbomMarkTool_CheckCommand::*;
    private import SbomMarkTool_Context::*;
    private import SbomMarkTool_ExtractCommand::*;
    private import SbomMarkTool_GenerateCommand::*;
    private import SbomMarkTool_HelpCommand::*;
    private import SbomMarkTool_ReportCommand::*;
    private import SbomMarkTool_ValidateCommand::*;
    private import SbomMarkTool_Validation::*;
    private import SbomMarkTool_VerifyCommand::*;

    part def Program {
        doc /* Entry point and execution orchestrator. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Program.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/ProgramTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/program.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/program.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/program.yaml");
        }
    }

    // Reports the version of the library
    dependency Program to SbomMarkLibrary;

    // Answers the help command first, and reads the parsed flags of the invocation
    dependency Program to HelpCommand;
    dependency Program to Context;

    // Runs the self-validation, and dispatches the SBOM commands
    dependency Program to Validation;
    dependency Program to GenerateCommand;
    dependency Program to ReportCommand;
    dependency Program to CheckCommand;
    dependency Program to ValidateCommand;
    dependency Program to VerifyCommand;
    dependency Program to ExtractCommand;
}
