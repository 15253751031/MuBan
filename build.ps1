param([ValidateSet('','PairTest','PortTest','ReleaseTest','InteractionTest','EpisodeTest','OpenVideoTest')][string]$test='')
Set-Location -LiteralPath $PSScriptRoot
$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$pf=${env:ProgramFiles(x86)}
$meta=Get-ChildItem "$pf\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object -Property FullName -Descending | Select-Object -First 1
$ref="$pf\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\Facades"
if(!$meta -or !(Test-Path "$ref\System.Runtime.dll")){throw 'Install Windows 10/11 SDK and .NET Framework 4.8 Developer Pack.'}
$references=@(('/r:'+$meta.FullName),"/r:$ref\System.Runtime.dll","/r:$ref\System.Runtime.InteropServices.WindowsRuntime.dll",'/r:System.Runtime.WindowsRuntime.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Security.dll','/r:System.Net.Http.dll','/r:System.Web.Extensions.dll','/r:System.Management.dll')
$files=@('UiLanguage.cs','Frame.cs','SubtitleText.cs')
$files+='PlayerPorts.cs'
$files+=@('DesktopLayer.cs','MpcClock.cs','MpcBridge.cs','Episodes.cs','OpenVideo.cs','EpisodeDrawer.cs','Comments.cs','Pairing.cs','Playback.cs','ArrowHold.cs','Settings.cs','English.cs','Lesson.cs','StudyUI.cs','SubtitlePick.cs','Quick.cs','/resource:lex.bin,lex','/resource:THIRD-PARTY-NOTICES.txt,license')
if($test){$files+=@($test+'.cs');$mode=@('/target:exe','/win32icon:MuBan.ico',"/main:$test","/out:$test.exe")}
else{$mode=@('/target:winexe','/win32icon:MuBan.ico','/out:MuBan.exe')}
& $compiler /nologo /platform:x64 /codepage:65001 /optimize+ @references @mode @files
if($LASTEXITCODE -ne 0){throw 'Build failed'}
