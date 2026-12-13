# Nabız

[Türkçe](README.md)

A small system monitor for Windows 10. It shows CPU, GPU, RAM, disk and network usage on top of all other windows. *Nabız* is Turkish for "pulse".

I made it for my own use and am sharing it in case it is useful to someone else.

![Vertical panel in three themes and display styles](docs/en/panel.png)

![Horizontal strip layout](docs/en/strip.png)

## What it does

- Shows live CPU, GPU, RAM, disk read/write and network download/upload values.
- With more than one graphics card, shows each one separately, numbered as in Task Manager.
- Lets you pick a display style per value: row, gauge, ring, vertical/horizontal bar, LED, large number, area graph, heat box, core bars.
- Works as a vertical panel or a horizontal strip, with six themes, custom colors, font size and transparency settings.
- Can be locked so that clicks pass through to the window below.
- Interface in Turkish and English.

![Settings window](docs/en/settings.png)

## Usage

Download one of these from [Releases](https://github.com/cavdar1016/nabiz/releases). Neither needs administrator rights:

- **`NabizSetup.exe` (installer):** adds Nabız to the Start menu, with an optional desktop shortcut and start with Windows. To update, install the new version over the old one; your settings are kept. Uninstall from Settings → Apps.
- **`Nabiz_portable.exe` (portable):** a single file, nothing to install.

The files are not signed, so Windows SmartScreen may show a warning the first time. You can also build it from source.

- **Move:** drag with the left mouse button.
- **Settings:** double-click the monitor, or use the right-click menu or the tray icon.
- **While locked:** open settings from the tray icon or by running Nabız again.

Settings are stored in `settings.json` next to the exe (`%LOCALAPPDATA%\Programs\Nabiz` when installed). To move the portable version to another PC, copy both files, then tick "Start with Windows" again. If the folder is not writable, settings go to `%APPDATA%\Nabiz`.

## Requirements

Windows 10 1607 or later. GPU values need 1709+ and an up-to-date graphics driver; otherwise "N/A" is shown.

So far it has only been tested on one PC (Windows 10 22H2, Intel + NVIDIA). If something does not work on yours, feel free to open an issue.

## What the values mean

- **CPU:** the same counter as Task Manager (% Processor Utility).
- **GPU:** load of the card's busiest engine.
- **Network:** total of the physical adapters. VPN and virtual adapters are skipped to avoid counting traffic twice. Speed is shown in Mbps; you can switch to MB/s in settings.
- **Disk and network drawings:** speed has no natural maximum, so they scale to the highest of the last 120 samples. You can set a fixed maximum in settings.
- Drawings do not move for changes of up to 2%; the text always shows the exact value.

## Building

The .NET SDK is only needed for building:

```powershell
dotnet build src\Nabiz.csproj -c Release
```

`build.ps1` does the same with a portable SDK in `%USERPROFILE%\dotnet-sdk`; use `-Sdk <folder>` for another location. With [Inno Setup 6](https://jrsoftware.org/isinfo.php) installed it also creates `NabizSetup.exe`. Code comments are in Turkish.

To add a language, copy and translate `src\Texts.En.cs`, then add the class to the `All` list in `src\Texts.cs`.

## License

[MIT](LICENSE). Written together with [Claude Code](https://claude.com/claude-code).
