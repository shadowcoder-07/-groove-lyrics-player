# Groove Desktop

A lightweight Windows music companion with a translucent, click-through lyrics overlay and a compact playback controller.

![Groove compact overlay preview](docs/images/overlay.png)

## Features

- Small, non-activating controls with a draggable seek bar.
- Click-through lyrics that follow Windows media-session timing.
- Expand to an artwork-colored record player or full-screen lyrics view.
- The expanded player collapses when you switch to another app.
- Low-power mode disables record animation by default.
- Optional synced lyric lookup through LRCLIB, or local LRC files.
- Export a static image for Windows lock-screen personalization.

![Expanded player design preview](docs/images/player.png)

## Getting started

Groove targets Windows 10/11 with .NET Framework 4.x. Windows 10/11 systems with .NET Framework 4.8 are recommended.

1. Build the app using the instructions below.
2. Run `dist/Groove.exe` and play a song in Spotify.
3. Accept the optional LRCLIB lookup prompt to display synced lyrics.
4. Drag the dotted grip to reposition the overlay. Use the expand button for the full player.

Click or drag the seek bar to move within a song. After selecting it, use Left/Right for five-second adjustments or Home/End for the track boundaries.

To show Groove automatically when Spotify starts, enable **Start with Windows** from Groove's tray menu once. Groove stays in the tray when Spotify is closed and shows the compact player when Spotify starts. Keep the application in the same location while this option is enabled.

## Build from source

From Windows PowerShell, run

```powershell
.\scripts\build.ps1
.\scripts\test.ps1
```

The build uses the C# compiler included with .NET Framework and writes `dist/Groove.exe`. The test script checks timed-lyric parsing. Add `-IncludeUi` to also run the local seek mapping test, which creates a Windows Forms instance.

## Playback and privacy

Groove reads Windows media sessions. Spotify must expose a session and support seeking for the corresponding controls to work. If Windows denies access, Groove can try the Spotify window title, which may lack timing, artwork, and reliable playback status. Check **Options → Playback status** for details.

Online lyrics are opt-in. When enabled, the song title and artist are sent to LRCLIB. Retrieved lyrics are cached locally for offline playback. New lyric lookups require an internet connection. Its lyrics may differ from Spotify's and may be unavailable for some songs. Groove does not collect Spotify passwords or API keys.

The Windows sign-in screen is managed by Windows. Groove's full-screen view runs on the unlocked desktop, and its lock-screen export is a static image.

## Project layout

| Path | Purpose |
| --- | --- |
| `src/` | Windows Forms UI, media monitor, overlay and rendering |
| `assets/` | Original sample artwork |
| `scripts/` | Build and test scripts |
| `tests/` | Lyric parsing and seek mapping checks |
| `docs/images/` | Design previews rendered with sample content |

## License and attribution

The project source and original sample artwork are distributed under the [MIT License](LICENSE). See [NOTICE.md](NOTICE.md) for third-party names and content. Spotify, Windows, and LRCLIB are independent of this project.
