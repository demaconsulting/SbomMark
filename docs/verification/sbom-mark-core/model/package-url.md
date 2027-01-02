### PackageUrl

#### Verification Approach

`PackageUrl` is verified with unit tests defined in `PackageUrlTests.cs`. The tests parse purl text with `Parse` and
`TryParse` and compare the canonical text, the identity key and the decoded parts with the expected values. The unit
has no dependencies beyond the .NET BCL, so no mocking or test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `github` purls are rendered with a lowercase type, namespace and name, and the version keeps its case.
- NuGet purls keep the case of the name, and case variants of one NuGet package have the same lowercase `Key`.
- Text without the `pkg` scheme, without a name, with an invalid type, with an empty version, or null is rejected, and
  `Parse` throws `FormatException`.
- Qualifiers are rendered with lowercase keys in ordinal order, empty qualifiers are dropped, parts are
  percent-encoded the same way every time, and the subpath is kept.
- `SameIdentity` gives true for two purl texts that differ only in qualifiers or subpath, and false for null or invalid
  text (decision D82); it is exercised through the purl references of the waivers, by the scenarios of *WaiverEngine
  Verification* and *DecorationEngine Verification*.

#### Test Scenarios

**PackageUrl_Parse_GithubMixedCase_Lowercased**: `pkg:GitHub/DemaConsulting/SbomMark@v1.0.0` is parsed; the canonical
text is `pkg:github/demaconsulting/sbommark@v1.0.0`. This scenario is tested by
`PackageUrl_Parse_GithubMixedCase_Lowercased`.

**PackageUrl_Key_NuGetCaseVariants_Equal**: `pkg:nuget/YamlDotNet@16.3.0` and `pkg:nuget/yamldotnet@16.3.0` are
parsed; the canonical texts differ (the first keeps `YamlDotNet`), while both keys equal
`pkg:nuget/yamldotnet@16.3.0`. This scenario is tested by `PackageUrl_Key_NuGetCaseVariants_Equal`.

**PackageUrl_Parse_Invalid_Fails**: An `https` address, `pkg:nuget` without a name, a type that starts with a digit, a
purl with an empty version and null text all fail `TryParse`, and `Parse` throws `FormatException` for `not a purl`.
This scenario is tested by `PackageUrl_Parse_Invalid_Fails`.

**PackageUrl_Parse_QualifiersAndEncoding_Canonical**: A NuGet purl with an encoded `+` in the version, unsorted
mixed-case qualifier keys, an empty qualifier and a subpath is parsed; the canonical text is
`pkg:nuget/Foo@1.0.0%2B5?b=2&title=hello%20world#lib/net10.0`, the decoded version is `1.0.0+5`, and the decoded
`title` qualifier is `hello world`. This scenario is tested by `PackageUrl_Parse_QualifiersAndEncoding_Canonical`.

**PackageUrl_TryParse_EncodedDotSubpathSegment_Discarded**: `pkg:npm/a@1.0.0#b/%2E/c/%2e%2E/d` is parsed; the segments
that decode to `.` and `..` are discarded, the subpath is `b`, `c`, `d`, the canonical text is `pkg:npm/a@1.0.0#b/c/d`,
and it parses again to the same text and key. This scenario is tested by
`PackageUrl_TryParse_EncodedDotSubpathSegment_Discarded`.
