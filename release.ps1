param([string]$InnoCompiler, [switch]$UseExistingBuild)
$ErrorActionPreference = 'Stop'
if (!$UseExistingBuild) { & (Join-Path $PSScriptRoot 'build.ps1') }
$exe = Join-Path $PSScriptRoot 'ThumbKey.exe'
$version = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
if (!$InnoCompiler) {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($command) { $InnoCompiler = $command.Source }
    else {
        $registered = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1','HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1' -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty InstallLocation
        foreach ($folder in "$registered", "${env:ProgramFiles(x86)}\Inno Setup 6", "$env:ProgramFiles\Inno Setup 6", "$env:LOCALAPPDATA\Programs\Inno Setup 6") {
            if (!$folder) { continue }
            $candidate = Join-Path $folder 'ISCC.exe'
            if (Test-Path -LiteralPath $candidate) { $InnoCompiler = $candidate; break }
        }
    }
}
if (!$InnoCompiler) { throw 'Install Inno Setup 6 or pass -InnoCompiler with the path to ISCC.exe.' }
& $InnoCompiler /Qp (Join-Path $PSScriptRoot 'installer\ThumbKey.iss')
if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }
$zip = Join-Path $dist "ThumbKey-$version-portable.zip"
Compress-Archive -Force -DestinationPath $zip -LiteralPath $exe, (Join-Path $PSScriptRoot 'README.md'), (Join-Path $PSScriptRoot 'LICENSE')
$setup = Join-Path $dist "ThumbKey-Setup-$version.exe"
$lines = foreach ($file in $setup, $zip) {
    '{0}  {1}' -f (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToLowerInvariant(), (Split-Path $file -Leaf)
}
[System.IO.File]::WriteAllText((Join-Path $dist 'SHA256SUMS.txt'), ($lines -join "`n") + "`n")
Get-Item -LiteralPath $setup, $zip | Select-Object Name, Length
