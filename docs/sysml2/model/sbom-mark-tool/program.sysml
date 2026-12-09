package SbomMarkTool_Program {
    private import SoftwareItemMetadata::*;

    part def Program {
        doc /* Entry point and execution orchestrator. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/SbomMark.Tool/Program.cs");
            testFiles = ("test/SbomMark.Tool.Tests/ProgramTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/program.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/program.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/program.yaml");
        }
    }
}
