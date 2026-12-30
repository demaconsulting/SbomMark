## SharpFuzz OTS Design

SharpFuzz is a pair of OTS items that let .NET code be fuzzed: the `SharpFuzz.CommandLine` dotnet tool (command
`sharpfuzz`), which instruments assemblies, and the `SharpFuzz` library, which runs a fuzz target inside the process
that the fuzzing driver starts.

### Purpose

SbomMark reads files that its caller does not control: the SBOMs and packages of suppliers, the restore files of a
build, and decoration, variable and license policy files from shared repositories. SharpFuzz lets a coverage-guided
fuzzer (see LibFuzzer) see which branches of the readers an input reaches, so that the fuzzer can steer toward inputs
that crash, hang, or exhaust the memory of SbomMark.

### Features Used

- **Assembly instrumentation** (`dotnet sharpfuzz <assembly>`): rewrites an assembly in place so that it reports the
  branches it executes. It is applied to the SbomMark core assembly and to the third-party assemblies that read its
  input (SharpYaml, FileScope).
- **LibFuzzer entry point** (`SharpFuzz.Fuzzer.LibFuzzer.Run`): called once by the fuzz harness; it reads each generated
  input from the driver and passes it to the fuzz target as a span of bytes. An exception that escapes the target ends
  the process, which is how the driver recognizes a crash.

### Integration Pattern

The fuzz harness (`fuzz/DemaConsulting.SbomMark.Fuzz`) is an executable that is in `SbomMark.slnx` (so that the one
Dependabot NuGet entry sees it) but outside the project roots of `build.ps1`, so the test runs never run it. It
references the `SharpFuzz` package with a plain version, and the core library project, to which it has access through
`InternalsVisibleTo`. The package reference
is the only place where SharpFuzz appears in code: the fuzz targets (`fuzz/.../Targets`) are plain functions of a span
of bytes, so they are also compiled into the core library tests and replayed there without SharpFuzz.

The `sharpfuzz` tool has the same version in `.config/dotnet-tools.json`, and `fuzz/run-fuzz.ps1` refuses to build when
the two versions differ; the one Dependabot update stream bumps both in the same pull request. The script
publishes the harness, copies the published folder, and instruments the copy:

1. Every library is instrumented except the harness assembly itself, `SharpFuzz*.dll`, `dnlib.dll`, and the `System.*`
   assemblies. **The assembly that holds the `LibFuzzer.Run` call must never be instrumented**: doing so crashes the
   process at start-up. The code under test is therefore in separate assemblies, and the targets in the harness only
   call it. The .NET framework assemblies (`System.Text.Json`, `System.IO.Compression`, `System.Xml`) are ReadyToRun
   images that SharpFuzz cannot instrument, so the fuzzer mutates their input without coverage feedback from them.
2. The un-instrumented copy is kept for the replay mode, which needs no fuzzer.

The project is built with `-p:TargetFrameworks=net10.0`: the core library multi-targets `net10.0` and `net11.0`, and the
harness needs one framework. The core library uses C# 15, so the build needs the .NET 11 SDK. SharpFuzz is a build-time
and test-time tool of the repository only; it is never part of a SbomMark package.
