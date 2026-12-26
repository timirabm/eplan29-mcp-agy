namespace Newtonsoft.Json.Linq;

/// <summary>
/// Compatibility helpers for Newtonsoft.Json 6.0.8 shipped in EPLAN 2.9 SP1 Platform Bin.
/// </summary>
internal static class JObjectNet6Compat
{
    public static bool ContainsKey(this JObject obj, string propertyName)
        => obj is not null && obj.Property(propertyName) is not null;
}
