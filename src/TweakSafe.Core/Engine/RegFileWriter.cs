using System.Text;
using TweakSafe.Core.Model;

namespace TweakSafe.Core.Engine;

/// <summary>
/// Writes a snapshot as a classic .reg file, so the user can restore it by double-clicking
/// even if TweakSafe is gone.
/// </summary>
public static class RegFileWriter
{
    public static string ToRestoreFile(Snapshot snapshot)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Windows Registry Editor Version 5.00");
        sb.AppendLine();
        sb.AppendLine($"; TweakSafe restore file for snapshot {snapshot.Id} ({snapshot.CreatedAt:yyyy-MM-dd HH:mm:ss zzz})");
        sb.AppendLine("; Double-click to put these values back the way they were before the change.");
        sb.AppendLine();

        foreach (var group in snapshot.Entries.GroupBy(e => e.KeyPath))
        {
            var created = group.Select(e => e.CreatedKey).FirstOrDefault(c => c is not null);
            if (created is not null)
            {
                // The key did not exist before: removing the key TweakSafe created restores it.
                var path = RegKeyPath.Parse(created);
                sb.AppendLine($"[-{path.LongHive}\\{path.SubKey}]");
                sb.AppendLine();
                continue;
            }

            var key = group.Key;
            sb.AppendLine($"[{key.LongHive}\\{key.SubKey}]");
            foreach (var e in group)
                sb.AppendLine($"{FormatName(e.Name)}={FormatValue(e.Before)}");
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static string FormatName(string name) => name.Length == 0 ? "@" : $"\"{Escape(name)}\"";

    private static string FormatValue(RegValue? v) => v switch
    {
        null => "-",
        { Kind: RegValueKind.DWord } => $"dword:{(uint)v.Number:x8}",
        { Kind: RegValueKind.QWord } => "hex(b):" + Hex(BitConverter.GetBytes(v.Number)),
        { Kind: RegValueKind.String } => $"\"{Escape(v.Text ?? "")}\"",
        _ => "hex(2):" + Hex(Encoding.Unicode.GetBytes((v.Text ?? "") + "\0")),
    };

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

    private static string Hex(byte[] bytes) => string.Join(",", bytes.Select(b => b.ToString("x2")));
}
