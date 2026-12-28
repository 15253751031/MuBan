# 幕伴 MuBan

面向 Windows x64 的本地视频弹幕与英语取词助手。支持 MPC-BE、PotPlayer 和 Windows 11 媒体播放器。运行步骤、兼容性及本地数据说明见 [使用说明](使用说明.txt)。

## 快速上手

1. 在 [Releases](https://github.com/15253751031/MuBan/releases/latest) 页面下载 `MuBan-3.3-win-x64.zip`，解压后运行 `MuBan.exe`。无需安装，推荐 Windows 11 x64 和 .NET Framework 4.8。
2. 将本地视频与 XML、ASS 或 SSA 弹幕拖入主界面保存配对，也可以直接使用同名弹幕。播放器进入前台后自动同步。
3. 点击英文字幕查词，拖选短语，或按 **Alt + Q** 查看完整台词。点词需要 Windows 英语 OCR，离线查词无需密钥。

程序不含影片、剧集弹幕或 API 密钥。可选的 DeepSeek 语境解释会在主动请求时发送所选文字及勾选的原句，可能产生费用。请勿在反馈中附上密钥或个人配置。发行程序未进行代码签名。

![主面板静态预览](preview.png)

## 开发环境

在 Windows x64 安装 .NET Framework 4.8 Developer Pack 和 Windows 10/11 SDK。构建脚本使用系统自带的 64 位 .NET Framework C# 编译器和 SDK 中的 Windows.winmd，无需 NuGet。使用 PowerShell 在解压后的目录运行以下命令。

```powershell
.\build.ps1
.\MuBan.exe
```

Windows SDK 与 .NET Framework 的 System.Runtime 引用版本不同可能产生 CS1701 警告。请用目标系统复测播放器适配、全屏和 OCR。

## 离线测试

在有桌面会话、可用 DirectComposition 的 Windows 计算机上运行以下命令。无须提供影片或 API 密钥。

```powershell
foreach ($name in 'PairTest','PortTest','ReleaseTest') {
    .\build.ps1 $name
    & ".\$name.exe"
    if ($LASTEXITCODE -ne 0) { throw "$name failed" }
}
```

- PairTest 验证弹幕配对、路径隔离、丢失回退和恢复。
- PortTest 验证模拟播放器选择、进度和文件匹配。
- ReleaseTest 验证嵌入资源、离线查词、XML 过滤、弹幕合成与界面边界。传入 PNG 路径可输出静态预览。

## 代码与数据

- Settings.cs 与 Pairing.cs 管理主面板和配对。Comments.cs 与 DesktopLayer.cs 负责解析和绘制。
- Playback.cs、PlayerPorts.cs、MpcClock.cs 与 ArrowHold.cs 负责播放器连接和临时倍速。
- Frame.cs、SubtitleText.cs、SubtitlePick.cs、Quick.cs、StudyUI.cs、Lesson.cs 与 English.cs 负责字幕识别、选词和释义。
- 默认使用通用字幕区域。如需沿用早期 1 至 9 季的专用字幕位置，可选设置环境变量 MPC_DANMAKU_LAYOUT_ROOT 指向该系列文件夹，需要带 S01E01 等编号的文件名和 FFmpeg。它不提供弹幕。
- 已含离线词典 lex.bin 和图标 MuBan.ico。需要重新生成词典时，将 ecdict 0.0.4 的 npm 包保存为 ecdict.tgz 后，在此目录运行 python make_lex.py。构建程序本身无需 Python。

## 许可

幕伴的代码使用 [MIT 许可](LICENSE)。随附的离线英汉词典及其上游数据保留各自的 [第三方许可与署名](THIRD-PARTY-NOTICES.txt)。
