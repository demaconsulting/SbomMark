package SbomMarkTool_GenerateCommand {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_SbomMarkLibrary::*;
    private import SbomMarkCore_NupkgSbom::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomDocument::*;
    private import SbomMarkCore_SbomGenerator::*;
    private import SbomMarkTool_Context::*;
    private import SbomMarkTool_PathHelpers::*;

    part def GenerateCommand {
        doc /* The generate command: writes or embeds the CycloneDX and SPDX SBOMs of a .nupkg package or of a folder (including an MSI image, extracted by MsiImage), and writes its dependency report and notices, through the public API of SbomMarkCore,         binding the assets files of --assets to the target frameworks and runtime identifier of --framework and --runtime or of their own tfm= and rid= parts (decision D78), naming the SBOM files it writes with the --output-name pattern (decision D79, expanded and checked by OutputName), passing the reviewed license conclusions of --conclude-license, the licenses of the sibling projects of --project-license (with their decorations) and the upstream conformance setting of --upstream-conformance, and reporting the conformance of each profile as one summary line, the findings with --verbose, a JSON report (--conformance-report) and an opt-in gate (--conformance-fail-on, SBM7311) through ConformanceReport (decision D80), passing the conformance waivers of --waive and leaving the waived findings out of the counts and the gate while naming them in the summary, with --verbose and in the report (decision D82); it holds the ConformanceReport and the CommandOptions (--decoration, --variable, --variable-file and --waive) that the check command shares. */
        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Commands/GenerateCommand.cs", "src/DemaConsulting.SbomMark.Tool/Commands/CommandOptions.cs", "src/DemaConsulting.SbomMark.Tool/Commands/MsiImage.cs", "src/DemaConsulting.SbomMark.Tool/Commands/OutputName.cs", "src/DemaConsulting.SbomMark.Tool/Commands/ConformanceReport.cs", "src/DemaConsulting.SbomMark.Tool/Commands/sbommark-conformance-report-1.schema.json");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerateCommandTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerateCommandAssetsTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerateCommandOutputNameTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerateCommandConformanceTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerateCommandWaiverTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerateCommandEmbedTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerateCommandFolderTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerateCommandPackagesConfigTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerateCommandInputSbomTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerateCommandMsiTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerateCommandMsiImageTests.cs", "test/DemaConsulting.SbomMark.Tool.Tests/Commands/GenerationFixture.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands/generate-command.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands/generate-command.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands/generate-command.yaml");
        }
    }

    dependency GenerateCommand to SbomMarkLibrary;

    // Reads the options and writes the output and the diagnostics
    dependency GenerateCommand to Context;

    // Creates the folder of an output file
    dependency GenerateCommand to PathHelpers;

    // Generates, saves and embeds through the public API (SbomFormat belongs to the SbomDiagnostic unit)
    dependency GenerateCommand to SbomGenerator;
    dependency GenerateCommand to SbomDocument;
    dependency GenerateCommand to NupkgSbom;
    dependency GenerateCommand to SbomDiagnostic;
}
