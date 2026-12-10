package SbomMarkCore {
    public import SbomMarkCore_SbomMarkLibrary::*;
    public import SbomMarkCore_ApiSubsystem::*;
    public import SbomMarkCore_ModelSubsystem::*;
    public import SbomMarkCore_FormatsSubsystem::*;
    public import SbomMarkCore_GenerationSubsystem::*;
    public import SbomMarkCore_DecorationSubsystem::*;
    public import SbomMarkCore_PackagingSubsystem::*;
    public import SbomMarkCore_ConformanceSubsystem::*;
    public import SbomMarkCore_ReportingSubsystem::*;
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    doc
    /*
     * SbomMarkCore is the core library (package DemaConsulting.SbomMark): the engine that SbomMarkMsbuild and
     * SbomMarkTool share, and that other tools can embed. It exposes capabilities through a minimal public API
     * and is organized into eight subsystems (Api, Model, Formats, Generation, Decoration, Packaging,
     * Conformance, and Reporting). Api, Model, Formats, Generation, Reporting and the embedding unit of
     * Packaging are implemented (documents, formats, generation of the SBOM of a NuGet package, the Markdown
     * dependency report and notices, and embedding into a package); the others are designed for later pull requests. The scaffold's placeholder SbomMarkLibrary unit stays until the
     * core library implementation replaces it.
     */

    part def SbomMarkCoreSystem {
        doc /* The SbomMarkCore system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tests/IntegrationTests.cs", "test/DemaConsulting.SbomMark.Tests/Corpus/CorpusModels.cs", "test/DemaConsulting.SbomMark.Tests/Corpus/TestSupport.cs", "test/DemaConsulting.SbomMark.Tests/Generation/GenerationIntegrationTests.cs", "test/DemaConsulting.SbomMark.Tests/Packaging/PackagingSystemTests.cs");
            designFiles = ("docs/design/sbom-mark-core.md");
            verificationFiles = ("docs/verification/sbom-mark-core.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core.yaml");
        }

        part sbomMarkLibrary : SbomMarkLibrary;
        part api : ApiSubsystem;
        part model : ModelSubsystem;
        part formats : FormatsSubsystem;
        part generation : GenerationSubsystem;
        part decoration : DecorationSubsystem;
        part packaging : PackagingSubsystem;
        part conformance : ConformanceSubsystem;
        part reporting : ReportingSubsystem;
        part yamlDotNet : YamlDotNet;
        part polyfill : Polyfill;
        part fileScope : FileScope;
    }
}
