## Polyfill Verification

This document provides the verification evidence for the Polyfill OTS software item.
Requirements for this OTS item are defined in the Polyfill OTS Software Requirements document.

### Required Functionality

Polyfill (`SbomMark-OTS-Polyfill-Compile`) shall provide the language support that the core library source needs
when it is compiled for `netstandard2.0`.

### Verification Approach

Polyfill is a source-only package that is compiled into the assembly, so it is verified by compiling and running code
that depends on it on a target framework whose reference assemblies lack the features. The integration test in
`test/OtsSoftwareTests/PolyfillTests.cs` uses the same Polyfill configuration as the core library
(`PolyArgumentExceptions` and the global `Polyfills` import); its `net481` run on Windows is the evidence, because
.NET Framework lacks the attributes that Polyfill supplies. The core library tests on `net481` add usage evidence:
they run the `netstandard2.0` build of the core library, compiled with Polyfill, on .NET Framework.

### Test Scenarios

**Language Support on .NET Framework**: A type with a `required` member and an `init` member, and a positional record
copied with a change, compile and construct with the expected values, and the polyfilled argument guard throws
`ArgumentNullException` for a null argument, on `net481`. This scenario is tested by
`Polyfill_RequiredInitMembers_OnTargetFramework_Construct`.

**Core Library on .NET Framework**: The `netstandard2.0` build of the core library saves the full-package document to
a stream in both formats and loads it back on `net481`. This scenario is tested by
`SbomMarkCore_SaveLoad_Stream_RoundTripsContent`.
