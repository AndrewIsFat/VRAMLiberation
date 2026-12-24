# Graphics Memory

A Windows 11 app that shows what is using your graphics card's memory, closes apps you don't need, and releases memory that
Windows keeps in reserve. It looks and works like Windows Settings.

![Overview, dark and light, with example figures](docs/overview.png)

> **Early version.** Reading the figures and closing apps are tested. Releasing reserved memory, undoing it and the restore
> point are not yet tested on a real system. See [TESTED.md](TESTED.md).

## What it does

| Page | What you can do there |
|---|---|
| Overview | See what is available for games, select apps and close them, release reserved memory |
| Apps | Every app with its memory; close it, open its own settings, or run your browser on the Intel GPU |
| Reserved memory | Reserved now, recommended, how it is calculated; choose Recommended or Custom on any card, Apply and Reset |
| Tips | Monitor, GPU scheduling (HAGS), overlays |
| History | Undo a change, reset to Windows default, open System Restore |
| Report | Copy the figures as text, without personal info |

The window runs without admin rights. Only releasing, undoing and resetting ask for admin permission. Windows then shows
"Unknown publisher", because the app has no paid certificate. The app never goes online and never restarts your PC by itself.

More memory doesn't always mean higher fps.

## Build and start it

You need Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

    powershell -ExecutionPolicy Bypass -File build.ps1

This runs the tests and writes `dist\GraphicsMemory`. Open that folder and double-click `GraphicsMemory.exe`. The first build
downloads packages by Microsoft and the .NET Community Toolkit from nuget.org into `.tools\packages` (about 0.5 GB).

Nothing is installed. To remove the app, delete the folder. Two small data folders stay: `%LOCALAPPDATA%\GraphicsMemory`
(your choices) and, after the first change to reserved memory, `C:\ProgramData\GraphicsMemory` (backups).

Close the app before you play: its own window uses about 40 to 55 MB of graphics memory.

## Custom values

![Custom values with a warning, with example figures](docs/custom.png)

**Reserved memory**, **Amount to reserve**, **Custom** shows two sliders: 1 to 10 % and 1 to 5 %. They work on every card, also
where the app has nothing to recommend. Below the recommended minimum (230 MB or 5 % of the card, never more than Windows' own
default) the app warns you and lets you go on. 0 % is left out, because what Windows does with it is not known.

## Look at other situations

These show made-up figures and change nothing (in a terminal, from `dist\GraphicsMemory`):

    .\GraphicsMemory.exe --example 8gb

Other names: `4gb`, `12gb`, `16gb`, `game`, `restart`, `worked`, `failed`, `custom`, `nocard`. Add `--theme light` or
`--theme dark`.

How it works inside: [docs/DESIGN.md](docs/DESIGN.md).
