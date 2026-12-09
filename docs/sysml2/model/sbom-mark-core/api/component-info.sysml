package SbomMarkCore_ComponentInfo {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_LicenseExpression::*;
    private import SbomMarkCore_SbomModel::*;

    part def ComponentInfo {
        doc /* The read-only view of one component: the NTIA elements and the depended-on components as shared references. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Api/ComponentInfo.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Api/ComponentInfoTests.cs");
            designFiles = ("docs/design/sbom-mark-core/api/component-info.md");
            verificationFiles = ("docs/verification/sbom-mark-core/api/component-info.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/api/component-info.yaml");
        }
    }

    // Projects a model component and its license values
    dependency ComponentInfo to SbomModel;
    dependency ComponentInfo to LicenseExpression;
}
