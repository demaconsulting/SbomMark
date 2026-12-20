### DepsFile

#### Verification Approach

`DepsFile` is verified with unit tests in `Generation/DepsFileTests.cs`, which read the deps file of the `FolderFixture`
and small files written by the tests. Nothing is mocked.

#### Test Environment

N/A - standard test environment. The files are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The libraries, types, hashes, dependencies and file paths of the runtime target are read, with comments and trailing
  commas tolerated.
- A file without a runtime target uses the last target.
- A file that is not JSON, not an object, or missing does not throw.

#### Test Scenarios

**DepsFile_Read_PublishedApp_ReadsLibrariesDependenciesAndFiles**: The fixture file gives the application name, the
project names, the dependencies of the application, the hash of a package and the paths of runtime, resource and
runtime-specific assets. This scenario is tested by `DepsFile_Read_PublishedApp_ReadsLibrariesDependenciesAndFiles`.

**DepsFile_Read_NoRuntimeTarget_UsesLastTarget**: With two targets and no `runtimeTarget`, the entries are those of the
last one, and a hash that is not a SHA-512 is null. This scenario is tested by
`DepsFile_Read_NoRuntimeTarget_UsesLastTarget`.

**DepsFile_Read_Malformed_ReturnsNullOrEmpty**: Text, an array and a missing file give null, and `{}` gives no entries.
This scenario is tested by `DepsFile_Read_Malformed_ReturnsNullOrEmpty`.

**DepsFile_Read_LibraryKeyWithoutName_ReturnsNull**: A dependency manifest whose library key is `/1.0.0` is not read
(null); one whose library key `Lib` has no version is read with one entry of the name `Lib` and an empty version. This
scenario is tested by `DepsFile_Read_LibraryKeyWithoutName_ReturnsNull`.
