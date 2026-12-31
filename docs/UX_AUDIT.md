# UX audit: MFR TweakSafe v0.1

## Goal
Check that a first-time user can understand, apply and undo tweaks safely, and that the app is ready to show on Reddit.

## Context
Windows 10/11 desktop app (WPF, Fluent theme). Primary users: home users and gamers who distrust "debloaters". Critical tasks: find a tweak, understand its risk, apply with a preview, undo. Constraints: nothing irreversible, nothing unsafe, five languages, Portuguese by default.

## Method
- Input: **screenshots of the real app** taken by CI on a Windows 11 (build 26100) runner at 1024×768 with UI Automation (`tools/screenshots/capture.ps1`), in Portuguese and English, plus a review of the XAML and view models.
- Criteria: Nielsen heuristics, WCAG-oriented checks (names, keyboard, color not as only signal), error and edge cases.
- Screenshot audit disclosures: hover states and live focus order could not be observed at runtime; console/network checks are not applicable to a desktop app. Interaction findings below come from code review and have lower confidence.

## Findings

| # | Element | Issue | Heuristic | Severity | Evidence | Recommendation | Status |
|---|---|---|---|---|---|---|---|
| 1 | Main window | Default size 1180×780 is larger than a 1024×768 screen: the window opens off-screen and the pending bar is hidden behind the taskbar | Flexibility, visibility | Major | `01-welcome.png` (window cut on the left and bottom) | Clamp size to the work area and center | **Fixed** |
| 2 | Left menu | Two items look selected at once (e.g. "All tweaks" and "About") because the menu is two lists | Consistency | Major | `07-about.png` | Clear the other list on selection | **Fixed** |
| 3 | About page | Says the app "doesn't download anything", which became false with the updater; a trust problem for this audience | Match with reality | Major | `07-about.png` | Say it only goes online for its own optional update check | **Fixed** |
| 4 | Icon + text buttons | Undo, Select recommended, Restore everything, Open backups had no accessible name (content is a StackPanel) | WCAG 4.1.2 | Major | XAML review | Set `AutomationProperties.Name` | **Fixed** |
| 5 | First run | Flipping a switch doesn't apply anything; nothing told the user | Learnability | Major | Design review | Welcome banner explaining review-then-apply | **Fixed** (`01-welcome.png`) |
| 6 | Search box | Only ~150 px wide at 1024 px; placeholder truncated | Aesthetics | Minor | `01-welcome.png` | Fill available space up to 440 px | **Fixed** |
| 7 | Counts | Menu said 46, header said 48 (menu excluded tweaks for other Windows versions) | Consistency | Minor | `01-welcome.png` | Same rule for both | **Fixed** |
| 8 | Tweak list | Tweaks that don't apply to this Windows (greyed) were mixed into the list | Visibility | Minor | `03-taskbar.png` | Sort them last | **Fixed** |
| 9 | Review window | "Apply (30)" counted registry values while the bar said "22 pending changes" | Consistency | Minor | `05-review.png` vs `04-recommended-selected.png` | "22 tweaks · 30 registry values" summary, plain "Apply" | **Fixed** |
| 10 | Select recommended | No feedback when nothing new was selected | Visibility of status | Minor | Code review | Banner with count, or "already on" | **Fixed** |
| 11 | Banner after undo | Offered "Undo" again, which actually means redo | Match with mental model | Minor | Code review | Offer undo only after an apply | **Fixed** |
| 12 | History | Undo button on "undo" entries (a redo in disguise) | Match with mental model | Minor | Code review | Only change entries can be undone; undo-all covers the rest | **Fixed** |
| 13 | Search clear button | Screen reader name was "Dismiss" | WCAG 2.4.6 | Minor | XAML review | Name it "Clear search" | **Fixed** |
| 14 | Menu lists | List named "All tweaks", same as an item; ambiguous for screen readers and automation | WCAG 2.4.6 | Minor | CI script picked the wrong element | Name lists "Tweak categories" / "Menu" | **Fixed** |
| 15 | Toolbar | At minimum width the checkbox text could clip | Aesthetics | Minor | Layout review | Dock button and checkbox right, search fills | **Fixed** |
| 16 | Status label | "Off" next to an off switch repeats information | Minimalism | Suggestion | `02-privacy.png` | Keep (it becomes "Will turn on" when pending, which is useful) | Open |
| 17 | Icon glyphs | Narrator may read private-use glyph characters inside buttons | WCAG 1.1.1 | Minor | Code review | Explicit names already set on key buttons; consider `AutomationProperties.Name=""` on decorative glyphs | Open |
| 18 | Undo of an older entry | Restores older values even if a newer change touched the same value, without a preview | Error prevention | Minor | Engine review | Show the review window for undo too | Open |
| 19 | Download | The .exe is unsigned, so SmartScreen warns; Reddit users read this as a red flag | Trust | Major | Release process | Sign releases (SignPath offers free signing for open source) | Open |
| 20 | Translations | Japanese and Tagalog texts are not reviewed by native speakers | Language | Minor | — | Ask for review in the Reddit post; note already shown in About | Open |

## Accessibility findings
- Switches are real CheckBoxes: Space toggles, screen readers get "title, risk, status".
- Risk is never color-only: badge text + icon, and Moderate always shows its reason as text on the card.
- Keyboard: Ctrl+F search, Ctrl+Enter review, Esc closes review, Enter applies; visible focus ring on switches.
- Live regions: banner (assertive), pending bar (polite), busy text (assertive).
- Not verified: high contrast, 150–200% scaling, dark mode, Narrator walkthrough.

## Edge and error-case coverage
- Windows refuses a write (protected keys): whole batch is rolled back; banner explains. Covered by tests.
- Restore point disabled or rate-limited (24 h): user is told and can continue with the app's own backup.
- Value changed outside the app: card shows "Partial".
- Tweak not for this Windows build: greyed, explained, sorted last.
- Damaged snapshot file: skipped, never deleted.
- Update download corrupted: SHA-256 mismatch, nothing replaced. Offline: silent at startup, explicit message on manual check.
- Closing with pending changes or during an apply: confirmation / blocked.

## Interview insights
No user interviews yet. Recommended prompts for the first Reddit feedback round: *"What would you click first?"*, *"Was anything labeled Safe that you'd call risky?"*, *"Did you trust the undo enough to try a Moderate tweak?"*

## Prioritized remediation plan
- **Quick wins:** done (items 1–15).
- **Planned:** review window for undo (18), decorative glyph names (17), native-speaker review (20).
- **Strategic:** code signing for releases (19).

## Summary
- Critical: 0
- Major: 6 (5 fixed, 1 open: code signing)
- Minor: 13 (10 fixed, 3 open)
- Suggestions: 1

## Ship recommendation
**Ship with conditions.**

## Conditions for ship
1. Make the repository public (also required for the in-app updater to see releases).
2. Publish releases by bumping `<Version>` in `Directory.Build.props` (the Release workflow builds and attaches the .exe), and state in the post that the .exe is unsigned and built by GitHub Actions, with SHA-256 sums.
3. Try it once on a real Windows 11 PC: apply "Select recommended", restart Explorer, then "Restore everything to original".

## Confidence and gaps
High confidence on layout, text and consistency (real screenshots). Medium on interaction (from code review and automated clicks, no manual session). Not covered: dark mode, high contrast, high DPI, Windows 10 rendering, Narrator.
