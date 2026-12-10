package SbomMarkCore_CycloneDxJsonModel {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_FormatShared::*;

    part def CycloneDxJsonModel {
        doc /* SbomMark's own data types of CycloneDX JSON (decision D29), authored from the official CycloneDX 1.6 JSON schema, with their source-generated serialization context and value converters; members it does not declare are kept with their raw JSON. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Formats/CycloneDxJsonModel.cs", "src/DemaConsulting.SbomMark/Formats/CycloneDxJsonContext.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Formats/CycloneDxJsonModelTests.cs");
            designFiles = ("docs/design/sbom-mark-core/formats/cyclone-dx-json-model.md");
            verificationFiles = ("docs/verification/sbom-mark-core/formats/cyclone-dx-json-model.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/formats/cyclone-dx-json-model.yaml");
        }
    }

    // Language support on netstandard2.0
    dependency CycloneDxJsonModel to Polyfill;

    // Uses the shared property names, conversions and helpers of the formats
    dependency CycloneDxJsonModel to FormatShared;
}
