<p align="center">
  <img src="docs/images/flylet-icon.png" width="128" height="128" alt="Flylet icon">
</p>

<h1 align="center">Flylet</h1>

<p align="center">Modern, Fluent-style replacements for the Windows volume, brightness, media and lock-key pop-ups.</p>

<p align="center">
  <img src="https://img.shields.io/badge/500%20installs-from%20the%20Microsoft%20Store-0078D4?style=for-the-badge&logo=microsoft&logoColor=white" alt="500 installs from the Microsoft Store">
  <img src="https://img.shields.io/badge/%E2%9D%A4%EF%B8%8F-thank%20you%20all%20for%20the%20support-E11D48?style=for-the-badge" alt="Thank you all for the support">
  <br><sub>as of December 2026</sub>
</p>

<p align="center">
  <img src="docs/images/tagline.png" width="480" alt="Your pop-ups, your way.">
</p>

https://github.com/user-attachments/assets/87ca9898-1f0d-4c38-8bba-e0cc1eed5ea8

<p align="center"><sub>Song: Disfigure - Blank [NCS Release] · Music provided by NoCopyrightSounds · <a href="https://ncs.io/blank">ncs.io/blank</a></sub></p>

![Flylet's flyouts: glass, media card styles, photo backgrounds, colors, Caps Lock and brightness](docs/images/flylet-flyouts.png)

Press a volume key and Windows shows its own small pop-up. Flylet hides that one and shows its
own instead, with media controls and a song timeline that keeps moving while the music plays.

> Flylet is a maintained continuation of
> [ModernFlyouts](https://github.com/ModernFlyouts-Community/ModernFlyouts), which was archived in
> November 2025. Its original authors and contributors built the foundation of this project, and
> their work is used here under the MIT License. Flylet is not affiliated with them.

## What's new in 0.13.2

- **Christmas look for Settings**: falling snow, lights and stockings
- **Brightness fix** for laptops where the slider was missing or only went from 0 to 10
- **Better stability**, with fixes for rare crashes

Full notes: [Flylet 0.13.2 release](https://github.com/ItsMrZxD/Flylet/releases/tag/v0.13.2). Added in 0.13: a volume mixer, a music visualizer, a pin button, a new color picker, and card border and shine switches ([0.13.0 notes](https://github.com/ItsMrZxD/Flylet/releases/tag/v0.13.0)).

## What Flylet replaces

| Pop-up | What Flylet shows |
| --- | --- |
| Volume | A volume slider, plus the media player card when something is playing |
| Media | Album art, title, artist, play/pause, previous/next and a seekable timeline |
| Brightness | A brightness slider, on devices that support it |
| Lock keys | Caps Lock, Num Lock and Scroll Lock state |
| Airplane mode | Airplane mode on/off, on PCs with wireless radios |

It runs from the system tray and can start with Windows.

## What's different from ModernFlyouts

- **Backgrounds**: your own photo or GIF behind the flyouts (or several that rotate), glass on Windows 11, and media card styles.
- **Colors**: follow your Windows accent color, or pick your own accent and background.
- **Media timeline**: upstream froze it between pauses; Flylet keeps counting.
- **Windows 11**: upstream never found the Windows 11 flyout host, so it never hid the new pop-up. Flylet does.
- **Resource use**: almost no CPU when idle, an optional "Use less memory" switch, and 32-bit PCs too.
- **Translated** into 31 languages, on .NET 10, with its own name and icon.

## Requirements

- Windows 10 version 22H2, or Windows 11, on a 64-bit (x64) or 32-bit (x86) PC
- .NET 10 is bundled with the app, so there is nothing to install separately

## Installing

Get Flylet from the
[Microsoft Store](https://apps.microsoft.com/detail/9NPSS6NW7T23). Updates arrive through the
Store automatically.

Or install it from the command line with winget:

```powershell
winget install 9NPSS6NW7T23 --source msstore
```

Store releases are signed by the Store, so the GitHub
[releases](https://github.com/ItsMrZxD/Flylet/releases) hold release notes only, with no
installer. To run it from source instead, see Building below.

## Building

You need Visual Studio 2026 with the **.NET desktop** and **C++ desktop** workloads, the
.NET 10 SDK, and Developer Mode turned on.

Build, install and launch a local test copy:

```powershell
tools\dev-install.ps1
```

It installs under a separate identity, "Flylet (Dev)", so it can be installed next to a Store copy.

Build only:

```powershell
msbuild Flylet.sln /restore /m /p:Configuration=Release /p:Platform=x64 /p:AppxBundle=Never
```

Run the tests:

```powershell
dotnet test Flylet.Core.Tests
```

`tools\make-icons.ps1` regenerates every app and package icon from code.

## How it works

Flylet watches window events on `explorer.exe` to spot the built-in flyout, hides it, and shows
its own window in its place. Media information comes from Windows' Now Playing session
(NPSM), so it works with any app that reports media to Windows.

## Performance

Measured on Flylet 0.13 (x64), as the memory number Task Manager shows:

- About 104 MB once flyouts have shown.
- About 0% CPU when idle.

0.13.2 measured the same: the Christmas look in Settings adds no memory once Settings is closed.

Photo and GIF backgrounds use more, depending on the image.

## Privacy

Flylet has no network code of its own and sends no data of its own. When you open Settings →
General, Windows' Store service checks whether a newer Flylet is available. The Store's rating
dialog, shown once, also talks to the Store. Flylet is open source, so anyone can check.

## Known limits

- Firefox sends Windows a 60x60 album image, so art looks soft for songs played there. Chrome
  sends 120x120. This is on Firefox's side.
- After seeking in Firefox, the song position stays off until the next pause.
- Releases are x86 and x64. ARM64 PCs run the x64 version under emulation; a native ARM64 build isn't released yet.

## Settings

![Flylet's settings window](docs/images/flylet-settings.png)

## Credits

Flylet is built on [ModernFlyouts](https://github.com/ModernFlyouts-Community/ModernFlyouts)
and the work of everyone who contributed to it, and on research by
[ADeltaX](https://github.com/ADeltaX/) that made the original possible.
Third-party code and its licenses are listed in [NOTICE.md](NOTICE.md).

## License

[MIT](LICENSE). The original copyright notice is kept alongside this project's.

The Flylet name and icon aren't covered by the MIT license. Please don't use them for other products or forks in a way that suggests they are the official Flylet.
