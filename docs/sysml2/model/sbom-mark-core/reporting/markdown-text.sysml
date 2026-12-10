package SbomMarkCore_MarkdownText {
    private import SoftwareItemMetadata::*;

    part def MarkdownText {
        doc /* Turns text that comes from an SBOM or a package into inert Markdown: one line, metacharacters escaped, code spans that the text cannot terminate, and links only for absolute http and https addresses. The source file is also compiled into the command-line tool. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Reporting/MarkdownText.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Reporting/MarkdownTextTests.cs");
            designFiles = ("docs/design/sbom-mark-core/reporting/markdown-text.md");
            verificationFiles = ("docs/verification/sbom-mark-core/reporting/markdown-text.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/reporting/markdown-text.yaml");
        }
    }
}
