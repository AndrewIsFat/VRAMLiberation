# VRAM Liberation

A Windows 11 app that shows what is using your graphics card's memory, closes apps you don't need, and releases memory that
Windows keeps in reserve. It looks and works like Windows Settings.

![Overview, dark and light, with example figures](docs/overview.png)

> **Early version.** Changing the setting, the restore point, undo and reset are tested on a real Windows 11 machine without a
> graphics card. The effect after a restart was measured on one 4 GB NVIDIA card only. See [TESTED.md](TESTED.md).

## Download

1. Get `GraphicsMemory-….zip` from [Releases](https://github.com/AndrewIsFat/VRAMLiberation/releases).
2. Right-click it, **Extract All**. Don't start the app from inside the zip.
3. Open the folder and double-click `GraphicsMemory.exe`.

You need 64-bit Windows 11 and a graphics card with its own memory. Nothing gets installed. The app is not signed, so Windows can
show "Windows protected your PC" the first time. GitHub builds the download from the code on this page, and you can also
[build it yourself](#build-it-yourself).

To remove the app, delete the folder. Two small data folders stay: `%LOCALAPPDATA%\GraphicsMemory` (your choices) and, after the
first change to reserved memory, `C:\ProgramData\GraphicsMemory` (backups).

Close the app before you play: its own window uses about 40 to 55 MB of graphics memory.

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

## Custom values

![Custom values with a warning, with example figures](docs/custom.png)

**Reserved memory**, **Amount to reserve**, **Custom** shows two sliders: 1 to 10 % and 1 to 5 %. They work on every card, also
where the app has nothing to recommend. Below the recommended minimum (230 MB or 5 % of the card, never more than Windows' own
default) the app warns you and lets you go on. 0 % is left out, because what Windows does with it is not known.

## Look at other situations

These show made-up figures and change nothing (in a terminal, from the app's folder):

    .\GraphicsMemory.exe --example 8gb

Other names: `4gb`, `12gb`, `16gb`, `game`, `restart`, `worked`, `failed`, `custom`, `nocard`. Add `--theme light` or
`--theme dark`.

## Build it yourself

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

    powershell -ExecutionPolicy Bypass -File build.ps1

This runs the tests and writes `dist\GraphicsMemory`. The first time it downloads packages by Microsoft and the .NET Community
Toolkit from nuget.org into `.tools\packages` (about 0.5 GB).

How it works inside: [docs/DESIGN.md](docs/DESIGN.md).
