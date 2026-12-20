# Third-Party Notices

The SbomMark packages embed the third-party components listed below. This file names each component with its license
and copyright notice, and reproduces the license texts that the licenses require to travel with a redistribution.

The file intentionally lists no versions: the exact component versions of each package are recorded in the software
bill of materials embedded in that package (the `_manifest/` folder). This file is maintained by hand until SbomMark
generates its third-party notices from its own SBOMs.

## Components

| Component | Shipped in | License | Copyright |
| --- | --- | --- | --- |
| Polyfill | the MSBuild extension package (compiled into its task assembly) | MIT | `Copyright (c) Simon Cropp` |
| SharpYaml | the tool and MSBuild packages, and the core library (dependency) | MIT | see the note below |
| FileScope | the tool package, and the core library package as a dependency | MIT | `Copyright (c) DEMA Consulting` |
| SPDX License List (identifiers only) | every package that contains the core library | CC-BY-3.0 | The SPDX project |

Polyfill is source code compiled into the task assembly of the MSBuild extension rather than a separate assembly.
FileScope is the DEMA Consulting library that confines the reads of untrusted package paths. SharpYaml is the YAML
library that reads the decoration file and the license policy file. It is a fork of YamlDotNet, and its license keeps
the MIT notice of YamlDotNet next to its own, so two copyright notices apply to it:
`Copyright (c) 2013-2026 SharpYaml - Alexandre Mutel` and `Copyright (c) 2008, 2009, 2010, 2011, 2012 Antoine Aubry`.

The packages redistribute no third-party assemblies apart from the FileScope and SharpYaml assemblies, which the tool
package and the MSBuild extension package carry with the bundled tool. SbomMark reads and writes CycloneDX and SPDX
through its own JSON types. The `DemaConsulting.SbomMark` package depends on the SharpYaml package (MIT) and on
FileScope (MIT); NuGet restores both for the consumer as package dependencies with their own licenses and copyright
notices, listed in the table above. The core library uses the System.Text.Json of the .NET runtime.

## MIT License

Applies to Polyfill, SharpYaml and FileScope. The copyright notices are those listed in the Components table above,
and for SharpYaml the two notices in the note on SharpYaml.

```text
Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## SPDX License List

The core library embeds the identifiers of the SPDX License List to validate license expressions. The SPDX License
List is published by the SPDX project (<https://spdx.org/licenses/>) under the Creative Commons Attribution 3.0 license
(CC-BY-3.0, <https://creativecommons.org/licenses/by/3.0/>). Only the license and exception identifiers are used; no
license names or texts are embedded.
