<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/wordmark-dark.svg">
    <img src="assets/wordmark.svg" alt="MFR TweakSafe" width="520">
  </picture>
</p>

<p align="center">
  <b>A Windows 10/11 tweak panel where every switch can be flipped back.</b><br>
  Snapshot before every change · 1-click undo · no "advanced" danger zone · open source (MIT)
</p>

<p align="center">
  <a href="README.pt-BR.md">Português</a> ·
  <a href="docs/TWEAKS.md">Every tweak, in detail</a> ·
  <a href="../../releases/latest">Download</a>
</p>

---

Most "debloaters" are scary: they run a script, change hundreds of things, and there is no way back.
**MFR TweakSafe** does the opposite:

- **Nothing happens when you flip a switch.** You pick tweaks, then *Review and apply* shows every registry value that will change, with its current and new value (a dry run).
- **A snapshot is saved before anything is written**, as JSON plus a `.reg` file you can double-click to restore even without the app.
- **Undo is one click**: right after applying, from *History* for any past change, or *Restore everything to original*.
- **If Windows refuses a single write, everything is rolled back** and nothing stays half-applied.
- Optional **Windows restore point** before applying.
- **Built-in updates**: when a new release is out, an *Update now* button downloads it, checks its SHA-256 against the release's `SHA256SUMS.txt` and restarts. This is the app's only network call (a plain request to the GitHub Releases API, no data about your PC) and it can be turned off on the About page.

## Screenshots

| | |
|---|---|
| ![Pick tweaks: nothing changes yet](https://github.com/Mafar97/MF-tweaksafe/blob/screenshots/en/04-recommended-selected.png?raw=true) | ![Moderate tweaks always say what you lose](https://github.com/Mafar97/MF-tweaksafe/blob/screenshots/en/03b-gaming-moderate.png?raw=true) |
| *Pick tweaks: nothing changes yet* | *Moderate tweaks always say what you lose* |

![Review every registry value before applying](https://github.com/Mafar97/MF-tweaksafe/blob/screenshots/en/05-review.png?raw=true)

*Review every registry value before applying*

<sub>Taken automatically by CI on a clean Windows 11 runner (tools/screenshots).</sub>

## What it will never touch

This is enforced in code ([`SafetyGuard.cs`](src/TweakSafe.Core/Safety/SafetyGuard.cs)), checked when tweaks load *and* right before every write, and covered by tests:

- Microsoft Defender / Windows Security, SmartScreen, UAC
- Windows Update and Delivery Optimization
- Firewall, BitLocker, System Restore settings, Core isolation
- Anything under `HKLM\SYSTEM` (drivers, services, boot)
- Installed apps and the Microsoft Store (it removes **no** apps, not even Edge)
- File associations, startup programs, Winlogon
- No "registry cleaner", no services disabled, no scheduled tasks deleted, no telemetry of its own.

## Only two risk levels

| Level | Meaning |
|---|---|
| ✅ **Safe** | Changes an option Windows itself offers. Nothing breaks. |
| ⚠️ **Moderate** | Safe for the system, but turns off something you might miss. **The reason is always shown on the card** before you apply it, e.g. *"Voice typing (Win+H) stops working."* |

There is no "Advanced" level. If a tweak can break something, it doesn't ship.

## What's inside (48 tweaks)

| Category | Examples |
|---|---|
| Privacy | Advertising ID, tailored experiences, activity history, Recall snapshots, diagnostic data to minimum |
| Ads and suggestions | Start menu ads, lock screen tips, silent app installs, "Let's finish setting up", File Explorer banners |
| Start and Search | Bing in Start search, search highlights, Start "Recommended" tips |
| Taskbar and Widgets | Widgets / News and Interests, Task View, Copilot button, left alignment, "End task" |
| File Explorer | File extensions, classic right-click menu, open to This PC, compact view |
| Performance | Menu delay, startup app delay, transparency, Edge running in the background |
| Gaming | Background recording, mouse acceleration, Sticky Keys popup, Game Mode |

Full list with the exact keys and values: **[docs/TWEAKS.md](docs/TWEAKS.md)**.

Windows 11 is the focus; Windows 10 (build 19041+) is supported, and tweaks that don't apply to your build are greyed out.

## Languages

Português (default), English, Español, 日本語, Tagalog. Change it at the bottom of the left menu.
Japanese and Tagalog translations may have mistakes: PRs welcome.

## Download and verify

1. Get `MFRTweakSafe-<version>-win-x64.exe` (or `-arm64`) from [Releases](../../releases/latest).
2. Check the hash: `Get-FileHash .\MFRTweakSafe-*.exe` should match `SHA256SUMS.txt`.
3. Run it. It asks for administrator rights because some tweaks are machine-wide (`HKLM`) and to create the restore point.

The `.exe` is built by [GitHub Actions](.github/workflows/release.yml) straight from this source. It is not code-signed yet, so SmartScreen may warn you ("More info → Run anyway"). Prefer to build it yourself:

```powershell
git clone https://github.com/Mafar97/MF-tweaksafe
cd MF-tweaksafe
dotnet test tests/TweakSafe.Tests
dotnet run --project src/TweakSafe.App
```

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

## Where are my backups?

`%LOCALAPPDATA%\MFR TweakSafe\snapshots\` — one `.json` and one `.reg` per change. Delete the folder whenever you like; it only affects undo history.

> Note: tweaks under `HKCU` apply to the account that runs the app. If you elevate with a *different* admin account, they apply to that account.

## For contributors

The code is split so you never need to read all of it:

| You want to… | Open only |
|---|---|
| Add or fix a tweak | one JSON file in `src/TweakSafe.Core/Tweaks/<category>/` → [docs/ADDING_A_TWEAK.md](docs/ADDING_A_TWEAK.md) |
| Fix a translation | `src/TweakSafe.Core/Localization/<lang>.json` (UI) or the tweak's JSON (tweak text) |
| Change what is off-limits | `src/TweakSafe.Core/Safety/SafetyGuard.cs` |
| Change apply/undo logic | `src/TweakSafe.Core/Engine/TweakEngine.cs` |
| Change the UI | `src/TweakSafe.App/Views/` and `ViewModels/` |

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the map. `dotnet test` validates every tweak file (blocked keys, missing translations, Moderate without a reason) and the apply/undo/rollback engine with an in-memory registry, so it runs on any OS.

## License

[MIT](LICENSE). Not affiliated with Microsoft. Use at your own risk; that's why everything is reversible.
