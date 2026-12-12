package SbomMarkCore_DecorationFileReader {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_PackageUrl::*;
    private import SbomMarkCore_LicenseExpression::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def DecorationFileReader {
        doc /* Reads a decoration file under the strict YAML profile (scalars are strings, no anchors, aliases, tags, merge keys, complex keys, duplicate keys or several documents), substitutes variables inside parsed scalar values, and validates the file against schema v1. Reads the JSON variable files (a flat object or a VersionMark capture). Includes the public SbomDecoration entry point. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Decoration/DecorationFileReader.cs", "src/DemaConsulting.SbomMark/Decoration/DecorationValidator.cs", "src/DemaConsulting.SbomMark/Decoration/DecorationData.cs", "src/DemaConsulting.SbomMark/Decoration/YamlNodes.cs", "src/DemaConsulting.SbomMark/Decoration/VariableFileReader.cs", "src/DemaConsulting.SbomMark/Decoration/sbommark-decoration-1.schema.json", "src/DemaConsulting.SbomMark/Api/SbomDecoration.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Decoration/DecorationFileReaderTests.cs", "test/DemaConsulting.SbomMark.Tests/Decoration/VariableFileReaderTests.cs");
            designFiles = ("docs/design/sbom-mark-core/decoration/decoration-file-reader.md");
            verificationFiles = ("docs/verification/sbom-mark-core/decoration/decoration-file-reader.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/decoration/decoration-file-reader.yaml");
        }
    }

    // The YAML parsing events with source marks
    dependency DecorationFileReader to YamlDotNet;

    // Canonical purls, license expression parsing and hash validation
    dependency DecorationFileReader to PackageUrl;
    dependency DecorationFileReader to LicenseExpression;
    dependency DecorationFileReader to ContentHashes;

    // Coded diagnostics with fixed severity
    dependency DecorationFileReader to SbomDiagnostic;

    // Argument guards on netstandard2.0
    dependency DecorationFileReader to Polyfill;
}
