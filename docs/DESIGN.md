# Graphics Memory: design

"The test PC" below is a laptop with a 4 GB NVIDIA card, Intel graphics and Windows 11 build 22631, in December 2026.
What was tested is in [TESTED.md](../TESTED.md).

## Features

1. **Overview.** On top: the graphics memory available for games right now, with one bar for the whole card (Windows,
   overlays and recorders, game, apps, GPU scheduling once checked, free), refreshed about every 2 seconds.
2. **"Free up memory" box** on the Overview.
   - One sentence: "Close Medal, NVIDIA overlay and Chrome to free up to 680 MB." It changes with every tick.
   - The list of apps with ticks and MB, and one button: "Close 3 apps".
   - Reserved by Windows: how much, how much can be released, and a Release button.
   - GPU scheduling (HAGS): on or off, what it uses once checked, and a Check usage button.
   - Available for games: now, after closing apps, after releasing reserved memory. Worked out together, never added up.
3. **Apps.** Every app by its real name, with its MB and a button: Close, open its own settings, or Use Intel GPU (only if
   there is a second graphics chip and the app is not there already). Windows' own parts are listed without a button.
4. **Reserved memory.** Reserved now, recommended, and the extra for games. "How this is calculated" opens the reasons.
5. **Release / Apply.** "Show details" lists the exact changes. Needs admin permission and a restart.
6. **History.** Every change with Undo, and Reset to Windows default. Backed by a restore point and the app's own copy.
7. **Check after the restart**: "Your change worked" or "Your change didn't take effect".
8. **Tips**: monitor on the graphics card, GPU scheduling, overlays. Shown, not changed by the app.
9. **Report** to copy, without user name, PC name or folder names. The app never uses the internet.

### Text in the app

The app follows Microsoft's writing rules for Windows apps (https://learn.microsoft.com/en-us/windows/apps/design/style/writing-style):

- Lead with what matters. One idea per sentence, no introductions, active voice.
- Buttons say what happens, in one to three words, without a full stop. Sentence case everywhere.
- Problems: say what happened, then what to do next.
- **No "probably", "should", "might" or "about".** The app shows a figure, or it says plainly that it does not have it yet
  ("Usage not checked yet") and gives the button to get it.
- "Up to" is used where the result depends on something the app cannot control. "Estimated until you restart" marks the
  one prediction the app makes, and the check after the restart replaces it.
- No test history, sources or doubts on screen. Those are in this document.
- Technical names (registry values) only behind "Show details".

"Reserved by Windows" is the card minus the limit for one program. On the test PC: 595 MB by default and 238 MB with
the recommended setting, so 357 MB can be released. Other apps and Windows use that part too. So a game loses the larger of the two, the reserve or what others hold,
never both together. It is not a hard wall: programs could use a bit more than the limit in earlier tests.

### Closing apps

- "Close" asks the app to close, like clicking its X, and waits a few seconds. Only if it stays open does the app offer
  "End app", for that one app, with a warning that unsaved work is lost. It never ends an app without that second click.
- Not ticked at first: Claude (it stops running tasks), remote control (Parsec), voice chat (Discord), music, recordings and
  game launchers (Steam), each with the reason.
- Overlays from NVIDIA, AMD and Intel and the Xbox Game Bar are turned off in their own app; the button opens it.
- Never offered: Windows' own parts, the graphics driver, a running game, MSI Afterburner, RTSS and this app itself.
- Only the user's own apps, without admin rights. Just before closing, it checks that it is still the same program.
- Afterwards it measures the card again and shows what was really freed. If an app starts again by itself, it says so.

## How the best setting is calculated

- Kept free = the largest of: what Windows itself holds, 230 MB, 5 % of the card. So a game is never promised memory that is
  taken.
- The desktop figure is the typical value over time, not one moment, so the advice does not jump around.
- The app then takes the two whole percentages that keep at least that much free, including Windows' 512 and 256 MB caps.
  Never 0, and never above 95 % for one program.
- **Is it worth it?** The app works out what a game could really get with all other programs closed. Under 100 MB or
  under 2 % of the card it says: leave it as it is. Also when the setting is already within one
  point and still leaves 230 MB and 5 %, so the advice does not jump around.
