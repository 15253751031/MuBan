# MuBan · 幕伴

[简体中文](README.md) · [Download for Windows x64](https://github.com/15253751031/MuBan/releases/download/v3.6/MuBan-3.6-win-x64.zip) · [Release notes](https://github.com/15253751031/MuBan/releases/latest) · [User guide](User-Guide.en.txt)

MuBan works alongside **MPC-BE, PotPlayer and Windows 11 Media Player**. Open a local video, hold the right arrow to speed through a scene, or jump to another episode without building a playlist. Add synchronized scrolling comments (danmaku) and click English subtitles for Chinese definitions.

![MuBan in English with video controls, danmaku settings and word lookup](preview-en.png)

## Get started

1. Extract the Windows zip and run `MuBan.exe`. Windows 11 x64 is recommended. The app requires .NET Framework 4.8. Close older versions before upgrading.
2. Choose **English** or **简体中文** at the top to switch languages. MuBan remembers your choice. On first launch, Chinese Windows installations use Simplified Chinese and other installations use English. Language changes apply to the interface. Definitions and idiom explanations are in Chinese.
3. Click **Open video**, press **Ctrl + O** in MuBan, or drop one local video onto the window. MuBan uses the connected player when possible and otherwise opens the default app for that file type. **Resume** reopens the last video. **Recent** lists up to ten.
4. To add danmaku, place `Film.danmaku.xml` next to `Film.mp4`, or drop both files onto MuBan and save the pair. It accepts Bilibili XML and ASS/SSA files containing moving or positioned comments. Use **Link video** if the player does not report a path.
5. Click an English subtitle word or drag over a phrase. Install Windows English OCR for screen lookup. Use **Alt + Q** to edit a line, look up an expression or request a contextual explanation.

## Controls

| Action | Result |
| --- | --- |
| Tap **→** | Seek forward by the MPC-BE skip interval or five seconds in other supported players. |
| Hold **→** for about 0.32 seconds | Switch to the configured speed, 2× by default. |
| Release **→** | Restore the previous speed, including custom rates such as 1.25×. |
| **Alt + E** | Toggle the episode drawer. |
| **Alt + Q** | Open lookup or refresh it with the current line. |
| **Space** in lookup | Resume playback when not editing. |
| **Esc** | Close lookup or the episode drawer. |

Keep the player in front and use the right arrow without modifiers. Choose **Hold → 2×** in MuBan to set a target speed from 1× to 4×. Danmaku is optional.

## Episodes and progress

In fullscreen, hover near the middle of the right edge for a third of a second. The drawer lists videos in the same folder in numerical order. Hover over a tile to see the filename. Alternate versions are labeled 08A, 08B and so on. A bar shows saved progress. Turn **Resume** off in the drawer to start from the beginning. Finished episodes start over automatically. Switching videos also switches comment files.

Hold speed, release, episode switching, resume and danmaku switching have been tested on MPC-BE 1.9.3. Episode switching and resume have not been verified on real PotPlayer or Windows Media Player installations. Speed control depends on the player. Use standard fullscreen for overlays.

## Privacy and cost

The unsigned portable release includes no videos, episode comments or API keys. The offline English–Chinese dictionary works without a key. **Explain** sends the selection to DeepSeek only on request. **Include line** adds the original English line. Your API account may be charged.

Settings are stored under `%LOCALAPPDATA%\MPCBE-Danmaku`. Recent paths in `recent.dat` are encrypted for the current Windows user. Manual pairings contain full paths. Keep the settings folder private. The [guide](User-Guide.en.txt) explains how to clear history, manage keys and troubleshoot OCR.

## Build and test

Install the .NET Framework 4.8 Developer Pack and Windows 10 or 11 SDK on Windows x64. The build uses the system C# compiler and Windows.winmd without NuGet. From PowerShell in the source directory run

```powershell
.\build.ps1
.\MuBan.exe
```

The SDK can produce a CS1701 warning for System.Runtime. Run offline tests in a desktop session with DirectComposition and Windows English OCR. You do not need a video library or API key.

```powershell
foreach ($name in 'PairTest','PortTest','ReleaseTest','InteractionTest','EpisodeTest','OpenVideoTest') {
    .\build.ps1 $name
    & ".\$name.exe"
    if ($LASTEXITCODE -ne 0) { throw "$name failed" }
}
```

`ReleaseTest.exe preview.png preview-en.png` renders both main panels with sample settings. The tests cover UI language and layout, file pairing, simulated player sessions, subtitle selection, episode navigation and recent files. Check fullscreen and player controls separately on the target system.

## Source and licensing

- `Settings.cs` and `UiLanguage.cs` manage the panel and language preference. `OpenVideo.cs`, `Episodes.cs` and `EpisodeDrawer.cs` manage video history and switching.
- `Playback.cs`, `PlayerPorts.cs`, `MpcClock.cs`, `MpcBridge.cs` and `ArrowHold.cs` handle player integration. `Pairing.cs`, `Comments.cs` and `DesktopLayer.cs` manage danmaku.
- `Frame.cs`, `SubtitleText.cs`, `SubtitlePick.cs`, `Quick.cs`, `StudyUI.cs`, `Lesson.cs` and `English.cs` handle subtitles and definitions. The dictionary is included. To regenerate it, save the ecdict 0.0.4 npm archive as `ecdict.tgz` and run `python make_lex.py`.

MuBan code is [MIT licensed](LICENSE). The dictionary and its upstream data retain their [third-party licenses and attribution](THIRD-PARTY-NOTICES.txt).
