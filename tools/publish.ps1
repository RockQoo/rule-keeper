# Publishes the rule-keeper command to dist/rule-keeper (framework-dependent, .NET 10).
# Usage: powershell -File tools/publish.ps1 [-Output <folder>]
param(
    [string]$Output = (Join-Path $PSScriptRoot '..\dist\rule-keeper')
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$project = Join-Path $root 'src\RuleKeeper.Cli\RuleKeeper.Cli.csproj'

dotnet build (Join-Path $root 'src\RuleKeeper.CSharp.Analyzers\RuleKeeper.CSharp.Analyzers.csproj') -c Release --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

dotnet publish $project -c Release -o $Output --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

foreach ($required in @('analyzers\RuleKeeper.CSharp.Analyzers.dll', 'rules\csharp.globalconfig', 'rules\cpp.clang-tidy', 'rules\cpp.json', 'build\RuleKeeper.CSharp.targets')) {
    if (-not (Test-Path (Join-Path $Output $required))) {
        Write-Error "missing in publish output: $required"
        exit 2
    }
}

Write-Host "published: $Output"
