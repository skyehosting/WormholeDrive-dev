namespace WormholeDrive.Rules;

/// <summary>
/// How often the graphics card runs the Citizen tunnel's shader (effects.json TunnelShading): once for every pixel, or, where the card can,
/// once for every two side by side, which is about half the work.
/// </summary>
public static class TunnelShading
{
    public const string Full = "Full", Half = "Half";

    /// <summary>A setting as written (any case, or nonsense): one of the two, Full if it is neither.</summary>
    public static string Named(string? written) => string.Equals(written?.Trim(), Half, StringComparison.OrdinalIgnoreCase) ? Half : Full;
}
