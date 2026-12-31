# Draft post for Reddit

Suggested subreddits: r/Windows11, r/Windows10, r/software, r/opensource. Read each sub's self-promotion rules first; some only allow it on certain days or require you to be active there.

**Title:** I made an open-source Windows tweak panel where every change can be undone in one click (no "advanced" mode, never touches Defender/Updates)

**Body:**

I got tired of debloat scripts that change hundreds of things with no way back, so I built **MFR TweakSafe**:

- You flip switches, then a review screen shows **every registry value** that will change (current → new) before anything is written.
- A snapshot (JSON + a `.reg` you can double-click) is saved **before** each apply. Undo is one click, or "restore everything to original".
- If Windows refuses any single write, the whole batch is rolled back.
- Only two levels: **Safe** and **Moderate**. Moderate tweaks always say what you lose (e.g. "Voice typing stops working").
- Hard-coded never-touch list: Defender, Windows Update, UAC, SmartScreen, Firewall, BitLocker, anything under HKLM\SYSTEM, installed apps. No app removal, no service disabling, no "registry cleaner".
- 48 tweaks (Start ads, Bing in search, Widgets, telemetry to minimum, classic context menu, file extensions, menu delay, mouse acceleration…), every one documented with exact keys in TWEAKS.md.
- Windows 11 focus, works on 10. UI in Portuguese, English, Spanish, Japanese and Tagalog.
- C# / .NET 10 / WPF, MIT license, release `.exe` built by GitHub Actions with SHA256 sums.

Repo: https://github.com/Mafar97/MF-tweaksafe

Feedback welcome, especially tweaks you think are mislabeled as Safe, and translation fixes.

*(Add 2–3 screenshots from the CI "screenshots" artifact. Posts with images do much better.)*
