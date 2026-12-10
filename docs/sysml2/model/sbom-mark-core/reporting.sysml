package SbomMarkCore_ReportingSubsystem {
    public import SbomMarkCore_MarkdownReporter::*;
    public import SbomMarkCore_MarkdownText::*;
    private import SoftwareItemMetadata::*;

    part def ReportingSubsystem {
        doc /* The Markdown dependency report and the version-free third-party notices generated from an SBOM, with options for heading depth, grouping, direct or transitive dependencies and build-time components. Units: MarkdownReporter and MarkdownText. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Reporting/ReportingSubsystemTests.cs", "test/DemaConsulting.SbomMark.Tests/Reporting/ReportTestSupport.cs", "test/DemaConsulting.SbomMark.Tests/Reporting/GoldenFiles.cs");
            designFiles = ("docs/design/sbom-mark-core/reporting.md");
            verificationFiles = ("docs/verification/sbom-mark-core/reporting.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/reporting.yaml");
        }

        part markdownReporter : MarkdownReporter;
        part markdownText : MarkdownText;
    }
}