- **What counts today?** If other programs hold more than Windows keeps aside, a higher limit gains 0 MB today. The app
  then says so and says to close programs first.

### Bigger cards

Windows keeps 10 % + 5 % aside, but never more than 512 + 256 = 768 MB. That ceiling is reached at 5 GB. So the bigger the
card, the less there is to gain from the limit, and the more it matters what other programs hold.

| Card | Windows' default | App says | Limit rises by | How sure |
|---|---|---|---|---|
| 4 GB (test PC, 3,962 MB) | 3,367 (85 %) | 3,724 (94 %) | 357 | measured after a restart |
| 6 GB | 5,376 (88 %) | about 5,836 (95 %) | 460 | estimate |
| 8 GB | 7,424 (91 %) | about 7,782 (95 %) | 358 | estimate |
| 10 GB | 9,472 (93 %) | about 9,728 (95 %) | 256 | estimate |
| 12 GB | 11,520 (94 %) | leave it (would add 154) | 0 | estimate |
| 16 GB | 15,616 (95 %) | leave it | 0 | estimate |
| 24 GB | 23,808 (97 %) | leave it | 0 | estimate |

These are round card sizes; real cards offer a little less. The 512 and 256 MB ceilings were read from Windows and never
tested, and no card but the one in the test PC was ever tried. It is a Windows setting, so AMD and Intel cards should follow the same
rule, but that is a guess. After each restart the app compares the real limit with its prediction and says if it was wrong.

What a game really gains is the smaller of the limit and the free memory. On the test PC, with a browser open:
up to 206 MB. With all other programs closed: up to 357 MB. The limit is also a soft number: in earlier tests one
program got 3,520 to 3,660 MB of fast memory with the 3,367 limit in force. So the real gain can be smaller still.

## Any app, also those not on the list

The list below only adds better names and hints. Every app that uses the card is shown, known or not.

1. **Name**: from the program file itself, or from its Store package, or else the file name. Its own icon and publisher too.
   Parts of the same app are added up. If there is no publisher, the app says so.
2. **Group**: Windows' own parts (in the Windows folder, or run by the system) go under "Windows". Something that fills
   the screen or sits in a Steam, Epic, Xbox or GOG game folder counts as a game. Everything else goes under "Apps".
3. **Closing**: with a window, "Close" as usual. Without a window it can only be ended, so it says that first. Apps that run
   with admin rights cannot be closed from here; the app says to close them yourself.
4. **Careful by default**: an app that is not on the list is never ticked by itself. The app does not label it.
5. **The user decides once**: ask every time, always select, never close, or it's a game. The app remembers it on that PC only.

## Known apps

Names and hints for common apps are in `src/GraphicsMemory.Core/Apps.cs`. NVIDIA overlay, Discord and Steam were checked on the test
PC. The AMD, Intel and Medal entries come from what others published online and were not checked.

- An overlay that draws inside a game (Steam, Discord) is counted in the game's own figure. The app does not look inside
  games, because anti-cheat programs may object.

## GPU scheduling (HAGS)

It is a Windows feature, not a program, and Windows gives no MB for it. What was found, reading only:

- **On or off** is read from Windows itself, per card, without admin rights. Tested: supported, off.
- **Every block on the card, with its owner.** Windows' graphics part (DxgKrnl) can write out its full list. It is not a
  documented way to do this. It gave 136.0 MB in use and 253.5 MB of leftovers, exactly the card's own totals, with nothing
  unexplained. Windows' graphics core ("System") held 3.9 MB, with HAGS off.
- **So HAGS memory should show up in that "System" line.** Its figure is also in an ordinary Windows counter, so no admin
  rights and no recording are needed for it. NOT TESTED: HAGS is off on the test PC. Part of it could also sit inside each app's own
  figure. The part the NVIDIA driver keeps for itself (134 MB) seems the same with HAGS on and off.
- **To prove it**: read the figures, turn HAGS on, restart, read again. For a user who has HAGS on,
  the "Check usage" button compares the same figure with HAGS off, after one restart.
- The app never switches HAGS itself. The button opens Windows Settings; NVIDIA frame generation needs HAGS on.
- In one game, turning it off gained nothing on the test PC. An online report speaks of nearly 1 GB on an 8 GB card; not confirmed.

