// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.


namespace DemaConsulting.SbomMark;

/// <summary>
///     The SBOM format families that SbomMark reads and writes.
/// </summary>
/// <remarks>
///     SbomMark writes CycloneDX 1.6 and SPDX 2.3 JSON, and reads CycloneDX 1.4 to 1.6 and SPDX 2.2 and 2.3 JSON. The
///     version written is fixed per family, so the enumeration names only the family.
/// </remarks>
public enum SbomFormat
{
    /// <summary>CycloneDX JSON (written as CycloneDX 1.6).</summary>
    CycloneDx = 1,

    /// <summary>SPDX JSON (written as SPDX 2.3).</summary>
    Spdx = 2,
}

/// <summary>
///     The severity of a diagnostic. Every diagnostic code has one fixed severity.
/// </summary>
public enum SbomSeverity
{
    /// <summary>Information: nothing was lost (an MSBuild message).</summary>
    Info = 0,

    /// <summary>Warning: the operation completed, but data was dropped or changed.</summary>
    Warning = 1,

    /// <summary>Error: the operation could not produce a result.</summary>
    Error = 2,
}
