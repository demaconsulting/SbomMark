# Third-Party Notices

The SbomMark packages embed the third-party components listed below. This file names each component with its license
and copyright notice, and reproduces the license texts that the licenses require to travel with a redistribution.

The file intentionally lists no versions: the exact component versions of each package are recorded in the software
bill of materials embedded in that package (the `_manifest/` folder). This file is maintained by hand until SbomMark
generates its third-party notices from its own SBOMs.

## Components

| Component | Shipped in | License | Copyright |
| --- | --- | --- | --- |
| Polyfill | every package that contains the core library | MIT | `Copyright (c) Simon Cropp` |
| SPDX License List (identifiers only) | every package that contains the core library | CC-BY-3.0 | The SPDX project |

Polyfill is source code compiled into the core library assembly rather than a separate assembly.

The packages redistribute no third-party assemblies. SbomMark reads and writes CycloneDX and SPDX through its own JSON
types. The `netstandard2.0` build of the `DemaConsulting.SbomMark` package depends on the Microsoft System.Text.Json
package (MIT), which NuGet restores for the consumer as a package dependency with its own license; the other builds
use the System.Text.Json of the .NET runtime.

## MIT License

Applies to Polyfill. The copyright notice is the one listed in the Components table above.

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
