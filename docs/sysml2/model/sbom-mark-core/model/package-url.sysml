package SbomMarkCore_PackageUrl {
    private import SoftwareItemMetadata::*;

    part def PackageUrl {
        doc /* The package URL parser with per-type canonicalization, the case-insensitive NuGet identity key, and the one resolver of a purl: reference (issue 105, decision D83): FindByPurl names an element by its full package URL with the qualifiers and the subpath, accepts a reference without both only when exactly one element has that identity, and reports several as ambiguous with the candidates, so that waivers, relationship ends and the purl match of an override never choose a component by its position. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Model/PackageUrl.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Model/PackageUrlTests.cs");
            designFiles = ("docs/design/sbom-mark-core/model/package-url.md");
            verificationFiles = ("docs/verification/sbom-mark-core/model/package-url.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/model/package-url.yaml");
        }
    }
}
