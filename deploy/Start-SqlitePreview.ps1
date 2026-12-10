[CmdletBinding()]
param([int]$Port = 5100, [switch]$NoBrowser)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($Port -lt 1024 -or $Port -gt 65535) { throw 'Port must be between 1024 and 65535.' }
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$webRoot = Join-Path $repo 'src\ApprovalFlow.Web'
$dataRoot = Join-Path $repo 'App_Data'
New-Item -ItemType Directory -Path $dataRoot -Force | Out-Null
if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) {
    throw "Port $Port is already in use. Choose another port; the existing process was left running."
}
Push-Location (Join-Path $webRoot 'ClientApp')
try {
    if (-not (Test-Path -LiteralPath 'node_modules\vite')) {
        & npm ci
        if ($LASTEXITCODE -ne 0) { throw 'Frontend dependency installation failed.' }
    }
    & npm run build
    if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed.' }
} finally { Pop-Location }
& dotnet build (Join-Path $webRoot 'ApprovalFlow.Web.csproj') -m:1 -p:RestoreLockedMode=true -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
$dll = Join-Path $webRoot 'bin\Debug\net10.0\ApprovalFlow.Web.dll'
$saved = @{}
foreach ($key in @('ASPNETCORE_ENVIRONMENT','DOTNET_ENVIRONMENT','Database__Provider','ConnectionStrings__ApprovalFlowSqlite','Database__SqliteAttachmentsPath','Email__Enabled')) {
    $saved[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
}
try {
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:DOTNET_ENVIRONMENT = 'Development'
    $env:Database__Provider = 'Sqlite'
    $env:ConnectionStrings__ApprovalFlowSqlite = 'Data Source="' + (Join-Path $dataRoot 'approvalflow.db') + '";Foreign Keys=True;Default Timeout=30'
    $env:Database__SqliteAttachmentsPath = Join-Path $dataRoot 'sqlite-attachments'
    $env:Email__Enabled = 'false'
    $arguments = '"' + $dll + '" --contentRoot "' + $webRoot + '" --urls http://localhost:' + $Port
    $process = Start-Process -FilePath 'dotnet' -ArgumentList $arguments -WorkingDirectory $webRoot -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $dataRoot 'sqlite-preview-stdout.log') -RedirectStandardError (Join-Path $dataRoot 'sqlite-preview-stderr.log')
    $process.Id | Set-Content -LiteralPath (Join-Path $dataRoot 'sqlite-preview-process-id.txt')
} finally {
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key], 'Process') }
}
$url = "http://localhost:$Port"
$ready = $null
for ($i = 0; $i -lt 40; $i++) {
    if ($process.HasExited) { throw 'SQLite preview exited. See App_Data/sqlite-preview-stderr.log.' }
    try { $ready = Invoke-RestMethod -Uri "$url/health/ready" -TimeoutSec 2; if ($ready.status -eq 'ready') { break } } catch { }
    Start-Sleep -Milliseconds 500
}
if ($null -eq $ready -or $ready.databaseProvider -ne 'SQLite') {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id }
    throw 'SQLite preview did not become ready. See App_Data/sqlite-preview-stderr.log.'
}
if (-not $NoBrowser) { Start-Process $url }
Write-Output "SQLite preview: $url"
Write-Output "Database: $(Join-Path $dataRoot 'approvalflow.db')"
