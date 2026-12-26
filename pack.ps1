# Builds the program and packs what is needed to run it into dist\Musiki-Lyrics-<version>.zip.
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot\build.ps1"
$version = (Get-Item "$PSScriptRoot\Musiki-Lyrics.exe").VersionInfo.FileVersion -replace '(\.0)+$', '.0'
$dist = "$PSScriptRoot\dist"
New-Item -ItemType Directory -Force $dist | Out-Null
$zip = "$dist\Musiki-Lyrics-$version.zip"
$files = 'Musiki-Lyrics.exe', 'fonts', 'README.md', 'THIRD-PARTY.md', 'LICENSE' | ForEach-Object { "$PSScriptRoot\$_" } | Where-Object { Test-Path $_ }
Compress-Archive -Path $files -DestinationPath $zip -Force
Write-Output "OK: $zip"