# Запускает UI-проверки на демонстрационных настройках, без регистрации задач и отправки в S3.
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$src = Join-Path $repo 'src'
$dist = Join-Path $repo 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$refs = @('/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Security.dll', '/r:System.Web.Extensions.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll')
$files = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' | ForEach-Object FullName)
& $compiler /nologo /target:exe /main:Preview033 /codepage:65001 "/out:$dist\UiSmoke.exe" @refs @files "$PSScriptRoot\UiSmoke.cs"
if ($LASTEXITCODE -ne 0) { throw 'Ошибка сборки проверки интерфейса' }
& "$dist\UiSmoke.exe" $dist
if ($LASTEXITCODE -ne 0) { throw 'Проверка интерфейса не пройдена' }
