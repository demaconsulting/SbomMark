package SbomMarkTool_Context {
    private import SoftwareItemMetadata::*;

    part def Context {
        doc /* Command-line argument parser and I/O owner for one tool invocation. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Cli/Context.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Cli/ContextTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/cli/context.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/cli/context.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/cli/context.yaml");
        }
    }
}
