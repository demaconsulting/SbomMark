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
///     What the files of a folder SBOM stand for when the folder describes a Windows Installer (MSI) package
///     (decision D8, artifact type <c>msi</c>).
/// </summary>
/// <remarks>
///     The evidence is written into the creation context of the SBOM, so a consumer can tell the installed bytes from
///     the bytes that were meant to be installed.
/// </remarks>
public enum SbomInstallerEvidence
{
    /// <summary>The folder is not an installer payload: a plain folder SBOM.</summary>
    None = 0,

    /// <summary>
    ///     The folder is the administrative image of an MSI (<c>msiexec /a</c>): the file hashes are those of the bytes
    ///     that the installer installs.
    /// </summary>
    InstalledBytes = 1,

    /// <summary>
    ///     The folder is the payload that is bound into an MSI that is not built yet, as it is for the SBOMs that the
    ///     installer carries itself: the hashes are those of the payload files, which the installer is built to install
    ///     unchanged (SBM3023). The SBOM that is written next to the built installer holds the hashes of the installed
    ///     bytes.
    /// </summary>
    PayloadFolder = 2,

    /// <summary>
    ///     The folder is the payload of an MSI that stands in for an administrative image that could not be made: the
    ///     hashes are those of the payload files, not of the installed bytes. This is fallback evidence and is labeled
    ///     as such (SBM3022).
    /// </summary>
    FallbackFolder = 3,
}
