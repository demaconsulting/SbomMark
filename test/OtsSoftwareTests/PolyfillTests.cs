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


namespace OtsSoftwareTests;

/// <summary>
///     Integration tests proving the Polyfill features that the SbomMarkMsbuild task assembly uses: language support for
///     required and init-only members and records, compiled for target frameworks whose reference assemblies lack it.
/// </summary>
public class PolyfillTests
{
    /// <summary>
    ///     Proves that types with required and init-only members and records compile and construct on the running
    ///     target framework (including .NET Framework, where Polyfill supplies the attributes).
    /// </summary>
    [Fact]
    public void Polyfill_RequiredInitMembers_OnTargetFramework_Construct()
    {
        // Act: construct a type with required and init members, and a record copied with a change
        var sample = new Sample { Name = "name", Count = 2 };
        var record = new SampleRecord("a", 1) with { Count = 3 };

        // Assert: the values are set, and argument checks from Polyfill work
        Assert.Equal(("name", 2), (sample.Name, sample.Count));
        Assert.Equal(new SampleRecord("a", 3), record);
        Assert.Throws<ArgumentNullException>(() => Check(null));
    }

    /// <summary>
    ///     Throws when the argument is null, through the polyfilled guard.
    /// </summary>
    /// <param name="value">The value.</param>
    private static void Check(object? value) => ArgumentNullException.ThrowIfNull(value);

    /// <summary>
    ///     A type with a required member and an init-only member.
    /// </summary>
    private sealed class Sample
    {
        /// <summary>
        ///     Gets the required name.
        /// </summary>
        public required string Name { get; init; }

        /// <summary>
        ///     Gets the count.
        /// </summary>
        public int Count { get; init; }
    }

    /// <summary>
    ///     A positional record, whose properties are init-only.
    /// </summary>
    /// <param name="Name">The name.</param>
    /// <param name="Count">The count.</param>
    private sealed record SampleRecord(string Name, int Count);
}
