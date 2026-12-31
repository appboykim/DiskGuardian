# 자동 시험. 실제 디스크에는 쓰지 않는다 (속도 시험만 임시 폴더에 256MB 파일을 썼다 지운다).
#   tests\run.ps1           전부
#   tests\run.ps1 logic     가짜 디스크로 하는 소거, 판정, 보고서 시험
#   tests\run.ps1 system    이 PC 의 디스크를 읽기만 하는 시험
#   tests\run.ps1 bench     속도 측정 시험
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$out = Join-Path $root 'obj\tests'
New-Item -ItemType Directory -Force $out | Out-Null
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = Get-ChildItem (Join-Path $root 'src\DiskGuardian') -Filter *.cs | ForEach-Object { $_.FullName }
$exe = Join-Path $out ('Tests-' + $(if ($args.Count) { $args[0] } else { 'all' }) + '.exe')
& $csc -nologo -codepage:65001 -main:DiskGuardian.Tests "-out:$exe" `
    -r:System.Management.dll -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Core.dll $sources (Join-Path $PSScriptRoot 'Tests.cs')
if ($LASTEXITCODE -ne 0) { throw 'csc failed' }
& $exe @args
exit $LASTEXITCODE
