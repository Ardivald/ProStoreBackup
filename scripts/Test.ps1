param([Parameter(Mandatory=$true)][string]$SqlitePath)
$ErrorActionPreference = 'Stop'
# Тестовые базы создаются в собственной временной папке; реальные базы не читаются.
$repo = Split-Path -Parent $PSScriptRoot
$src = Join-Path $repo 'src'
$dist = Join-Path $repo 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$sqlite = (Resolve-Path -LiteralPath $SqlitePath).Path
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$refs = @('/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Security.dll', '/r:System.Web.Extensions.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll')
$files = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' | ForEach-Object FullName)
& $compiler /nologo /target:exe /platform:anycpu /optimize+ /codepage:65001 "/out:$dist\SelfTest.exe" @refs @files
if ($LASTEXITCODE -ne 0) { throw 'Ошибка сборки тестов' }
$testFolder = Join-Path $dist ('test-' + [Guid]::NewGuid().ToString('N'))
& "$dist\SelfTest.exe" --selftest $sqlite $testFolder
if ($LASTEXITCODE -ne 0) { if (Test-Path -LiteralPath "$testFolder\FAIL.txt") { Get-Content -LiteralPath "$testFolder\FAIL.txt" }; throw 'Тест не пройден' }
Get-Content -LiteralPath "$testFolder\PASS.txt"
