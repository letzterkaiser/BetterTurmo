# Changelog

## Unreleased

- Settings > Updates: "Install update now" downloads the new installer, checks its SHA-256, closes BetterTurmo, installs, and starts the new version. "Install new versions automatically" does this on its own, but never while a game is on the screen or the editor has unsaved changes.
- Only copies set up by the installer can update themselves; a copy built from source still gets the notice and the download link.

## 1.2.1

- Settings has a "Check now" button for the update check.

## 1.2.0

- Export a theme to a single `.btheme` file (with its photos) and import one, with safety checks on imported files.

## 1.1.0

- AMD and Intel GPU readings (load, temperature, power, memory, fan) when there is no NVIDIA card. New sensors: per-thread CPU load, CPU fan, GPU fan, hottest disk.
- Now Playing sensors and theme (Windows media controls, with album art).
- Weather sensors (Open-Meteo) and a focus/break timer, with a new Desk theme.
- Screen goes dark while locked or asleep; optional dim schedule.
- Theme rotation, Ctrl+Alt+Shift+Left/Right hotkeys and a tray Theme menu.
- Update check against the latest GitHub release.

## 1.0.1

- Installer: asks you to close a running BetterTurmo first, and removes the "Start with Windows" entry when you uninstall.
- Releases made by the workflow now also include `EkranBridge.jar`.
- Removed the one-time move from the old "Ekran" settings folder.

## 1.0.0

First public release.

- Theme engine and editor (text, clock, bars, rings, graphs, gradients, photos, web pages) with undo/redo.
- Live PC sensors: CPU, RAM, GPU (NVIDIA), network, disk. CPU temperature, power and clock through LibreHardwareMonitor.
- SimHub racing dash, ETS2/ATS truck navigation dash and a mirror of SimHub's Route Advisor.
- Minecraft: JourneyMap live map that follows the player, and BetterQuesting progress through the optional `EkranBridge` mod.
- Windows installer (self-contained, per-user), tray icon, start with Windows.
