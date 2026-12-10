[CmdletBinding()]
param([string]$ReleaseName = (Get-Date -Format 'yyyyMMdd-HHmmss'))
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($ReleaseName -notmatch '^[a-zA-Z0-9][a-zA-Z0-9._-]{0,79}$') { throw 'ReleaseName must be a simple folder name.' }
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$release = Join-Path $repo "artifacts\releases\$ReleaseName"
if (Test-Path -LiteralPath $release) { throw 'Release directory already exists; choose a new name.' }
New-Item -ItemType Directory -Path $release | Out-Null
Push-Location $repo
try {
    & dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'Local EF tool restore failed.' }
    & dotnet restore ApprovalFlow.sln --locked-mode -m:1
    if ($LASTEXITCODE -ne 0) { throw 'Locked dependency restore or security audit failed.' }
    $audit = & dotnet list ApprovalFlow.sln package --vulnerable --include-transitive --format json --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'NuGet audit failed.' }
    $audit | Set-Content -LiteralPath (Join-Path $release 'nuget-audit.json') -Encoding UTF8
    if (($audit -join "`n") -match '"advisoryurl"\s*:') { throw 'NuGet audit reports vulnerable dependencies.' }
    Push-Location 'src/ApprovalFlow.Web/ClientApp'
    try {
        $npmAudit = & npm audit --package-lock-only --json
        if ($LASTEXITCODE -ne 0) { throw 'npm audit failed or reports vulnerable dependencies.' }
        $npmAudit | Set-Content -LiteralPath (Join-Path $release 'npm-audit.json') -Encoding UTF8
    } finally { Pop-Location }
    & dotnet publish src/ApprovalFlow.Web -c Release --no-restore --self-contained false -p:UseAppHost=false -m:1 -o (Join-Path $release 'app')
    if ($LASTEXITCODE -ne 0) { throw 'Release publish failed.' }
    & dotnet ef migrations script --context ApprovalFlowDbContext --idempotent --no-transactions --no-build --configuration Release --project src/ApprovalFlow.Infrastructure --startup-project src/ApprovalFlow.Web --output (Join-Path $release 'migrations.sql')
    if ($LASTEXITCODE -ne 0) { throw 'Migration SQL generation failed.' }
    # Filtered indexes require these settings even when sqlcmd starts with different defaults.
    $sqlPath = Join-Path $release 'migrations.sql'
    $sqlBody = [IO.File]::ReadAllText($sqlPath)
    $sqlHeader = @'
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
BEGIN TRANSACTION;
GO
'@
    # EF's no-transactions option emits batch boundaries between operations, allowing new
    # columns to compile before backfill SQL. Keep atomic execution with one outer transaction.
    [IO.File]::WriteAllText($sqlPath, $sqlHeader + [Environment]::NewLine + $sqlBody + [Environment]::NewLine + "COMMIT;`nGO`n", [Text.UTF8Encoding]::new($false))
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'appsettings.Production.example.json') -Destination $release
    Copy-Item -LiteralPath (Join-Path $repo 'docs/production-deployment.md') -Destination $release
    $manifest = @(Get-ChildItem -LiteralPath $release -Recurse -File | ForEach-Object {
        [pscustomobject]@{ Path = $_.FullName.Substring($release.Length + 1); Bytes = $_.Length; SHA256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
    })
    [pscustomobject]@{ CreatedAtUtc = [DateTime]::UtcNow.ToString('O'); Framework = 'net10.0'; Hosting = 'Windows IIS, framework-dependent'; MinimumHostingBundle = '10.0.13'; Files = $manifest } |
        ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $release 'release-manifest.json') -Encoding UTF8
    Write-Output "Release staged at $release"
} finally { Pop-Location }
