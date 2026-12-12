package SbomMarkCore_SpdxWriter {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_CycloneDxWriter::*;
    private import SbomMarkCore_LicenseExpression::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomIdentity::*;
    private import SbomMarkCore_SbomModel::*;
    private import SbomMarkCore_SpdxJsonModel::*;
    private import SbomMarkCore_SpdxLicenseList::*;
    private import SbomMarkCore_FormatShared::*;

    part def SpdxWriter {
        doc /* Writes the neutral model as SPDX 2.3 JSON natively through SbomMark's own SPDX JSON types, satisfying the SPDX semantic rules. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Formats/SpdxWriter.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Formats/SpdxWriterTests.cs", "test/DemaConsulting.SbomMark.Tests/Formats/SpdxLinkTypeTests.cs");
            designFiles = ("docs/design/sbom-mark-core/formats/spdx-writer.md");
            verificationFiles = ("docs/verification/sbom-mark-core/formats/spdx-writer.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/formats/spdx-writer.yaml");
        }
    }

    // Reads the model, its licenses, hashes and the license list version, and writes the namespace
    dependency SpdxWriter to SbomModel;
    dependency SpdxWriter to LicenseExpression;
    dependency SpdxWriter to SpdxLicenseList;
    dependency SpdxWriter to ContentHashes;
    dependency SpdxWriter to SbomIdentity;

    // Shares the timestamp and path helpers of the CycloneDX writer
    dependency SpdxWriter to CycloneDxWriter;

    // Reports dropped data
    dependency SpdxWriter to SbomDiagnostic;

    // Builds and serializes SbomMark's own SPDX JSON types
    dependency SpdxWriter to SpdxJsonModel;

    // Argument guards on netstandard2.0
    dependency SpdxWriter to Polyfill;

    // Uses the shared property names, conversions and helpers of the formats
    dependency SpdxWriter to FormatShared;
}
