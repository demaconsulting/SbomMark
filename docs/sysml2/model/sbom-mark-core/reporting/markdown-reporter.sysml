package SbomMarkCore_MarkdownReporter {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_GenerationEngine::*;
    private import SbomMarkCore_MarkdownText::*;
    private import SbomMarkCore_SbomModel::*;

    part def MarkdownReporter {
        doc /* Renders the neutral model as the Markdown dependency report and the version-free third-party notices, with the graph questions of ReportGraph and the embedded standard license texts of StandardLicenseTexts; every untrusted text is written through MarkdownText. The notices print each distinct license text once with the components that use it, and a text that belongs to no component once as not attributed (decision D84). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Reporting/MarkdownReporter.cs", "src/DemaConsulting.SbomMark/Reporting/ReportGraph.cs", "src/DemaConsulting.SbomMark/Reporting/StandardLicenseTexts.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Reporting/MarkdownReporterTests.cs");
            designFiles = ("docs/design/sbom-mark-core/reporting/markdown-reporter.md");
            verificationFiles = ("docs/verification/sbom-mark-core/reporting/markdown-reporter.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/reporting/markdown-reporter.yaml");
        }
    }

    // Reads the model, its components, relationships and extracted licenses
    dependency MarkdownReporter to SbomModel;

    // Writes every untrusted text as inert Markdown
    dependency MarkdownReporter to MarkdownText;

    // Reads the names of the properties that generation records
    dependency MarkdownReporter to GenerationEngine;
}
