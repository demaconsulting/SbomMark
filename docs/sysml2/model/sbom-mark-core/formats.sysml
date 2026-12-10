package SbomMarkCore_FormatsSubsystem {
    public import SbomMarkCore_FormatDetector::*;
    public import SbomMarkCore_FormatRegistry::*;
    public import SbomMarkCore_CycloneDxWriter::*;
    public import SbomMarkCore_CycloneDxReader::*;
    public import SbomMarkCore_SpdxWriter::*;
    public import SbomMarkCore_SpdxReader::*;
    public import SbomMarkCore_JsonOutput::*;
    public import SbomMarkCore_CycloneDxJsonModel::*;
    public import SbomMarkCore_SpdxJsonModel::*;
    public import SbomMarkCore_FormatShared::*;
    private import SoftwareItemMetadata::*;

    part def FormatsSubsystem {
        doc /* The SBOM file formats: format detection, the registry of the format adapters, the CycloneDX 1.6 and SPDX 2.3 writers, the CycloneDX 1.4 to 1.6 and SPDX 2.2 and 2.3 readers, SbomMark's own CycloneDX and SPDX JSON data types (decision D29), the shared helpers of the readers, writers and models, and the byte normalization. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Formats/FormatsSubsystemTests.cs", "test/DemaConsulting.SbomMark.Tests/Formats/FormatsTestSupport.cs");
            designFiles = ("docs/design/sbom-mark-core/formats.md");
            verificationFiles = ("docs/verification/sbom-mark-core/formats.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/formats.yaml");
        }

        part formatDetector : FormatDetector;
        part formatRegistry : FormatRegistry;
        part cycloneDxWriter : CycloneDxWriter;
        part cycloneDxReader : CycloneDxReader;
        part spdxWriter : SpdxWriter;
        part spdxReader : SpdxReader;
        part jsonOutput : JsonOutput;
        part cycloneDxJsonModel : CycloneDxJsonModel;
        part spdxJsonModel : SpdxJsonModel;
        part formatShared : FormatShared;
    }
}
