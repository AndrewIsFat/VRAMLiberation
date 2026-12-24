# What was tested (25 Dec 2026)

On one PC: Windows 11 build 22631, a 4 GB NVIDIA laptop card plus Intel graphics. Other card sizes and makers were only tested
with made-up figures.

## Works

| What | Result |
|---|---|
| Unit tests (calculation, backup, undo, failing writes, damaged backups, bad requests, app names) | all 59 pass |
| Whole card compared with Windows' own full list of memory blocks, same moment | 833.0 and 833.0 MB |
| Whole card compared with `nvidia-smi` | within 7 MB |
| Each app compared with the full list | equal to 0.1 MB, except this app itself (12 MB too high, one block counted twice) |
| Ending an app: a test program holding 300 MB | shown as 301 MB, Cancel kept it, End app ended it, "289 MB freed" |
| Closing a normal test window, and one that refuses to close | closed; the other one stayed until "End" |
| Custom values on 4 and 16 GB examples, clicked through | live result, warning below the minimum, Cancel, "Release anyway" |
| All pages, pop-ups, light and dark, narrow window | looked at, no errors logged |
| Starting it three times at once | one window |
| Own load | 1 % of one processor core, 168 MB of normal memory, 40 to 55 MB of graphics memory |
| The admin part, started without admin rights and with bad requests | refuses all of them, changes nothing |

## NOT tested yet

- **Release, Undo and Reset for real**: the admin question, the restore point, writing the two values, the check after a restart.
  The code is tested on a stand-in and on a scratch registry key, never on the real values.
- Any custom value other than 4 and 2. Only that pair was used on a real card (from a script, 3,724 MB after a restart).
- Closing real apps such as a browser.
- Memory used by HAGS: HAGS is off on the test PC. That the measured difference is all HAGS memory is not confirmed.
- "Use Intel GPU" and remembered choices when the app is started from Explorer.
- Transparency effects on, AMD and Intel cards, cards other than 4 GB.
