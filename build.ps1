# DiskGuardian 빌드. Windows 내장 csc.exe 를 쓰므로 SDK 가 필요 없다.
#   DiskGuardian.exe     일반 Windows 용
#   DiskGuardian-PE.exe  Windows PE 용 (.NET 구성 요소가 들어 있는 PE 필요)
param([string]$OutDir = (Join-Path $PSScriptRoot 'dist'))

$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'src\DiskGuardian'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = Get-ChildItem $src -Filter *.cs | ForEach-Object { $_.FullName }
New-Item -ItemType Directory -Force $OutDir | Out-Null

foreach ($t in @(@{ Name = 'DiskGuardian.exe'; Args = @() }, @{ Name = 'DiskGuardian-PE.exe'; Args = @('-define:PE') })) {
    $out = Join-Path $OutDir $t.Name
    & $csc -nologo -warnaserror+ -target:winexe -platform:anycpu -optimize+ -codepage:65001 "-win32manifest:$src\app.manifest" "-out:$out" `
        -r:System.Management.dll -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Core.dll $t.Args $sources
    if ($LASTEXITCODE -ne 0) { throw "csc 빌드 실패: $($t.Name)" }
    Get-Item $out | Select-Object Name, Length
}
