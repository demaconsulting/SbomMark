package SbomMarkCore_SbomIdentity {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_SbomModel::*;

    part def SbomIdentity {
        doc /* The document identity: RFC 9562 UUIDv5, the derived identity of generated documents, the random opt-in, the revision identity of loaded documents, and the revision digest (RFC 8785 canonical JSON). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Model/SbomIdentity.cs", "src/DemaConsulting.SbomMark/Model/RevisionDigest.cs", "src/DemaConsulting.SbomMark/Model/SpanText.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Model/SbomIdentityTests.cs");
            designFiles = ("docs/design/sbom-mark-core/model/sbom-identity.md");
            verificationFiles = ("docs/verification/sbom-mark-core/model/sbom-identity.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/model/sbom-identity.yaml");
        }
    }

    // Reads the subject, artifact type and source identity, and formats UUID bytes as hexadecimal
    dependency SbomIdentity to SbomModel;
    dependency SbomIdentity to ContentHashes;

    // Records and argument guards on netstandard2.0
    dependency SbomIdentity to Polyfill;
}
