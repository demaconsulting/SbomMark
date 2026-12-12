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

using System.Diagnostics;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Creates links for the tests that run on every target framework (a junction or a symbolic link to a folder, a
///     symbolic link to a file), and skips the test where the platform or its privileges do not allow one; in
///     continuous integration the test fails instead, so that the confinement evidence cannot be skipped silently.
/// </summary>
internal static class LinkSupport
{
    /// <summary>
    ///     Creates a link to a folder (a junction on Windows, which needs no privilege, a symbolic link elsewhere).
    /// </summary>
    /// <param name="link">The path of the link.</param>
    /// <param name="target">The folder that the link points to.</param>
    public static void RequireFolderLink(string link, string target)
    {
        if (OperatingSystem.IsWindows())
        {
            RunMklink(["/J", link, target], () => Directory.Exists(link));
            return;
        }

        CreateUnixLink(link, target, true);
    }

    /// <summary>
    ///     Creates a symbolic link to a file.
    /// </summary>
    /// <param name="link">The path of the link.</param>
    /// <param name="target">The file that the link points to.</param>
    public static void RequireFileLink(string link, string target)
    {
        if (OperatingSystem.IsWindows())
        {
            RunMklink([link, target], () => File.Exists(link));
            return;
        }

        CreateUnixLink(link, target, false);
    }

    /// <summary>
    ///     Skips the test, or fails it in continuous integration.
    /// </summary>
    /// <param name="reason">The reason that the link could not be created.</param>
    /// <exception cref="InvalidOperationException">Thrown in continuous integration.</exception>
    public static void SkipOrFail(string reason)
    {
        if (IsContinuousIntegration("GITHUB_ACTIONS") || IsContinuousIntegration("CI"))
        {
            throw new InvalidOperationException("A link test cannot run in continuous integration: " + reason);
        }

        Assert.Skip(reason);
    }

    /// <summary>
    ///     Runs <c>mklink</c>.
    /// </summary>
    /// <param name="arguments">The arguments of <c>mklink</c>.</param>
    /// <param name="exists">Tells whether the link exists afterwards.</param>
    private static void RunMklink(string[] arguments, Func<bool> exists)
    {
        // One quoted Arguments string works on every target framework (ArgumentList is not part of .NET Framework)
        var start = new ProcessStartInfo("cmd.exe")
        {
            Arguments = "/c mklink " + string.Join(" ", arguments.Select(argument => argument.StartsWith('/') ? argument : "\"" + argument + "\"")),
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        using var process = Process.Start(start);
        process?.WaitForExit();
        if (process == null || process.ExitCode != 0 || !exists())
        {
            SkipOrFail("The platform cannot create a link here.");
        }
    }

    /// <summary>
    ///     Creates a symbolic link on a platform other than Windows.
    /// </summary>
    /// <param name="link">The path of the link.</param>
    /// <param name="target">The path that the link points to.</param>
    /// <param name="isFolder">True for a link to a folder.</param>
    private static void CreateUnixLink(string link, string target, bool isFolder)
    {
#if NET
        try
        {
            if (isFolder)
            {
                Directory.CreateSymbolicLink(link, target);
            }
            else
            {
                File.CreateSymbolicLink(link, target);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            SkipOrFail("The platform cannot create a symbolic link here: " + ex.Message);
        }
#else
        SkipOrFail("A symbolic link needs a newer runtime: " + link + " -> " + target + (isFolder ? " (folder)" : " (file)"));
#endif
    }

    /// <summary>
    ///     Tests whether a continuous integration variable is set to a value other than empty, <c>false</c> or <c>0</c>.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <returns>True when the variable marks a continuous integration run.</returns>
    private static bool IsContinuousIntegration(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value &&
        !value.Equals("false", StringComparison.OrdinalIgnoreCase) &&
        value != "0";
}
