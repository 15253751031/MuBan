# 幕伴 MuBan

[English README](README.en.md) · [English user guide](User-Guide.en.txt) · [Download for Windows x64](https://github.com/15253751031/MuBan/releases/download/v3.6/MuBan-3.6-win-x64.zip)

MuBan is a Windows companion for MPC-BE, PotPlayer and Windows 11 Media Player. Open recent videos, switch episodes, hold **→** to speed up playback, add synchronized scrolling comments (danmaku) and click English subtitles for Chinese definitions. Select **English** at the top to switch the interface.

用 MPC-BE、PotPlayer 或 Windows 11 媒体播放器看本地视频时，可以用幕伴 **长按快进、快速选集、同步弹幕、点击英文字幕查词**。

[下载 Windows x64 免安装版](https://github.com/15253751031/MuBan/releases/download/v3.6/MuBan-3.6-win-x64.zip) · [版本说明](https://github.com/15253751031/MuBan/releases/latest) · [使用说明](使用说明.txt)

## 快速上手

1. 在 [Releases](https://github.com/15253751031/MuBan/releases/latest) 页面下载 `MuBan-3.6-win-x64.zip`，解压后运行 `MuBan.exe`。无需安装，推荐 Windows 11 x64 和 .NET Framework 4.8。
2. 在幕伴点击「打开视频」、按 **Ctrl + O**，或拖入一个本地视频。播放中长按 **→** 试试临时加速，松开后恢复原速。无需加载弹幕。
3. 将本地视频与 XML、ASS 或 SSA 弹幕拖入主界面保存配对，也可以直接使用同名弹幕。切换到其他窗口时，未被遮挡的视频区域仍可显示弹幕。
4. 点击英文字幕查词，拖选短语，或按 **Alt + Q** 查看完整台词。点词需要 Windows 英语 OCR，离线查词无需密钥。

**切换语言**　点击顶部的 **English** 或 **简体中文** 即时切换，选择会保存在本机。正在取词时请先关闭取词窗。首次启动时，中文系统默认简体中文，其他系统默认英文。英汉词典和俚语讲解保留中文释义。

**打开与继续观看**　已连接时优先沿用当前播放器，否则使用 Windows 为该格式设置的默认播放器。「继续观看」会打开上次的视频，「最近」列出最近 10 个视频。下次打开文件时会定位到上次可用的目录并预选仍在的文件。

程序不含影片、剧集弹幕或 API 密钥。可选的 DeepSeek 语境解释会在主动请求时发送所选文字及勾选的原句，可能产生费用。请勿在反馈中附上密钥或个人配置。发行程序未进行代码签名。

![主面板静态预览](preview.png)

[查看英文界面预览](preview-en.png)

## 快进与快捷键

让播放器窗口保持在前台，单独按右方向键，不要同时按住 Ctrl、Alt 或 Shift。

| 操作 | 效果 |
| --- | --- |
| 短按 **→** | 向前跳一小段。MPC-BE 使用播放器的跳转设置，其他支持的播放器快进 5 秒。 |
| 长按 **→** 约 0.32 秒 | 临时切换到设置的播放速度，默认 **2×**。 |
| 松开 **→** | 恢复按键前的速度。例如原来是 1.25×，松开就回到 1.25×。 |
| **Alt + E** | 打开或收起选集面板。 |
| **Alt + Q** | 打开取词窗口，再按一次刷新当前台词。 |
| **Esc** | 关闭选集面板或取词窗口。 |

要调整倍速，点击幕伴主窗口「弹幕来源」下的 **长按快进 2×**，在 **1.00× 到 4.00×** 之间选择并保存。按钮显示当前设定值。这里设置的是目标速度，例如选择 2× 后，即使原来用 1.25× 播放，按住时也会切到 2×。

## 快速选集与续播

点击幕伴顶部的「选集」，或在全屏时将鼠标停在屏幕右侧边缘中段约三分之一秒。幕伴会自动列出当前文件夹中的视频，按数字排序，高亮当前集。同集不同版本会标成 08A、08B，鼠标移上去可看文件名。

点选另一集后，幕伴会重新匹配弹幕。默认从上次进度继续，已看完的集数从头播放。想从头重看时，可先关闭面板中的「自动续播」。如果播放器没有提供路径，先在主窗口点「关联本地视频」。

<img src="episodes.png" width="340" alt="选集面板示例，当前集高亮，横线表示观看进度">

**兼容性**　已在 MPC-BE 1.9.3 上实测长按加速、松开恢复、切集、续播和弹幕切换。PotPlayer 与 Windows 媒体播放器的切集和续播尚未实机验证，倍速功能取决于播放器能否提供相应控制接口。

**本地数据**　幕伴将观看进度保存在 `%LOCALAPPDATA%\MPCBE-Danmaku\progress.json`，用文件路径摘要区分视频。退出幕伴后可删除该文件清空进度。语言偏好保存在同目录的 language.txt。最近文件路径由当前 Windows 用户账户加密保存在 recent.dat，清空最近列表会保留进度和配对。手动配对记录包含本机文件路径，请勿上传个人设置目录。

## 开发环境

在 Windows x64 安装 .NET Framework 4.8 Developer Pack 和 Windows 10/11 SDK。构建脚本使用系统自带的 64 位 .NET Framework C# 编译器和 SDK 中的 Windows.winmd，无需 NuGet。使用 PowerShell 在解压后的目录运行以下命令。

```powershell
.\build.ps1
.\MuBan.exe
```

Windows SDK 与 .NET Framework 的 System.Runtime 引用版本不同可能产生 CS1701 警告。请用目标系统复测播放器适配、全屏和 OCR。

## 离线测试

在有桌面会话、可用 DirectComposition 的 Windows 计算机上运行以下命令。InteractionTest 需要 Windows 英语 OCR。无须提供影片或 API 密钥。

```powershell
foreach ($name in 'PairTest','PortTest','ReleaseTest','InteractionTest','EpisodeTest','OpenVideoTest') {
    .\build.ps1 $name
    & ".\$name.exe"
    if ($LASTEXITCODE -ne 0) { throw "$name failed" }
}
```

- PairTest 验证弹幕配对、路径隔离、丢失回退和恢复。
- PortTest 验证模拟播放器选择、进度和文件匹配。
- ReleaseTest 验证嵌入资源、离线查词、XML 过滤、弹幕合成与界面边界。运行 ReleaseTest.exe preview.png preview-en.png 可输出中英文预览并检查语言切换。
- InteractionTest 验证字幕首尾词命中和反向拖选。
- EpisodeTest 验证自然排序、同集多版本、续播、翻页和面板操作。
- OpenVideoTest 验证最近文件记录与打开视频功能。

## 代码与数据

- Settings.cs、UiLanguage.cs 与 Pairing.cs 管理主面板、界面语言和配对。Comments.cs 与 DesktopLayer.cs 负责解析和绘制。
- Playback.cs、PlayerPorts.cs、MpcClock.cs、MpcBridge.cs 与 ArrowHold.cs 负责播放器连接和临时倍速。
- OpenVideo.cs、Episodes.cs 和 EpisodeDrawer.cs 负责选集、进度保存及切换播放器中的视频。
- Frame.cs、SubtitleText.cs、SubtitlePick.cs、Quick.cs、StudyUI.cs、Lesson.cs 与 English.cs 负责字幕识别、选词和释义。
- 默认使用通用字幕区域。如需沿用早期 1 至 9 季的专用字幕位置，可选设置环境变量 MPC_DANMAKU_LAYOUT_ROOT 指向该系列文件夹，需要带 S01E01 等编号的文件名和 FFmpeg。它不提供弹幕。
- 已含离线词典 lex.bin 和图标 MuBan.ico。需要重新生成词典时，将 ecdict 0.0.4 的 npm 包保存为 ecdict.tgz 后，在此目录运行 python make_lex.py。构建程序本身无需 Python。

## 许可

幕伴的代码使用 [MIT 许可](LICENSE)。随附的离线英汉词典及其上游数据保留各自的 [第三方许可与署名](THIRD-PARTY-NOTICES.txt)。
