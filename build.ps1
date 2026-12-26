# Builds Musiki-Lyrics.exe with the C# compiler that ships with Windows. No SDK needed.
# 32-bit on purpose: WPF's software renderer has faster code there (measured: about 40% less drawing time) and memory use is lower.
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319"
$md = "$env:WINDIR\System32\WinMetadata"
$src = "$PSScriptRoot\src"
$refs = @(
    "$fw\WPF\PresentationFramework.dll", "$fw\WPF\PresentationCore.dll", "$fw\WPF\WindowsBase.dll",
    "$fw\System.Xaml.dll", "$fw\System.Windows.Forms.dll", "$fw\System.Drawing.dll",
    "$fw\System.Net.Http.dll", "$fw\System.Web.Extensions.dll",
    "$fw\System.Runtime.dll", "$fw\System.Runtime.WindowsRuntime.dll",
    "$md\Windows.Foundation.winmd", "$md\Windows.Media.winmd"
) | ForEach-Object { "/r:$_" }
& "$fw\csc.exe" /nologo /codepage:65001 /utf8output /target:winexe /platform:x86 /optimize+ `
    "/out:$PSScriptRoot\Musiki-Lyrics.exe" $refs `
    "/win32icon:$src\App\icon.ico" "/resource:$src\App\icon.ico,icon.ico" `
    "/resource:$src\Settings\Settings.xaml,Settings.xaml" `
    "/recurse:$src\*.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
Write-Output "OK: $PSScriptRoot\Musiki-Lyrics.exe"
