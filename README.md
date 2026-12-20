# BetterTurmo

A replacement for the vendor TURMO app for the 3.5" USB secondary display (480x320, serial). It draws themes made of text, bars, rings, graphs and photos, has a theme editor, shows live PC sensors, and switches to a game dash while a game runs.

- **System sensors**: CPU, RAM, GPU (NVIDIA), network, disk. CPU temperature needs administrator rights and the PawnIO driver.
- **Racing**: SimHub's local web API fills a Race Dash.
- **Truck sims**: ETS2 / ATS navigation through SimHub (Truck Nav, and a mirror of SimHub's Route Advisor).
- **Minecraft**: a live JourneyMap web map that follows the player, and BetterQuesting progress through the small client mod in `mod/`.

## Build

Needs the .NET 8 SDK and Windows (WPF, WebView2 runtime).

```
cd app
dotnet build BetterTurmo.csproj -c Release
bin\Release\net8.0-windows\BetterTurmo.exe --selfcheck   # writes selfcheck.txt next to the exe
```

Settings and your own themes are kept in `%APPDATA%\BetterTurmo`.

## Minecraft quest mod (`mod/`)

`mod\build.ps1` builds `EkranBridge.jar` with a plain JDK (Forge 1.12.2, BetterQuesting read by reflection). Put it in the instance's `mods` folder. It serves loopback-only JSON on port 8765.
