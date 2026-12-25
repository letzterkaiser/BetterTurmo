<img src="app/logo.png" width="96" align="right">

# BetterTurmo

A free replacement for the vendor TURMO app, for the 3.5" USB secondary display (480x320). It draws themes made of text, clocks, bars, rings, graphs, gradients, photos and web pages, comes with a theme editor, shows live PC sensors, and switches to a game dash while a game runs.

| System | Racing (SimHub) | Truck sims (ETS2 / ATS) | Minecraft quests |
|---|---|---|---|
| <img src="docs/console.png" width="220"> | <img src="docs/race-dash.png" width="220"> | <img src="docs/truck-nav.png" width="220"> | <img src="docs/minecraft-quests.png" width="220"> |

| Now playing | Desk (clock, weather, timer) |
|---|---|
| <img src="docs/now-playing.png" width="220"> | <img src="docs/desk.png" width="220"> |

More of the 28 built-in themes:

<img src="docs/themes.png" width="900" alt="Fourteen of the built-in themes">

*Screenshots use demo data.*

## Features

- **Theme editor** with undo/redo, layers, groups, photos, and a live preview on the screen. Your own themes are saved as JSON in `%APPDATA%\BetterTurmo\themes`.
- **Share themes**: Export a theme to one `.btheme` file (photos included) and Import one from someone else on the Themes page. Imports are checked first: nothing is overwritten, and a theme that loads web pages asks you before it is added.
- **System sensors**: CPU (total and per thread), RAM, GPU (NVIDIA through NVML; AMD and Intel through LibreHardwareMonitor, no administrator needed), network, disk. CPU temperature, power and clock, the CPU fan and the hottest disk temperature need administrator rights and the [PawnIO](https://pawnio.eu) driver (the app offers to install it).
- **Now playing**: song, artist, progress and album art from Windows' media controls (Spotify, browsers, players). No account needed.
- **Weather and a focus timer**: weather from [Open-Meteo](https://open-meteo.com) for the city you type (only the city name leaves your PC), and a focus/break timer you start from Settings or the tray menu. Both feed the **Desk** theme.
- **Screen power**: the screen goes dark while the PC is locked or asleep, and can dim on a daily schedule.
- **Slideshow and quick switch**: pick *Slideshow* on the Themes page to take turns between the themes you choose, press Ctrl+Alt+Shift+Right / Left to switch from anywhere, or pick from the tray menu.
- **Updates**: tells you when a new release is out, and installs it with one click (**Settings > Updates**) or automatically if you turn that on. Every update is signed on the maintainer's PC, and one without a valid signature is not installed. Only copies set up with the installer can update themselves.
- **Racing**: [SimHub](https://www.simhubdash.com)'s local web API fills the Race Dash (RPM bar, gear, speed, laps, fuel, tyres). Works with any game SimHub supports.
- **Truck sims**: ETS2 / ATS navigation through SimHub (Truck Nav), or a mirror of SimHub's own Route Advisor dash.
- **Minecraft**: a live [JourneyMap](https://journeymap.info) web map that follows the player, plus BetterQuesting quest progress through a small client mod (see below).
- **Game auto-switch**: a game theme is shown while a game runs, then the screen returns to your normal theme.
- Tray icon, start with Windows, brightness, mirror/invert, adjustable frame rate.

## Install

1. Download `BetterTurmo-Setup-<version>.exe` from the [Releases](../../releases) page and run it. No .NET install is needed, and it installs for your user only (no administrator prompt).
2. Plug in the display, start BetterTurmo, and pick a theme.

The installer is not code-signed, so Windows SmartScreen may warn on first run ("More info" > "Run anyway").

**Requirements:** Windows 10/11 64-bit, the Microsoft Edge WebView2 runtime (already part of Windows 11; only needed for the web-page widget used by the Route Advisor and Minecraft map), and a TURMO-type 3.5" USB display. It was developed and tested on a 480x320 model that shows up as a serial (COM) port; the WinUSB protocol variant is implemented but untested. The original TURMO app must not be running at the same time.

## Game dashes

- **SimHub**: start SimHub and leave its web server on (default port 8888, change it in Settings > Games). BetterTurmo reads it; nothing to install in SimHub.
- **ETS2 / ATS**: choose the *Truck simulators* theme in Settings > Games. Navigation data comes from SimHub's truck telemetry.
- **Minecraft map**: enable JourneyMap's web map in-game (default port 8080), then set the *Minecraft theme* to *Minecraft Map*.
- **Minecraft quests**: put `EkranBridge.jar` (from the Releases page) in the instance's `mods` folder (Forge 1.12.2 with BetterQuesting) and set the theme to *Minecraft Quests*. The mod only listens on `127.0.0.1:8765` and only reads quest progress. It is client-side: a server that checks client mod lists may need it allowed.

## Troubleshooting

BetterTurmo writes `link.log`, `simhub-sample.json` and `journeymap-sample.json` to `%APPDATA%\BetterTurmo`. The Settings page shows the live status of each game source. If a dash stays empty, the status line says why (for example "SimHub sends no navigation data").

## Build from source

Needs the .NET 8 SDK on Windows.

```
cd app
dotnet build BetterTurmo.csproj -c Release
bin\Release\net8.0-windows10.0.19041.0\BetterTurmo.exe --selfcheck   # writes selfcheck.txt next to the exe
```

- Installer: `installer\build.ps1 <version>` (needs [Inno Setup 6](https://jrsoftware.org/isinfo.php)). `installer\release.ps1` builds, signs and publishes a release from the maintainer's PC; the signing key is never on GitHub.
- Logo: `app\make-logo.ps1` regenerates `logo.png` and `logo.ico`.
- Minecraft mod: `mod\build.ps1` builds `EkranBridge.jar` with a plain JDK (Forge 1.12.2's universal jar is needed for the `@Mod` annotation; the script expects the Prism launcher's copy). BetterQuesting is reached by reflection, so no Gradle setup is needed.

## Credits and licences

BetterTurmo is MIT licensed (see [LICENSE](LICENSE)). It uses [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0), [System.IO.Ports](https://github.com/dotnet/runtime) and Microsoft Edge WebView2 (see their licence terms). Built-in themes use the JetBrainsMono Nerd Font if it is installed and fall back to Consolas otherwise.

This is an independent project. It is not affiliated with or endorsed by TURMO, SimHub, JourneyMap, BetterQuesting, Mojang or SCS Software; all names belong to their owners.
