package SbomMarkCore_CycloneDxWriter {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_CycloneDxJsonModel::*;
    private import SbomMarkCore_LicenseExpression::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomIdentity::*;
    private import SbomMarkCore_SbomModel::*;
    private import SbomMarkCore_FormatShared::*;

    part def CycloneDxWriter {
        doc /* Writes the neutral model as CycloneDX 1.6 JSON natively, with the BSI fields and one coded warning per kind of dropped data. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Formats/CycloneDxWriter.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Formats/CycloneDxWriterTests.cs");
            designFiles = ("docs/design/sbom-mark-core/formats/cyclone-dx-writer.md");
            verificationFiles = ("docs/verification/sbom-mark-core/formats/cyclone-dx-writer.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/formats/cyclone-dx-writer.yaml");
        }
    }

    // Reads the model, its licenses and hashes, and writes the identity
    dependency CycloneDxWriter to SbomModel;
    dependency CycloneDxWriter to LicenseExpression;
    dependency CycloneDxWriter to ContentHashes;
    dependency CycloneDxWriter to SbomIdentity;

    // Reports dropped data
    dependency CycloneDxWriter to SbomDiagnostic;

    // Builds and serializes SbomMark's own CycloneDX JSON types
    dependency CycloneDxWriter to CycloneDxJsonModel;

    // Argument guards on netstandard2.0
    dependency CycloneDxWriter to Polyfill;

    // Uses the shared property names, conversions and helpers of the formats
    dependency CycloneDxWriter to FormatShared;
}
