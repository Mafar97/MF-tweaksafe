# Adding or fixing a tweak

A tweak is **one JSON file**. You don't need to touch any C# code.

1. Create `src/TweakSafe.Core/Tweaks/<category>/<name>.json`. Categories: `privacy`, `ads`, `start`, `taskbar`, `explorer`, `performance`, `gaming`.
2. Run `dotnet test`. It tells you exactly what's wrong (blocked key, missing language, Moderate without a reason…).
3. Run `dotnet run --project tools/TweakDocs` to refresh `docs/TWEAKS.md`.

```jsonc
{
  "id": "privacy.advertising-id",        // "<category>.<name>", unique
  "category": "privacy",
  "risk": "safe",                         // "safe" or "moderate". Nothing else is accepted.
  "recommended": true,                    // optional, safe only: included in "Select recommended"
  "windows": { "minBuild": 22000 },       // optional: minBuild / maxBuild (22000 = first Windows 11)
  "restart": "none",                      // none | explorer | signout | reboot
  "changes": [
    {
      "key": "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\AdvertisingInfo",
      "name": "Enabled",                  // "" = the key's (Default) value
      "type": "dword",                    // dword | qword | string | expandstring
      "value": 0,                         // written when the tweak is ON
      "default": 1                        // Windows' own value; null/omitted = value absent
    }
  ],
  "text": {
    "pt-BR": { "title": "…", "description": "…" },
    "en":    { "title": "…", "description": "…" },
    "es":    { "title": "…", "description": "…" },
    "ja":    { "title": "…", "description": "…" },
    "tl":    { "title": "…", "description": "…" }
    // moderate tweaks also need "whyModerate" in every language:
    // what the user loses, in one plain sentence.
  }
}
```

## Rules a tweak must follow

- **Registry only**, inside `HKCU\Software`, `HKCU\Control Panel` or `HKLM\SOFTWARE`, and outside the blocked list in `SafetyGuard.cs`.
- It must be something Windows exposes itself (a Settings toggle, a documented policy, a well-known per-user value). No undocumented hacks, no "performance" placebo values.
- If turning it on makes any feature stop working, it is **Moderate** and `whyModerate` must say which.
- If it can break Windows, an app, updates or security, it does not belong here.
- `default` must be the real Windows default, so turning it off works even without a snapshot.
