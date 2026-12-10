package SbomMarkTool_ExtractCommand {
    private import SoftwareItemMetadata::*;

    part def ExtractCommand {
        doc /* The extract command: writes the SBOMs of a final package as standalone files that carry the package hash. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Commands/ExtractCommand.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/ExtractCommandTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/PackageTools.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands/extract-command.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands/extract-command.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands/extract-command.yaml");
        }
    }
}