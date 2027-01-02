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

using System.Reflection;

namespace DemaConsulting.SbomMark.Tests.Corpus;

/// <summary>
///     Finds the types of an assembly that use a third-party assembly, for the architecture tests that prove that one
///     unit of the library is the only code that references an OTS item (SharpYaml and NJsonSchema).
/// </summary>
internal static class AssemblyUsage
{
    /// <summary>
    ///     Checks whether a type uses a type of a referenced assembly in its base type, interfaces, fields, signatures or
    ///     the member references of its compiled code.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="assemblyName">The simple name of the referenced assembly, for example <c>SharpYaml</c>.</param>
    /// <returns>True when it does.</returns>
    public static bool Uses(Type type, string assemblyName)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                 BindingFlags.Static | BindingFlags.DeclaredOnly;
        if (IsFrom(type.BaseType, assemblyName) || type.GetInterfaces().Any(i => IsFrom(i, assemblyName)))
        {
            return true;
        }

        if (type.GetFields(all).Any(f => IsFrom(f.FieldType, assemblyName)) ||
            type.GetProperties(all).Any(p => IsFrom(p.PropertyType, assemblyName)))
        {
            return true;
        }

        var methods = type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all));
        return methods.Any(m => MethodUses(m, assemblyName));
    }

    /// <summary>
    ///     Checks whether a method uses a type of an assembly in a parameter, its return type or its compiled code.
    /// </summary>
    /// <param name="method">The method or constructor.</param>
    /// <param name="assemblyName">The simple name of the assembly.</param>
    /// <returns>True when it does.</returns>
    private static bool MethodUses(MethodBase method, string assemblyName)
    {
        if (method.GetParameters().Any(p => IsFrom(p.ParameterType, assemblyName)))
        {
            return true;
        }

        if (method is MethodInfo info && IsFrom(info.ReturnType, assemblyName))
        {
            return true;
        }

        return CallsAssembly(method, assemblyName);
    }

    /// <summary>
    ///     Checks whether a type, or a type argument or element type of it, comes from an assembly.
    /// </summary>
    /// <param name="type">The type, or null.</param>
    /// <param name="assemblyName">The simple name of the assembly.</param>
    /// <returns>True when it does.</returns>
    private static bool IsFrom(Type? type, string assemblyName)
    {
        if (type == null)
        {
            return false;
        }

        if (string.Equals(type.Assembly.GetName().Name, assemblyName, StringComparison.Ordinal))
        {
            return true;
        }

        if (type.HasElementType && IsFrom(type.GetElementType(), assemblyName))
        {
            return true;
        }

        return type.IsGenericType && type.GetGenericArguments().Any(a => IsFrom(a, assemblyName));
    }

    /// <summary>
    ///     Checks whether a resolved member is, or is declared by, a type of an assembly.
    /// </summary>
    /// <param name="member">The member or type that a metadata token resolved to, or null.</param>
    /// <param name="assemblyName">The simple name of the assembly.</param>
    /// <returns>True when it is.</returns>
    private static bool MemberIsFrom(MemberInfo? member, string assemblyName)
    {
        if (member == null)
        {
            return false;
        }

        if (IsFrom(member.DeclaringType, assemblyName))
        {
            return true;
        }

        return member is Type resolved && IsFrom(resolved, assemblyName);
    }

    /// <summary>
    ///     Checks whether the byte at an index of IL is an opcode that takes a metadata token, directly or after the
    ///     0xFE prefix.
    /// </summary>
    /// <param name="il">The IL bytes.</param>
    /// <param name="index">The index of the candidate opcode.</param>
    /// <param name="tokenOpcodes">The opcodes that take a token.</param>
    /// <param name="prefixedTokenOpcodes">The opcodes that take a token after the 0xFE prefix.</param>
    /// <returns>True when it is.</returns>
    private static bool TakesToken(byte[] il, int index, byte[] tokenOpcodes, byte[] prefixedTokenOpcodes)
    {
        if (tokenOpcodes.Contains(il[index]))
        {
            return true;
        }

        return index > 0 && il[index - 1] == 0xFE && prefixedTokenOpcodes.Contains(il[index]);
    }

    /// <summary>
    ///     Scans the IL of a method for member tokens (calls, object creation, field and type access) that resolve to a
    ///     member of an assembly.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="assemblyName">The simple name of the assembly.</param>
    /// <returns>True when a token resolves to the assembly.</returns>
    private static bool CallsAssembly(MethodBase method, string assemblyName)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il == null)
        {
            return false;
        }

        // A metadata token follows an opcode that takes one, in four bytes, little endian, with the table in the last byte
        // (0x01 TypeRef, 0x02 TypeDef, 0x04 Field, 0x06 MethodDef, 0x0A MemberRef, 0x1B TypeSpec, 0x2B MethodSpec). The
        // opcode is checked too (the calls, object creation, casts, field access, boxing, array and type token opcodes,
        // and the opcodes that follow the 0xFE prefix), because bytes of other operands can look like a token and
        // resolve to a member of the assembly by chance when the metadata changes
        var tables = new byte[] { 0x01, 0x02, 0x04, 0x06, 0x0A, 0x1B, 0x2B };
        var tokenOpcodes = new byte[] { 0x27, 0x28, 0x6F, 0x70, 0x71, 0x73, 0x74, 0x75, 0x79, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F, 0x80, 0x8C, 0x8D, 0x8F, 0xA3, 0xA4, 0xA5, 0xC2, 0xC6, 0xD0 };
        var prefixedTokenOpcodes = new byte[] { 0x06, 0x07, 0x15, 0x16, 0x1C };
        for (var i = 0; i + 4 < il.Length; i++)
        {
            if (!TakesToken(il, i, tokenOpcodes, prefixedTokenOpcodes) || !tables.Contains(il[i + 4]))
            {
                continue;
            }

            var token = BitConverter.ToInt32(il, i + 1);
            try
            {
                var member = method.Module.ResolveMember(token, method.DeclaringType?.GetGenericArguments(), null);
                if (MemberIsFrom(member, assemblyName))
                {
                    return true;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or BadImageFormatException or NotSupportedException)
            {
                // A byte pattern that is not a token
            }
        }

        return false;
    }
}