The full list needs a right that not every account has (Performance Log Users has it). The app does not depend on it.

## Which figures the app trusts (measured)

| Figure | Source | Result against the full list |
|---|---|---|
| Whole card, in use + leftovers | `GPU Adapter Memory`, Dedicated Usage | exact, and within 5 MB of nvidia-smi |
| In use / free / leftovers apart | D3DKMTQueryStatistics, type 17 (undocumented) | exact, adds up to 3,962 MB |
| Each app, with its leftovers | `GPU Process Memory`, **Dedicated Usage** | exact for all apps, to 0.1 MB |
| Windows desktop (dwm, explorer, csrss) | the same counter | **wrong**: 748 MB instead of 46, 115 instead of 91, 29 instead of 12; shared memory counts more than once |
| Windows itself | whole card minus all apps | so this is calculated, not read |

Local Usage per app is not used: it leaves the leftovers out, so apps look too small (a browser: 15 MB instead of 106).

**Leftovers** are memory an app no longer needs but still holds. When a test program filled the card, Windows gave back only
about 50 of 305 MB, even though the test program then had to use slow memory. So leftovers count as taken. Closing the app
should give them back: closing a browser freed 161 MB, and its counter had said 160. That was seen once.

Still to check: the same comparison while a real game runs.

## How it is packaged

- **One folder with an .exe.** No installer. Delete the folder to remove the app; an optional Start menu shortcut.
- .NET and the Windows App SDK sit inside the folder, so nothing else has to be installed. Measured: 177 MB, 67 MB zipped. .NET takes 77 MB, WinUI and the Windows App SDK 68, the link between
  C# and Windows 25, the app itself 3.5. A smaller build (88 MB) crashed on the Apps page, so it is not used.
- **Two programs**: the window (no admin rights) and a small helper that starts only for apply and undo, with the
  Windows admin question. The helper can only write or delete the two limit values, only 1 to 10 % and 1 to 5 %, and
  only put back values it saved itself. The app itself recommends at least 2 %, and at least 5 % together. A person can go lower
  with Custom, on any card, after a warning.
- The helper reads and saves the old values itself just before writing. Backups go to a folder in `C:\ProgramData`
  that programs without admin rights can read but not change.
- Windows will say "Unknown publisher", because there is no paid certificate.
- Intel GPU choices are user settings, so the window writes them. Only the GPU part of an entry changes; Auto HDR
  settings in the same entry stay.
- Programs often keep a little memory on the NVIDIA card even when set to Intel. The app says so instead of promising it all back.
- Not chosen: an MSIX/Store package. It needs a trusted certificate, and it can redirect the settings the app must change.

## Apply, step by step

1. The window says what will happen, with the exact changes behind "Show details". The user clicks Release, then Yes in the Windows question.
2. The helper saves the old values and reads the copy back.
3. The helper asks Windows for a restore point and checks that a new one is really in the list. If not, it stops with
   nothing changed, and the window asks whether to go on. Going on needs a second admin question.
4. The helper writes both values and reads them back. If the second write fails, the first one is put back.
5. The window says a restart is needed. It never restarts by itself.

"Undo" puts back what was there before that change. "Reset to Windows default" deletes both values.
These differ when the values were changed outside the app before.

## Look

Left menu and cards like Windows Settings, light or dark with Windows, Windows' accent colour for buttons only.
The see-through Mica background shows only when transparency effects are on in Windows.

## How it is built

- C# on .NET 10, WinUI 3 from the Windows App SDK
  2.7.2, CommunityToolkit settings cards 8.3 and MVVM 8.4.2, System.Management 10.0.16 (helper only), MSTest 4.5.3.
- `src\GraphicsMemory.Core` calculates, reads and backs up; `src\GraphicsMemory.App` is the window; `src\GraphicsMemory.Helper` is the
  admin part; `tests` has the unit tests and `Probe`, which prints the figures without a window.
- Unit tests: 4, 6, 8 and 12 GB, no NVIDIA card, missing values, already raised, wrong type, and a write
  that fails half way. They never touch the real Windows values.
