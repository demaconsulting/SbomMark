### SbomGenerator

#### Verification Approach

`SbomGenerator` and the data types of its options and result are verified by the Api subsystem test in
`Api/ApiSubsystemGeneratorTests.cs`, which calls the public `Generate` with options built only from data (a package
path, a list of bindings, a timestamp text and a subject kind) and fixture files from the `PackageFixture` helper. The
real Generation subsystem runs behind it; nothing is mocked. The unit requirement links to this subsystem test, because
the generator is a thin entry point whose behavior is the behavior of the engine behind it.

#### Test Environment

N/A - standard test environment. The fixture is created in a unique temporary folder and deleted after the test.

#### Acceptance Criteria

- The test passes.
- A generated document has the subject of the package and saves as CycloneDX without diagnostics.
- An unknown subject kind throws `ArgumentException` and null options throw `ArgumentNullException`.

#### Test Scenarios

**ApiSubsystem_Generate_FromFixtureFiles_Succeeds**: The generator is called with a package, one binding (target
framework `net10.0`, no runtime identifier), a timestamp text and the subject kind `library`; the document has the
subject `Fixture.Lib` and saves as CycloneDX with no diagnostics. A call with the kind `gadget` throws
`ArgumentException`, and a call with null options throws `ArgumentNullException`. This scenario is tested by
`ApiSubsystem_Generate_FromFixtureFiles_Succeeds`.
