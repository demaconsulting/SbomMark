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

using System.Runtime.InteropServices;
using System.Text;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     The one unmanaged call of the tests: the short (8.3) name of a Windows path, which the tests of the expansion of
///     short names need to build their input. It is called only on Windows.
/// </summary>
internal static class TestNativeMethods
{
    /// <summary>
    ///     Gets the 8.3 short path of an existing path (Windows only).
    /// </summary>
    /// <param name="path">The long path.</param>
    /// <returns>The short path, or the path itself when none could be made or the platform is not Windows.</returns>
    public static string ShortPath(string path)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return path;
        }

        var buffer = new StringBuilder(520);
        var length = GetShortPathName(path, buffer, buffer.Capacity);
        return length == 0 || length > buffer.Capacity ? path : buffer.ToString();
    }

    /// <summary>
    ///     Converts a long path to a short one (Windows only).
    /// </summary>
    /// <param name="longPath">The path.</param>
    /// <param name="shortPath">Receives the short path.</param>
    /// <param name="bufferLength">The capacity of the buffer.</param>
    /// <returns>The length, or 0 on failure.</returns>
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetShortPathNameW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetShortPathName(string longPath, StringBuilder shortPath, int bufferLength);
}
