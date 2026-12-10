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

namespace DemaConsulting.SbomMark.Tests;

/// <summary>
///     Unit tests for the <see cref="SbomMarkLibrary"/> class.
/// </summary>
public class SbomMarkLibraryTests
{
    /// <summary>
    ///     Proves that the library reports the informational version of its assembly.
    /// </summary>
    [Fact]
    public void SbomMarkLibrary_Version_Read_ReturnsInformationalVersion()
    {
        // Arrange: the expected version is the informational version of the core library assembly
        var expected = typeof(SbomMarkLibrary).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .Cast<System.Reflection.AssemblyInformationalVersionAttribute>()
            .Single()
            .InformationalVersion;

        // Act: read the version
        var version = SbomMarkLibrary.Version;

        // Assert: the version is the assembly's informational version and is not blank
        Assert.False(string.IsNullOrWhiteSpace(version));
        Assert.Equal(expected, version);
    }
}
