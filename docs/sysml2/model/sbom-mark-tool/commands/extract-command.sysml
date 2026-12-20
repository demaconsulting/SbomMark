package SbomMarkTool_ExtractCommand {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_NupkgSbom::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkTool_Context::*;
    private import SbomMarkTool_GenerateCommand::*;

    part def ExtractCommand {
        doc /* The extract command: writes the SBOMs of a final package as standalone files that carry the package hash; --namespace-base sets the namespace base of the SPDX file, else it keeps the base of the embedded document. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Commands/ExtractCommand.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/ExtractCommandTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands/extract-command.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands/extract-command.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands/extract-command.yaml");
        }
    }

    // Reads the options and writes the output and the diagnostics
    dependency ExtractCommand to Context;

    // Parses the --format value with the parser of the generate command
    dependency ExtractCommand to GenerateCommand;

    // Extracts the sidecar files through the public API (SbomFormat belongs to the SbomDiagnostic unit)
    dependency ExtractCommand to NupkgSbom;
    dependency ExtractCommand to SbomDiagnostic;
}
