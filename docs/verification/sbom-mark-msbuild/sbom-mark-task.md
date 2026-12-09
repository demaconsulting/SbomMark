## SbomMarkTask

### Verification Approach

`SbomMarkTask` is verified with unit tests defined in `SbomMarkTaskTests.cs`. The tests create the task
directly, outside an MSBuild host, with a recording build engine (a test double for `IBuildEngine`) that
keeps the logged messages and errors, then run `Execute` and check its result and the log.

### Test Environment

N/A - standard test environment. The test project references `Microsoft.Build.Framework` and
`Microsoft.Build.Utilities.Core` with their run-time assemblies, which an MSBuild host would otherwise
provide.

### Acceptance Criteria

- All unit tests pass with zero failures.
- `Execute` returns `true`, logs no error, and logs one high-importance message that names the core
  library version and the project.

### Test Scenarios

**SbomMarkTask_Execute_ProjectNameSet_ReportsNotImplemented**: The task runs with `ProjectName` set to
`SampleLib`; it returns `true`, logs no error, and logs exactly the message
`SbomMark {version}: SBOM generation for 'SampleLib' is not implemented yet.` at high importance. This
scenario is tested by `SbomMarkTask_Execute_ProjectNameSet_ReportsNotImplemented`.
