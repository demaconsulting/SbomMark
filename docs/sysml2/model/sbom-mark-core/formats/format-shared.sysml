package SbomMarkCore_FormatShared {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_LicenseExpression::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomModel::*;

    part def FormatShared {
        doc /* The helpers that the readers, the writers and the format models of the Formats subsystem share: the property names and values that they exchange, the text conversions and the reporting of unmapped data, the mapping of the SPDX relationship types, the allocation of unique element keys, the converter bases of the enumerated values, the read type descriptions that refuse a null array element, the JSON helpers of the extension bags and the SPDX annotations that record the conformance waivers of a component (WaiverAnnotations, decision D82). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Formats/FormatShared.cs", "src/DemaConsulting.SbomMark/Formats/WaiverAnnotations.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Formats/FormatSharedTests.cs", "test/DemaConsulting.SbomMark.Tests/Formats/WaiverRoundTripTests.cs");
            designFiles = ("docs/design/sbom-mark-core/formats/format-shared.md");
            verificationFiles = ("docs/verification/sbom-mark-core/formats/format-shared.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/formats/format-shared.yaml");
        }
    }

    // Converts loaded licenses, reads relationship kinds and scopes and reports the unmapped data of a model
    dependency FormatShared to SbomModel;
    dependency FormatShared to LicenseExpression;

    // Reports repeated references, invalid licenses and unmapped data
    dependency FormatShared to SbomDiagnostic;
}
