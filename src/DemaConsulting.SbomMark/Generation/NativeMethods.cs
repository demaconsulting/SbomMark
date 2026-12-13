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

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     The one place of the core library that calls unmanaged code: <c>GetLongPathNameW</c> of Windows, which expands
///     an 8.3 short name of an existing path to its long name, so that two spellings of one folder compare equal
///     (decision D46). No managed API of the supported frameworks does it.
/// </summary>
/// <remarks>
///     The call is guarded: it is made only on Windows, only for an existing path that the caller found to hold a
///     short name, it takes no data from outside the process other than the path, and any failure gives the caller its
///     path back. The library is loaded from the system folder only. Stateless and thread-safe.
/// </remarks>
internal static partial class NativeMethods
{
    /// <summary>
    ///     Expands the short names of a path on Windows.
    /// </summary>
    /// <param name="path">The full path.</param>
    /// <param name="longPath">Receives the long path when the call succeeded.</param>
    /// <returns>True when the path exists on Windows and was expanded; false elsewhere or on any failure.</returns>
    public static bool TryGetLongPath(string path, out string longPath)
    {
        longPath = path;
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return false;
        }

        var buffer = new char[Math.Max(path.Length + 1, 260)];
        var length = GetLongPathName(path, buffer, buffer.Length);
        if (length > buffer.Length)
        {
            buffer = new char[(int)length + 1];
            length = GetLongPathName(path, buffer, buffer.Length);
        }

        if (length == 0 || length > buffer.Length)
        {
            return false;
        }

        longPath = new string(buffer, 0, (int)length);
        return true;
    }

    /// <summary>
    ///     Converts a short path to a long one (Windows only).
    /// </summary>
    /// <param name="shortPath">The path.</param>
    /// <param name="longPath">Receives the long path.</param>
    /// <param name="bufferLength">The capacity of the buffer, in characters.</param>
    /// <returns>The length of the long path, or 0 on failure.</returns>
    [LibraryImport("kernel32.dll", EntryPoint = "GetLongPathNameW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetLongPathName(string shortPath, [Out] char[] longPath, int bufferLength);
}
