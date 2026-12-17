package SbomMarkCore_LicenseResolver {
    private import SoftwareItemMetadata::*;

    part def LicenseResolver {
        doc /*         Resolves the license of a package from its nuspec: declared, concluded with its provenance, or NOASSERTION, with the actual text of license files, resolves the license of a project of the same build from the entry that the caller gave it, with the concluded license that the decorations of the entry state (decision D68), and applies the reviewed license conclusions of the caller (validated, matched by package id and by version or NuGet version range through ReviewedVersionRange, guarded by the declared license that was reviewed, with the provenance review, the reason and the reviewed declared license) to the finished model. */
        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/LicenseResolver.cs", "src/DemaConsulting.SbomMark/Generation/ReviewedVersionRange.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/LicenseResolverTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/ProjectLicenseTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/ReviewedVersionRangeTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/license-resolver.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/license-resolver.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/license-resolver.yaml");
        }
    }
}
