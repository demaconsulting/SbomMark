package SbomMarkCore_ModelOrdering {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_PackageUrl::*;
    private import SbomMarkCore_SbomModel::*;

    part def ModelOrdering {
        doc /* The canonical form of a model: trimmed values, merged NuGet case variants, canonical purls and the ordinal order. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Model/ModelOrdering.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Model/ModelOrderingTests.cs");
            designFiles = ("docs/design/sbom-mark-core/model/model-ordering.md");
            verificationFiles = ("docs/verification/sbom-mark-core/model/model-ordering.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/model/model-ordering.yaml");
        }
    }

    // Canonicalizes the model and its purls
    dependency ModelOrdering to SbomModel;
    dependency ModelOrdering to PackageUrl;

    // Records and argument guards on netstandard2.0
    dependency ModelOrdering to Polyfill;
}
