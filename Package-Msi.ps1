param(
    [ValidateSet('x64')]
    [string] $Architecture = 'x64',
    [string] $Version = '1.1.0.0',
    [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_HOME = Join-Path $env:TEMP 'pktriggercord-dotnet-cli'
$projectRoot = $PSScriptRoot
$project = Join-Path $projectRoot 'PKTriggercord-WinUI.csproj'
$wixProject = Join-Path $projectRoot 'packaging\PKTriggercord-WinUI.wixproj'
$publishDir = Join-Path $projectRoot "publish\$Architecture"
$packageDir = Join-Path $projectRoot 'artifacts\installer'
$platform = "win-$Architecture"

dotnet publish $project -c $Configuration -r $platform --self-contained true -p:Platform=$Architecture -p:PublishProfile="Properties\PublishProfiles\$platform.pubxml" -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

if (-not (Test-Path (Join-Path $publishDir 'PKTriggercord-WinUI.exe'))) {
    throw "The published application executable was not found in $publishDir"
}

New-Item -ItemType Directory -Force -Path $packageDir | Out-Null
dotnet build $wixProject -c $Configuration -p:Platform=$Architecture -p:Version=$Version -p:PublishDir="$publishDir\" -p:OutputPath="$packageDir\"
if ($LASTEXITCODE -ne 0) { throw "WiX MSI build failed with exit code $LASTEXITCODE" }

Write-Host "Created Pentax K Tether MSI in $packageDir"
