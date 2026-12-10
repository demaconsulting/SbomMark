package SbomMarkCore_SpdxJsonModel {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_FormatShared::*;

    part def SpdxJsonModel {
        doc /* SbomMark's own data types of SPDX JSON (decision D29), authored from the official SPDX 2.3 JSON schema, with their source-generated serialization context and value converters; members it does not declare are kept with their raw JSON. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Formats/SpdxJsonModel.cs", "src/DemaConsulting.SbomMark/Formats/SpdxJsonContext.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Formats/SpdxJsonModelTests.cs");
            designFiles = ("docs/design/sbom-mark-core/formats/spdx-json-model.md");
            verificationFiles = ("docs/verification/sbom-mark-core/formats/spdx-json-model.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/formats/spdx-json-model.yaml");
        }
    }

    // Language support on netstandard2.0
    dependency SpdxJsonModel to Polyfill;

    // Uses the shared property names, conversions and helpers of the formats
    dependency SpdxJsonModel to FormatShared;
}
