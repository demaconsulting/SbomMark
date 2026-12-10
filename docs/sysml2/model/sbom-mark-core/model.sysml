package SbomMarkCore_ModelSubsystem {
    public import SbomMarkCore_SbomModel::*;
    public import SbomMarkCore_ContentHashes::*;
    public import SbomMarkCore_LicenseExpression::*;
    public import SbomMarkCore_SpdxLicenseList::*;
    public import SbomMarkCore_PackageUrl::*;
    public import SbomMarkCore_SbomIdentity::*;
    public import SbomMarkCore_ModelOrdering::*;
    private import SoftwareItemMetadata::*;

    part def ModelSubsystem {
        doc /* The internal neutral SBOM model. Implemented units: SbomModel, ContentHashes, LicenseExpression, SpdxLicenseList, PackageUrl, SbomIdentity, ModelOrdering. Planned units, documented in the subsystem design until implemented: ExtensionBag, CanonicalProjection. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Model/ModelSubsystemTests.cs");
            designFiles = ("docs/design/sbom-mark-core/model.md");
            verificationFiles = ("docs/verification/sbom-mark-core/model.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/model.yaml");
        }

        part sbomModel : SbomModel;
        part contentHashes : ContentHashes;
        part licenseExpression : LicenseExpression;
        part spdxLicenseList : SpdxLicenseList;
        part packageUrl : PackageUrl;
        part sbomIdentity : SbomIdentity;
        part modelOrdering : ModelOrdering;
    }
}
