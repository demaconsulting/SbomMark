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

using System.Globalization;

namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     Joins and parses slices of text without an intermediate string where the target framework allows it.
/// </summary>
/// <remarks>
///     The span-based overloads of <c>string.Concat</c>, <c>int.Parse</c>, <c>byte.Parse</c> and
///     <c>Uri.UnescapeDataString</c> exist from .NET 9 on, and neither the framework nor Polyfill provides them for
///     .NET Standard 2.0. These helpers use them where they exist and copy the slice into a string where they do not, so
///     that callers slice with <c>AsSpan</c> on every target framework. Stateless and thread-safe.
/// </remarks>
internal static class SpanText
{
    /// <summary>
    ///     Concatenates two slices of text.
    /// </summary>
    /// <param name="first">The first slice.</param>
    /// <param name="second">The second slice.</param>
    /// <returns>The text of both slices, one after the other.</returns>
    public static string Concat(ReadOnlySpan<char> first, ReadOnlySpan<char> second)
    {
#if NET
        return string.Concat(first, second);
#else
        return string.Concat(first.ToString(), second.ToString());
#endif
    }

    /// <summary>
    ///     Concatenates three slices of text.
    /// </summary>
    /// <param name="first">The first slice.</param>
    /// <param name="second">The second slice.</param>
    /// <param name="third">The third slice.</param>
    /// <returns>The text of the three slices, one after the other.</returns>
    public static string Concat(ReadOnlySpan<char> first, ReadOnlySpan<char> second, ReadOnlySpan<char> third)
    {
#if NET
        return string.Concat(first, second, third);
#else
        return string.Concat(first.ToString(), second.ToString(), third.ToString());
#endif
    }

    /// <summary>
    ///     Parses a signed integer from a slice of text, culture-invariantly.
    /// </summary>
    /// <param name="text">The slice.</param>
    /// <param name="style">The number styles that the text may use.</param>
    /// <returns>The integer.</returns>
    /// <exception cref="FormatException">Thrown when the slice is not an integer of the given styles.</exception>
    public static int ParseInt32(ReadOnlySpan<char> text, NumberStyles style)
    {
#if NET
        return int.Parse(text, style, CultureInfo.InvariantCulture);
#else
        return int.Parse(text.ToString(), style, CultureInfo.InvariantCulture);
#endif
    }

    /// <summary>
    ///     Parses a byte from a slice of text, culture-invariantly.
    /// </summary>
    /// <param name="text">The slice.</param>
    /// <param name="style">The number styles that the text may use.</param>
    /// <returns>The byte.</returns>
    /// <exception cref="FormatException">Thrown when the slice is not a byte of the given styles.</exception>
    public static byte ParseByte(ReadOnlySpan<char> text, NumberStyles style)
    {
#if NET
        return byte.Parse(text, style, CultureInfo.InvariantCulture);
#else
        return byte.Parse(text.ToString(), style, CultureInfo.InvariantCulture);
#endif
    }

    /// <summary>
    ///     Converts the percent-encoded escapes of a slice of text back to characters.
    /// </summary>
    /// <param name="text">The slice.</param>
    /// <returns>The unescaped text.</returns>
    public static string UnescapeDataString(ReadOnlySpan<char> text)
    {
#if NET9_0_OR_GREATER
        return Uri.UnescapeDataString(text);
#else
        return Uri.UnescapeDataString(text.ToString());
#endif
    }
}