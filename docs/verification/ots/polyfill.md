## Polyfill Verification

This document provides the verification evidence for the Polyfill OTS software item.
Requirements for this OTS item are defined in the Polyfill OTS Software Requirements document.

### Required Functionality

Polyfill (`SbomMark-OTS-Polyfill-Compile`) shall provide the language support that the MSBuild task source needs
when it is compiled for `netstandard2.0`.

### Verification Approach

Polyfill is a source-only package that is compiled into the assembly, so it is verified by compiling and running code
that depends on it on a target framework whose reference assemblies lack the features. The integration test in
`test/OtsSoftwareTests/PolyfillTests.cs` uses the same Polyfill configuration as the MSBuild task
(`PolyArgumentExceptions` and the global `Polyfills` import); its `net481` run on Windows is the evidence, because
.NET Framework lacks the attributes that Polyfill supplies, and it is the runtime on which the task assembly runs in
the MSBuild of Visual Studio. The core library no longer uses Polyfill (decision D52), so it adds no evidence.

### Test Scenarios

**Language Support on .NET Framework**: A type with a `required` member and an `init` member, and a positional record
copied with a change, compile and construct with the expected values, and the polyfilled argument guard throws
`ArgumentNullException` for a null argument, on `net481`. This scenario is tested by
`Polyfill_RequiredInitMembers_OnTargetFramework_Construct`.
