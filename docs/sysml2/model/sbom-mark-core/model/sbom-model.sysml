package SbomMarkCore_SbomModel {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_LicenseExpression::*;

    part def SbomModel {
        doc /* The root of the neutral SBOM model and its element types: components, files, relationships, parties, creation information, BSI attributes and completeness, the codec that holds the conformance waivers of a component as properties (WaiverProperties, decision D82), and the license text of a listed license that belongs to the component that has it (entry named by the identifier and the hash of the text, property sbommark:licenseText, decision D84). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Model/SbomModel.cs", "src/DemaConsulting.SbomMark/Model/ExtensionBag.cs", "src/DemaConsulting.SbomMark/Model/Component.cs", "src/DemaConsulting.SbomMark/Model/ElementKinds.cs", "src/DemaConsulting.SbomMark/Model/Completeness.cs", "src/DemaConsulting.SbomMark/Model/FormatId.cs", "src/DemaConsulting.SbomMark/Model/Party.cs", "src/DemaConsulting.SbomMark/Model/CreationInfo.cs", "src/DemaConsulting.SbomMark/Model/BsiClass.cs", "src/DemaConsulting.SbomMark/Model/WaiverProperties.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Model/SbomModelTests.cs", "test/DemaConsulting.SbomMark.Tests/Model/WaiverPropertiesTests.cs");
            designFiles = ("docs/design/sbom-mark-core/model/sbom-model.md");
            verificationFiles = ("docs/verification/sbom-mark-core/model/sbom-model.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/model/sbom-model.yaml");
        }
    }

    // Components and files hold license values and content hashes
    dependency SbomModel to LicenseExpression;
    dependency SbomModel to ContentHashes;
}
