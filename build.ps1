$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'ThumbKey.exe'
if (Get-Process ThumbKey -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) {
    throw 'Exit ThumbKey before rebuilding.'
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$icon = "/win32icon:$(Join-Path $PSScriptRoot 'ThumbKey.ico')"
$meta = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
if(!$meta){throw 'Windows 10 or 11 SDK metadata required.'}
& $compiler /r:System.Runtime.WindowsRuntime.dll /r:System.Runtime.InteropServices.WindowsRuntime.dll /r:System.Runtime.dll "/r:$meta" /nologo /target:winexe /platform:x64 /optimize+ /warnaserror+ /langversion:5 "/out:$exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll $icon $sources
if ($LASTEXITCODE -ne 0) { throw 'ThumbKey build failed.' }
