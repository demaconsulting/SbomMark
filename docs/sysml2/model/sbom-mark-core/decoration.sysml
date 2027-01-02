package SbomMarkCore_DecorationSubsystem {
    public import SbomMarkCore_DecorationFileReader::*;
    public import SbomMarkCore_DecorationEngine::*;
    public import SbomMarkCore_YamlLoader::*;
    private import SoftwareItemMetadata::*;

    part def DecorationSubsystem {
        doc /* The decoration engine: reads the versioned decoration file under a strict YAML profile and applies its components, overrides, relationships and conformance waivers to an SBOM. Implemented units: DecorationFileReader, DecorationEngine and YamlLoader, the only unit that parses YAML. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Decoration/DecorationSubsystemTests.cs", "test/DemaConsulting.SbomMark.Tests/Decoration/DecorationGenerationTests.cs", "test/DemaConsulting.SbomMark.Tests/Decoration/DecorationWaiverTests.cs");
            designFiles = ("docs/design/sbom-mark-core/decoration.md");
            verificationFiles = ("docs/verification/sbom-mark-core/decoration.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/decoration.yaml");
        }

        part decorationFileReader : DecorationFileReader;
        part decorationEngine : DecorationEngine;
        part yamlLoader : YamlLoader;
    }
}
