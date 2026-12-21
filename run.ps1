[CmdletBinding(DefaultParameterSetName = 'Fixed')]
param(
    [ValidateRange(1, 2147483647)]
    [Parameter(ParameterSetName = 'Fixed')]
    [int]$Seed = 42,
    [Parameter(ParameterSetName = 'Random', Mandatory)]
    [switch]$RandomSeed,
    [switch]$Test,
    [switch]$Check,
    [string]$ToolsDirectory
)

$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
$previous = @{}
try {
    if ($RandomSeed) { $Seed = Get-Random -Minimum 1 -Maximum 2147483647 }
    foreach ($key in @('DOTNET_ROOT','DOTNET_CLI_HOME','NUGET_PACKAGES','APPDATA','DOTNET_TieredCompilation','DOTNET_CLI_TELEMETRY_OPTOUT','PATH')) {
        $previous[$key] = [Environment]::GetEnvironmentVariable($key)
    }
    $workspaceTools = Join-Path $PSScriptRoot '.tools'
    $toolsRoot = if ($ToolsDirectory) { (Resolve-Path -LiteralPath $ToolsDirectory).Path } else { $workspaceTools }
    $sdk = Join-Path $toolsRoot 'dotnet'
    if (Test-Path -LiteralPath (Join-Path $sdk 'dotnet.exe') -PathType Leaf) {
        $env:DOTNET_ROOT = $sdk
        $env:DOTNET_CLI_HOME = $workspaceTools
        $env:NUGET_PACKAGES = Join-Path $toolsRoot 'packages'
        $env:APPDATA = $env:DOTNET_CLI_HOME
        $env:PATH = "$env:DOTNET_ROOT;$env:PATH"
    }
    elseif ($ToolsDirectory) {
        throw "The tools directory '$toolsRoot' does not contain dotnet/dotnet.exe."
    }
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $runTests = $Test -or $Check
    $project = if ($runTests) { 'tests/tests.csproj' } else { 'runner/runner.csproj' }
    dotnet build $project -c Release -m:1 --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Build failed. Check that the .NET 10 SDK is available.' }
    if ($runTests) {
        dotnet test tests/tests.csproj -c Release --no-build -m:1 --nologo
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    }

    $runner = 'runner/bin/Release/net10.0/runner.dll'
    if ($Check) {
        $env:DOTNET_TieredCompilation = '0'
        dotnet $runner bench
        if ($LASTEXITCODE -ne 0) { throw 'Campaign check failed.' }
    }
    elseif ($Test) { return }

    dotnet $runner $Seed
    if ($LASTEXITCODE -ne 0) { throw 'Campaign generation failed.' }
}
finally {
    foreach ($key in $previous.Keys) {
        [Environment]::SetEnvironmentVariable($key, $previous[$key])
    }
    Pop-Location
}
