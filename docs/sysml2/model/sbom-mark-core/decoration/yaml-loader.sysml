package SbomMarkCore_YamlLoader {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    part def YamlLoader {
        doc /* Reads YAML text from untrusted authors into SbomMark's own tree of scalars, mappings and sequences within fixed bounds (64 levels of nesting; no alias expanded in the strict read of a decoration file; at most 100,000 alias-expanded nodes in the bounded load of a license policy file), with 1-based positions, and returns a text it cannot read as a failure. The only code of the library that references SharpYaml. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Decoration/YamlLoader.cs", "src/DemaConsulting.SbomMark/Decoration/YamlNodes.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Decoration/YamlLoaderTests.cs");
            designFiles = ("docs/design/sbom-mark-core/decoration/yaml-loader.md");
            verificationFiles = ("docs/verification/sbom-mark-core/decoration/yaml-loader.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/decoration/yaml-loader.yaml");
        }
    }

    // The parsing events, the bounded deserializer and the node tree, with the fixed limits
    dependency YamlLoader to SharpYaml;
}
