package SbomMarkCore_DecorationFileReader {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_YamlLoader::*;
    private import SbomMarkCore_PackageUrl::*;
    private import SbomMarkCore_LicenseExpression::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_WaiverEngine::*;

    part def DecorationFileReader {
        doc /* Reads a decoration file under the strict YAML profile (scalars are strings, no anchors, aliases, tags, merge keys, complex keys, duplicate keys or several documents), substitutes variables inside parsed scalar values, and validates the file against schema v1, including the list of conformance waivers (decision D82). Reads the JSON variable files (a flat object or a VersionMark capture). Includes the public SbomDecoration entry point. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Decoration/DecorationFileReader.cs", "src/DemaConsulting.SbomMark/Decoration/DecorationValidator.cs", "src/DemaConsulting.SbomMark/Decoration/DecorationData.cs", "src/DemaConsulting.SbomMark/Decoration/VariableFileReader.cs", "src/DemaConsulting.SbomMark/Decoration/sbommark-decoration-1.schema.json", "src/DemaConsulting.SbomMark/Api/SbomDecoration.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Decoration/DecorationFileReaderTests.cs", "test/DemaConsulting.SbomMark.Tests/Decoration/VariableFileReaderTests.cs", "test/DemaConsulting.SbomMark.Tests/Decoration/DecorationWaiverTests.cs");
            designFiles = ("docs/design/sbom-mark-core/decoration/decoration-file-reader.md");
            verificationFiles = ("docs/verification/sbom-mark-core/decoration/decoration-file-reader.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/decoration/decoration-file-reader.yaml");
        }
    }

    // The strict YAML tree, the problems and the failure of the text
    dependency DecorationFileReader to YamlLoader;

    // Canonical purls, license expression parsing and hash validation
    dependency DecorationFileReader to PackageUrl;
    dependency DecorationFileReader to LicenseExpression;
    dependency DecorationFileReader to ContentHashes;

    // The rule of a waiver must be one that can be waived
    dependency DecorationFileReader to WaiverEngine;

    // Coded diagnostics with fixed severity
    dependency DecorationFileReader to SbomDiagnostic;
}
