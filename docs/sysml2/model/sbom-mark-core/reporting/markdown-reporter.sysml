package SbomMarkCore_MarkdownReporter {
    private import SoftwareItemMetadata::*;

    part def MarkdownReporter {
        doc /* Renders the neutral model as the Markdown dependency report and the version-free third-party notices, with the graph questions of ReportGraph and the embedded standard license texts of StandardLicenseTexts. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Reporting/MarkdownReporter.cs", "src/DemaConsulting.SbomMark/Reporting/ReportGraph.cs", "src/DemaConsulting.SbomMark/Reporting/StandardLicenseTexts.cs", "src/DemaConsulting.SbomMark/Reporting/MarkdownText.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Reporting/MarkdownReporterTests.cs", "test/DemaConsulting.SbomMark.Tests/Reporting/MarkdownTextTests.cs");
            designFiles = ("docs/design/sbom-mark-core/reporting/markdown-reporter.md");
            verificationFiles = ("docs/verification/sbom-mark-core/reporting/markdown-reporter.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/reporting/markdown-reporter.yaml");
        }
    }
}
