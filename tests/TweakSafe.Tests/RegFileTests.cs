using TweakSafe.Core.Engine;
using TweakSafe.Core.Model;

namespace TweakSafe.Tests;

public class RegFileTests
{
    [Fact]
    public void Formats_each_value_kind()
    {
        var s = new Snapshot("id", DateTimeOffset.UnixEpoch, SnapshotKind.Change, [], [],
        [
            new("t", @"HKCU\Control Panel\Desktop", "MenuShowDelay", RegValue.String("400"), RegValue.String("100"), null),
            new("t", @"HKCU\Control Panel\Desktop", "Dw", RegValue.DWord(255), RegValue.DWord(0), null),
            new("t", @"HKLM\SOFTWARE\X", "", null, RegValue.String(""), @"HKLM\SOFTWARE\X"),
        ]);
        var text = RegFileWriter.ToRestoreFile(s);
        Assert.Contains("[HKEY_CURRENT_USER\\Control Panel\\Desktop]", text);
        Assert.Contains("\"MenuShowDelay\"=\"400\"", text);
        Assert.Contains("\"Dw\"=dword:000000ff", text);
        Assert.Contains("[-HKEY_LOCAL_MACHINE\\SOFTWARE\\X]", text);
    }
}
