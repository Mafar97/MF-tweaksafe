namespace TweakSafe.Core.Model;

/// <summary>A registry key such as <c>HKCU\Software\Microsoft</c>. Comparison ignores case, like Windows.</summary>
public sealed record RegKeyPath(RegHive Hive, string SubKey)
{
    public static RegKeyPath Parse(string path)
    {
        var trimmed = path.Trim().TrimEnd('\\');
        var slash = trimmed.IndexOf('\\');
        if (slash <= 0)
            throw new FormatException($"Registry path has no sub key: '{path}'");

        var hive = trimmed[..slash].ToUpperInvariant() switch
        {
            "HKCU" or "HKEY_CURRENT_USER" => RegHive.CurrentUser,
            "HKLM" or "HKEY_LOCAL_MACHINE" => RegHive.LocalMachine,
            var other => throw new FormatException($"Unsupported hive '{other}' in '{path}'. Only HKCU and HKLM are allowed."),
        };
        var sub = trimmed[(slash + 1)..];
        if (sub.Contains("\\\\") || sub.Length == 0)
            throw new FormatException($"Malformed registry path: '{path}'");
        return new RegKeyPath(hive, sub);
    }

    public string ShortHive => Hive == RegHive.CurrentUser ? "HKCU" : "HKLM";
    public string LongHive => Hive == RegHive.CurrentUser ? "HKEY_CURRENT_USER" : "HKEY_LOCAL_MACHINE";

    public RegKeyPath? Parent
    {
        get
        {
            var i = SubKey.LastIndexOf('\\');
            return i < 0 ? null : new RegKeyPath(Hive, SubKey[..i]);
        }
    }

    /// <summary>True when <paramref name="other"/> is this key or one of its sub keys.</summary>
    public bool Contains(RegKeyPath other) =>
        Hive == other.Hive &&
        (other.SubKey.Equals(SubKey, StringComparison.OrdinalIgnoreCase) ||
         other.SubKey.StartsWith(SubKey + "\\", StringComparison.OrdinalIgnoreCase));

    public bool Equals(RegKeyPath? other) =>
        other is not null && Hive == other.Hive && string.Equals(SubKey, other.SubKey, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => HashCode.Combine(Hive, SubKey.ToUpperInvariant());

    public override string ToString() => $"{ShortHive}\\{SubKey}";
}
