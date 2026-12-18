[CmdletBinding()]
param(
    [ValidateSet('headless', 'desktop', 'ui')][string]$Mode = 'headless',
    [string]$DataRoot,
    [string]$AppPath,
    [switch]$NoBuild
)

# Launches SceneQuill as a stdio MCP server. stdout carries the protocol, so everything else goes to stderr.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
function Write-Log([string]$Message) { [Console]::Error.WriteLine($Message) }

$arguments = @(if ($Mode -eq 'headless') { '--mcp' } elseif ($Mode -eq 'desktop') { '--mcp-desktop' })
if ($DataRoot) { $arguments += @('--data-root', [IO.Path]::GetFullPath($DataRoot)) }

if ($AppPath -and $Mode -ne 'ui') {
    $executable = (Resolve-Path -LiteralPath $AppPath).Path
}
else {
    $dotnetName = if ($IsLinux -or $IsMacOS) { 'dotnet' } else { 'dotnet.exe' }
    $dotnet = Join-Path $root ".tools\dotnet\$dotnetName"
    if (-not (Test-Path $dotnet)) { throw 'Run .\scripts\Setup.ps1 first to install the pinned local SDK.' }
    if ($AppPath) { $env:AUDIOTRANSCRIBER_APP = (Resolve-Path -LiteralPath $AppPath).Path }
    $env:DOTNET_ROOT = Split-Path $dotnet -Parent
    $env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
    $env:DOTNET_MULTILEVEL_LOOKUP = '0'
    $env:DOTNET_CLI_HOME = Join-Path $root '.tools\cli-home'
    if ([string]::IsNullOrWhiteSpace($env:NUGET_PACKAGES)) {
        $env:NUGET_PACKAGES = Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget\packages'
    }
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_NOLOGO = '1'
    $project = if ($Mode -ne 'ui') { Join-Path $root 'src\SceneQuill.App\SceneQuill.App.csproj' } else { Join-Path $root 'tools\SceneQuill.UiMcp\SceneQuill.UiMcp.csproj' }
    $appProject = Join-Path $root 'src\SceneQuill.App\SceneQuill.App.csproj'
    $assembly = if ($Mode -ne 'ui') { Join-Path $root 'src\SceneQuill.App\bin\Release\net10.0\SceneQuill.App.dll' } else { Join-Path $root 'tools\SceneQuill.UiMcp\bin\Release\net10.0-windows\SceneQuill.UiMcp.dll' }
    if (-not $NoBuild -or -not (Test-Path $assembly)) {
        if ($Mode -eq 'ui' -and -not $AppPath) {
            & $dotnet build $appProject --configuration Release --nologo -p:RestoreLockedMode=true 2>&1 | ForEach-Object { Write-Log "$_" }
            if ($LASTEXITCODE -ne 0) { throw 'Desktop app build failed; see stderr.' }
            $env:AUDIOTRANSCRIBER_APP = Join-Path $root 'src\SceneQuill.App\bin\Release\net10.0\SceneQuill.App.dll'
        }
        & $dotnet build $project --configuration Release --nologo -p:RestoreLockedMode=true 2>&1 | ForEach-Object { Write-Log "$_" }
        if ($LASTEXITCODE -ne 0) { throw 'MCP build failed; see stderr.' }
    }
    $executable = $dotnet
    $arguments = @($assembly) + $arguments
}

# Start-Process without redirection hands this process's stdin/stdout pipes straight to the server.
$quoted = $arguments | ForEach-Object { if ($_ -match '[\s"]') { '"' + ($_ -replace '"', '\"') + '"' } else { $_ } }
$process = Start-Process -FilePath $executable -ArgumentList $quoted -NoNewWindow -Wait -PassThru
exit $process.ExitCode
