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
$projectPath = Join-Path $PSScriptRoot 'RuntimeChecks'
$logPath = Join-Path $outputDir 'preview-godot.log'
$consolePath = Join-Path $outputDir 'preview-console.log'
$errorPath = Join-Path $outputDir 'preview-errors.log'
$arguments = '--path "{0}" --position -10000,-10000 --resolution 960x540 --rendering-method gl_compatibility --log-file "{1}" -- --visual-preview' -f $projectPath, $logPath
$process = Start-Process -FilePath ([string]$settings.GodotExe) -ArgumentList $arguments -WindowStyle Hidden -RedirectStandardOutput $consolePath -RedirectStandardError $errorPath -PassThru
$process.WaitForExit()
Get-Content -LiteralPath $consolePath | Where-Object { $_ -match 'VISUAL_PREVIEW_SAVED|Exception|ERROR:' }
if ($process.ExitCode -ne 0) { Get-Content -LiteralPath $errorPath; exit $process.ExitCode }
if (-not (Select-String -LiteralPath $consolePath -Pattern '^VISUAL_PREVIEW_SAVED$' -Quiet)) { throw '渲染结束时未收到预览保存标记。' }
