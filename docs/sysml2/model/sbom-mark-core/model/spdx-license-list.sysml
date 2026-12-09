package SbomMarkCore_SpdxLicenseList {
    private import SoftwareItemMetadata::*;

    part def SpdxLicenseList {
        doc /* The embedded SPDX License List identifiers: case-insensitive lookup of licenses and exceptions with their canonical spelling and deprecation. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Model/SpdxLicenseList.cs", "src/DemaConsulting.SbomMark/Model/spdx-license-list.tsv");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Model/SpdxLicenseListTests.cs");
            designFiles = ("docs/design/sbom-mark-core/model/spdx-license-list.md");
            verificationFiles = ("docs/verification/sbom-mark-core/model/spdx-license-list.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/model/spdx-license-list.yaml");
        }
    }
}
