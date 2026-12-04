# Changelog

English notes for the Release notes window (embedded in the exe, Settings › About › Release notes). Same versions, same order as CHANGELOG.md; tools\yayinla.ps1 moves [Unreleased] into the new version in both files.

## [Unreleased]
Your CPU and GPU are now set together in one profile. The system monitor was renewed and shows fan speed, and new protections for overheating and sleep arrived.

### Added
- English interface: pick it in Settings › Appearance › Language; Auto follows the Windows language
- installer: you can now use it with a setup file or without installing, from a single folder; uninstalling also undoes the limits
- shared profiles: every profile sets the CPU and the GPU together; "+ New profile" under the list saves the current setting
- temperature protection: warns you when the degree you chose is passed; if you like, it switches to a quiet profile and returns once cooled
- fan speed: shown on the CPU and GPU cards in the system monitor
- moving profiles: save your profiles to a file and carry them to another computer
- theme choice: pick Auto, Light or Dark in Settings
- update news: tells you in the tray and in Settings when a new version is out

### Changed
- new name: the program is now pcCeiling; it limits the GPU as well as the CPU
- simpler Speed limit: the ceiling, when it applies and Turbo come first; the other settings sit under Advanced, with what they do
- editing a profile: when you change a setting the profile stays selected and shows "edited"; Save or Revert is up to you
- system monitor: all cards share one layout, each with one standout value
- layout for your screen: the window arranges itself for a wide or a tall screen

### Fixed
- coming back from sleep: limits are applied again by themselves when the computer wakes up
- GPU error: when the driver gives a momentary error, the program retries by itself
- long profile names: no longer cut off in the list; the name on top, the limits below

## [0.12.0]

### Added
- GPU power graph: the system monitor draws the GPU's watts over time
- three pages, one size: Speed limit, System monitor and Settings fit a 1080p screen without scrolling
- signature: the emblem and signature sit in Settings › About

## [0.11.0]

### Added
- GPU power target: pick a watt value and the program adjusts the GPU's clock cap to match
- GPU clock cap: the card's top speed can be limited by hand
- side notes: written as a small faint line underneath instead of in brackets

## [0.10.1]

### Fixed
- GPU power reading: impossible jumps like 590 W on an 80 W card are no longer shown

## [0.10.0]

### Added
- new look: light and dark theme, following Windows
- Settings page: switches for startup, tray and game options
- profiles: arranged in any order with the up and down buttons

## [0.9]

### Added
- tray modes: the program can run in the tray and you change profiles from there
- deleting profiles: you can delete your own profiles

## [0.8]

### Added
- RAM, storage and network: the system monitor shows memory, disk and network use
- layout for your screen: the window fits the height of the screen

## [0.7]

### Added
- system monitor: CPU, GPU and FPS appear together

## [0.6]

### Added
- single-core indicator: the fastest core is shown on its own
- Intel support: P and E cores are recognized
- moved program: the exe repairs itself when moved to another folder

## [0.5]

### Added
- CPU temperature and fan speed: temperature is shown, and fan speed is read on HP computers

### Fixed
- Game Mode: fixed so Windows Game Mode no longer breaks the limit

## [0.4]

### Added
- new interface: cards, a graph, instant apply and a custom setting
- app icon: the program appears with its own icon

## [0.3]

### Fixed
- accurate live speed: the shown frequency moved closer to the real value
- high minimum processor state: the limit now holds at values like 80%

## [0.2]

### Fixed
- best performance mode: the limit is now applied in this power mode

## [0.0.1]

### Added
- first version: CPU frequency ceiling and turbo setting
