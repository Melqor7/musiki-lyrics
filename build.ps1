# Builds Musiki-Lyrics.exe with the C# compiler that ships with Windows. No SDK needed.
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$md = "$env:WINDIR\System32\WinMetadata"
$refs = @(
    "$fw\WPF\PresentationFramework.dll", "$fw\WPF\PresentationCore.dll", "$fw\WPF\WindowsBase.dll",
    "$fw\System.Xaml.dll", "$fw\System.Windows.Forms.dll", "$fw\System.Drawing.dll",
    "$fw\System.Net.Http.dll", "$fw\System.Web.Extensions.dll",
    "$fw\System.Runtime.dll", "$fw\System.Runtime.WindowsRuntime.dll",
    "$md\Windows.Foundation.winmd", "$md\Windows.Media.winmd"
) | ForEach-Object { "/r:$_" }
& "$fw\csc.exe" /nologo /codepage:65001 /utf8output /target:winexe /platform:x64 /optimize+ `
    "/out:$PSScriptRoot\Musiki-Lyrics.exe" $refs `
    "/win32icon:$PSScriptRoot\icon.ico" "/resource:$PSScriptRoot\icon.ico,icon.ico" `
    "/resource:$PSScriptRoot\Settings.xaml,Settings.xaml" `
    "$PSScriptRoot\App.cs" "$PSScriptRoot\Settings.cs" "$PSScriptRoot\Mini.cs" "$PSScriptRoot\Pick.cs" "$PSScriptRoot\Ask.cs" "$PSScriptRoot\OpenWindows.cs" "$PSScriptRoot\Clock.cs" "$PSScriptRoot\Moves.cs" "$PSScriptRoot\Flow.cs" "$PSScriptRoot\Colors.cs" "$PSScriptRoot\Effects.cs" "$PSScriptRoot\Cities.cs", "$PSScriptRoot\Heroes.cs" "$PSScriptRoot\Dice.cs" "$PSScriptRoot\Snap.cs" "$PSScriptRoot\Costume.cs" "$PSScriptRoot\Media.cs" "$PSScriptRoot\Lyrics.cs" "$PSScriptRoot\Red.cs" "$PSScriptRoot\Ear.cs" "$PSScriptRoot\Nod.cs" "$PSScriptRoot\Faces.cs" "$PSScriptRoot\Scene.cs" "$PSScriptRoot\Lang.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
Write-Output "OK: $PSScriptRoot\Musiki-Lyrics.exe"
