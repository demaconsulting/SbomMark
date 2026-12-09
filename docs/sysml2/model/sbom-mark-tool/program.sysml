package SbomMarkTool_Program {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_SbomMarkLibrary::*;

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

    dependency Program to SbomMarkLibrary;
}
