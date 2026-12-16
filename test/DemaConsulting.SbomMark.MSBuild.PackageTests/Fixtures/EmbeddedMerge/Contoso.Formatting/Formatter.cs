namespace Contoso.Formatting;

/// <summary>A class that uses the dependency of the library.</summary>
public static class Formatter
{
    /// <summary>Formats the number of the dependency.</summary>
    public static string Format() => "n=" + Contoso.Primitives.Primitive.Seven;
}
