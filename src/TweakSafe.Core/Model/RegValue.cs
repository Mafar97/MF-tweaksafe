namespace TweakSafe.Core.Model;

/// <summary>A typed registry value. Numbers live in <see cref="Number"/>, text in <see cref="Text"/>.</summary>
public sealed record RegValue(RegValueKind Kind, long Number = 0, string? Text = null)
{
    public static RegValue DWord(uint value) => new(RegValueKind.DWord, value);
    public static RegValue QWord(ulong value) => new(RegValueKind.QWord, unchecked((long)value));
    public static RegValue String(string value) => new(RegValueKind.String, 0, value);
    public static RegValue ExpandString(string value) => new(RegValueKind.ExpandString, 0, value);

    public bool IsText => Kind is RegValueKind.String or RegValueKind.ExpandString;

    public override string ToString() => Kind switch
    {
        RegValueKind.DWord => $"{(uint)Number} (DWORD)",
        RegValueKind.QWord => $"{unchecked((ulong)Number)} (QWORD)",
        _ => $"\"{Text}\"",
    };
}
