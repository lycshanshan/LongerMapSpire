$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
[xml]$properties = Get-Content -LiteralPath (Join-Path $projectRoot 'local.props') -Raw
$settings = $properties.Project.PropertyGroup
$outputDir = Join-Path $PSScriptRoot 'output'
New-Item -ItemType Directory -Path $outputDir -Force | Out-Null

& dotnet build (Join-Path $PSScriptRoot 'RuntimeChecks\RuntimeChecks.csproj') -c Debug --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$env:DOTNET_ROOT = [string]$settings.CheckRuntimeDir
$env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
$env:DOTNET_ROLL_FORWARD = 'Major'
$consoleLog = Join-Path $outputDir 'console.log'
& ([string]$settings.GodotExe) --headless --path (Join-Path $PSScriptRoot 'RuntimeChecks') --log-file (Join-Path $outputDir 'godot.log') *> $consoleLog
$runtimeExit = $LASTEXITCODE
$lines = Get-Content -LiteralPath $consoleLog
$lines | Where-Object { $_ -match 'RitsuLib\.Loader\] Host=|map_and_combat\] Patch application complete|初始化完成|检查完成|CHECKS_PASSED|检查失败|Exception|ERROR:' }
if ($runtimeExit -eq 0 -and 'CHECKS_PASSED' -notin $lines) { throw '运行结束时未收到检查完成标记。' }
exit $runtimeExit
