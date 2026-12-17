package SbomMarkCore_DependencyGraphStage {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_DecorationEngine::*;
    private import SbomMarkCore_DependencyClassifier::*;
    private import SbomMarkCore_DetectorCombiner::*;
    private import SbomMarkCore_LicenseResolver::*;
    private import SbomMarkCore_PackageMetadataResolver::*;
    private import SbomMarkCore_PackageUrl::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomModel::*;

    part def DependencyGraphStage {
        doc /* The half of generation that the package engine and the folder engine share: classifies the dependency graph against the payload view of the subject, creates the components of packages, projects and unresolved dependencies, the payload files with their owners and the relationships, attributes the binaries that nothing owns, records the completeness statements and         carries the assembly hashes of the bundled first-party projects (decision D67), gives each project component the license of its own project when it is published in the same release, with the concluded license that its own decoration states (decision D68), and runs the detectors that merge after the classification and the combination of the plugin detections. */
        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/DependencyGraphStage.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/GenerationIntegrationTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/FolderGenerationTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/PackagesConfigDetectorTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/PayloadOwnershipTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/ProjectLicenseTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/dependency-graph-stage.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/dependency-graph-stage.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/dependency-graph-stage.yaml");
        }
    }

    // Classifies the nodes, and completes them with the payload files and the linkage
    dependency DependencyGraphStage to DependencyClassifier;

    // Joins the components of the plugin detectors to the model
    dependency DependencyGraphStage to DetectorCombiner;

    // Resolves the licenses of the packages, reads their metadata, and keeps the names that a decoration keeps
    dependency DependencyGraphStage to LicenseResolver;
    dependency DependencyGraphStage to PackageMetadataResolver;
    dependency DependencyGraphStage to DecorationEngine;

    // Builds the model with its package URLs, and reports coded diagnostics
    dependency DependencyGraphStage to SbomModel;
    dependency DependencyGraphStage to PackageUrl;
    dependency DependencyGraphStage to SbomDiagnostic;
}
