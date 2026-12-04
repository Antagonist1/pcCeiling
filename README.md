# pcCeiling

**CPU & GPU throttling for Windows laptops**

Türkçe: [README.tr.md](README.tr.md)

Put a ceiling on your CPU and GPU: cooler, quieter, longer on battery.

<p align="center">
  <img src=".github/img/speed-limit.png" alt="Speed limit page: CPU ceiling and GPU power target" width="46%">
  <img src=".github/img/system-monitor.png" alt="System monitor page: CPU, GPU, FPS, RAM, disk, network, fan" width="46%">
</p>

The interface is in Turkish and English (Settings › Appearance › Language; Auto follows Windows).

## What it does

- **CPU ceiling.** Caps the processor's top frequency and "maximum processor state" in the Windows power plan, with a Turbo Boost switch. Set it to apply always, only on battery, or only on AC, or use separate limits for each.
- **GPU power target.** Pick a watt value for an NVIDIA GPU. The driver on most laptops refuses to change the real power limit, so pcCeiling measures the GPU's power once a second and moves the core clock cap to hold your target.
- **GPU clock cap.** Or lock the GPU's top clock to a fixed value.
- **Profiles.** One profile sets the CPU and the GPU together. Switch from the window or the tray menu; export and import them as a file.
- **System monitor.** CPU, GPU, FPS, RAM, disk, network and fan speed, live, with graphs.
- **Temperature protection.** Warns you when the CPU or GPU passes a temperature you choose, and can switch to a quieter profile until it cools down.
- **Lives in the tray.** Starts with Windows if you want, remembers your last profile, re-applies the limits after sleep, light and dark themes.

## Who it's for

Best for **NVIDIA gaming laptop owners** whose machine runs hot, loud or short on battery. pcCeiling does not control the fans: it cuts the power that high clock speeds burn. Less power means less heat, so the fans slow down and get quieter on their own.

- **Gaming on a laptop.** Hold the GPU at a watt value you pick (say 50 W) for lower temperatures and fan noise, and lose little frame rate.
- **Quiet work and meetings.** A "Quiet" profile lowers the clock speeds while you type, browse or call, so the machine stays cool and the fans stay quiet.
- **Battery days.** Cap the CPU only on battery and leave full speed on AC; the limit follows the plug by itself.
- **Summer heat and dusty fans.** Temperature protection switches to a quieter profile when a degree you set is passed, then returns once it cools.

It is less useful on a desktop PC, and the GPU features need an NVIDIA card.

## Requirements

- Windows 10 or 11.
- .NET Framework 4.5 or newer (already part of Windows 10 and 11).
- NVIDIA GPU for the GPU features. CPU limits work without one.
- Admin mode (Settings › Admin mode, one UAC prompt, then it starts elevated without asking again) for the GPU limit and fan speeds.

Developed and tested on one laptop (AMD Ryzen 7 7840HS, NVIDIA RTX 4060 Laptop). Intel hybrid CPUs are handled in the code but not tested.

## Install

Download from the [Releases](https://github.com/Antagonist1/pcCeiling/releases) page:

- **`pcCeiling-<version>-setup.exe`**: installer, adds a Start menu entry.
- **`pcCeiling-<version>-portable.zip`**: unzip anywhere and run `pcCeiling.exe`. Settings still live in `%APPDATA%\pcCeiling`.

The executable is not code-signed, so Windows SmartScreen may warn you. Choose **More info › Run anyway**.

pcCeiling checks for a new release once a day and only tells you; it never downloads anything by itself. You can turn this off in Settings.

## Uninstall

The uninstaller runs `pcCeiling.exe --reset`, which undoes everything the program set: the CPU ceiling goes back to unlimited, the GPU clock lock is released, and the Windows startup entry and the admin task are removed. It asks whether to delete your settings and profiles (`%APPDATA%\pcCeiling`); the default is to keep them.

With the portable version run `pcCeiling.exe --reset` yourself before deleting the folder.

## How it works

The CPU ceiling is written into the active Windows power plan (processor maximum frequency and maximum processor state), so it holds even when pcCeiling is closed. The GPU side uses NVIDIA's NVML library to lock the core clock; that lock lasts until the computer restarts, and in power-target mode pcCeiling adjusts it while it runs. Nothing changes voltage and nothing overclocks.

## Build from source

You need only Windows; the build uses the C# compiler that ships with .NET Framework.

```
build.bat
```

Tests: `tests\kontrol.bat` runs the unit tests and then deliberately breaks the code to check the tests catch it. `tests\hizli.bat` also drives the real window with simulated clicks (close pcCeiling first).

## Disclaimer

pcCeiling changes your processor's and graphics card's power and frequency limits, and runs with administrator rights. It is provided "as is", without warranty of any kind. **Use it at your own risk:** the developer takes no responsibility for any damage, data loss, instability or other problem that results from using it.

## License

[MIT](LICENSE) © 2026 antagonist.g

<p align="center"><sub>created by <a href="https://github.com/Antagonist1">antagonist.g</a></sub></p>
