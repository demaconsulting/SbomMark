### PackageMetadataResolver

#### Verification Approach

`PackageMetadataResolver` and its helper `NuspecInfo` are verified with unit tests in
`Generation/PackageMetadataResolverTests.cs`. The tests use a package cache that the `PackageFixture` writes (a package
folder with a nuspec and a `.nupkg.metadata`), and the real `NuspecInfo`. The nuspec parser is also exercised by every
other test that reads a nuspec. Nothing is mocked. The confined reads of the files of a package folder
(`ConfinedFiles`) and the choice of the package folders (`PackageFolderTrust`) have their own verification (see
*ConfinedFiles Verification* and *PackageFolderTrust Verification*).

#### Test Environment

N/A - standard test environment. The package cache is created in a temporary folder and deleted after the test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A cached package resolves with its nuspec and source feed; a package that is not in any folder resolves to nothing.
- The distribution URL and the file name are in the lowercase flat container form.
- A file path that leaves the package folder is not read.
- Comma-separated authors are normalized to a comma-and-space list without invisible characters, a single author is
  unchanged, and a text without a name gives nothing.
- The `include` and `exclude` of a nuspec dependency decide whether a compile, runtime or native asset flows to the
  consumer: the NuGet default exclude of Build and Analyzers does not make a dependency build-only, and a package that
  two groups list flows when any group says so (decision D69).
- The package types of a nuspec are read as trimmed names, each once without regard to case, and only the package type
  `DotnetTool`, in any letter case, makes a package a .NET tool (decision D76).

#### Test Scenarios

**NuspecInfo_Parse_PackageTypes_ReadsNames**: A nuspec without package types, with an empty element, with one or
several package types (a name with blanks, a repeated name in another letter case, an entry without a name, a version
attribute) and with the types `Dependency`, `Template` or `MSBuildSdk` gives the expected names, and only `DotnetTool`
(in any letter case) makes `IsDotnetTool` true. This scenario is tested by the test of the same name (a theory).

**PackageMetadataResolver_Resolve_CachedPackage_ReadsNuspecAndSource**: A package `Some.Pkg` from a private feed is
resolved; its nuspec authors are `Someone`, it is not from nuget.org, a library with another path resolves to null, the
file name is `some.pkg.1.2.3.nupkg` and the distribution URL is
`https://api.nuget.org/v3-flatcontainer/some.pkg/1.2.3/some.pkg.1.2.3.nupkg`. This scenario is tested by
`PackageMetadataResolver_Resolve_CachedPackage_ReadsNuspecAndSource`.

**PackageMetadataResolver_ReadFileText_PathOutsideFolder_ReturnsNull**: A file `secret.txt` exists above the package
folder; reading `../../secret.txt` from the package folder returns null. This scenario is tested by
`PackageMetadataResolver_ReadFileText_PathOutsideFolder_ReturnsNull`.

**PackageMetadataResolver_Resolve_PathEscapesPackageFolder_NotFound**: A library whose path is absolute or escapes the
package folder through `..`, either separator or a rooted path resolves to nothing, while the path inside the cache
resolves. This scenario is tested by `PackageMetadataResolver_Resolve_PathEscapesPackageFolder_NotFound`.

**PackageMetadataResolver_ConfinedPath_RejectsEscapesAndRootedPaths**: The lexical check rejects a rooted path, a drive
letter, an escape after normalization, an empty path, a control character and the folder itself, and accepts nested
relative paths. This scenario is tested by `PackageMetadataResolver_ConfinedPath_RejectsEscapesAndRootedPaths`.

**PackageMetadataResolver_IsNuGetOrg_ExactHostOnly**: Only the https service hosts `api.nuget.org` and `www.nuget.org`
are nuget.org; a mirror, a lookalike host, a plain http address, text that is not an address and no source are not. This
scenario is tested by `PackageMetadataResolver_IsNuGetOrg_ExactHostOnly`.

**NuspecInfo_NormalizeAuthors_CommaSeparated_JoinedWithCommaSpace**: Authors written without a space after the commas
(`Contoso,Alexander Rose,graphql-dotnet`), with extra white space, with a trailing comma, with empty names between
commas and already normalized all give the names joined by a comma and a space
(`Contoso, Alexander Rose, graphql-dotnet`, `A, B, C`, `A, B`). This scenario is tested by
`NuspecInfo_NormalizeAuthors_CommaSeparated_JoinedWithCommaSpace`.

**NuspecInfo_NormalizeAuthors_SingleAuthor_Unchanged**: A single author (`Polyfill`, `John Q. Public`, and one with
surrounding white space or a semicolon) is returned trimmed, with its inner spaces and punctuation kept. This scenario
is tested by `NuspecInfo_NormalizeAuthors_SingleAuthor_Unchanged`.

**NuspecInfo_NormalizeAuthors_NoNames_ReturnsNull**: No text, an empty text, white space, and commas without a name give
null. This scenario is tested by `NuspecInfo_NormalizeAuthors_NoNames_ReturnsNull`.

**NuspecInfo_NormalizeAuthors_Result_HasNoInvisibleCharacters**: The normalized text is plain ASCII and holds none of
the zero-width space, zero-width non-joiner, zero-width joiner, word joiner, no-break space or byte order mark. This
scenario is tested by `NuspecInfo_NormalizeAuthors_Result_HasNoInvisibleCharacters`.

**NuspecInfo_Parse_IncludeAndExclude_FlowsToConsumerFollowsTheAssetTypes**: The `include` and `exclude` of a nuspec
dependency are read on the flat list and on its group, and `FlowsToConsumer` follows the asset types (decision D69): no
attribute, the NuGet default `exclude="Build,Analyzers"`, an exclude of one or two of the three types and an include of
`All` or with a run-time type leave a run-time asset; an exclude of `Compile`, `Runtime` and `Native` (also separated
by semicolons and in lower case) or of `All`, an include of `Build,Analyzers` or `None`, and an include that the exclude
cancels leave none. This scenario is tested by `NuspecInfo_Parse_IncludeAndExclude_FlowsToConsumerFollowsTheAssetTypes`.

**NuspecInfo_Parse_PackageInTwoGroups_FlowsWhenAnyGroupSaysSo**: A package that two groups list keeps the first range,
and flows when any group lets its assets flow. This scenario is tested by
`NuspecInfo_Parse_PackageInTwoGroups_FlowsWhenAnyGroupSaysSo`.
