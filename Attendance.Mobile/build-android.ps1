$ErrorActionPreference = "Stop"

$workspaceRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$buildAlias = Join-Path $tempRoot "ApprovalFlowMobilePreview"
if ($buildAlias -match "[^\u0000-\u007F]") {
    throw "Android resource packaging requires an ASCII temporary path. TEMP is: $tempRoot"
}

if (Test-Path -LiteralPath $buildAlias) {
    $existingAlias = Get-Item -LiteralPath $buildAlias -Force
    if (-not ($existingAlias.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "The Android build alias already exists and is not a junction: $buildAlias"
    }
    $existingTarget = [IO.Path]::GetFullPath([string]($existingAlias.Target | Select-Object -First 1)).TrimEnd("\")
    $expectedTarget = [IO.Path]::GetFullPath($workspaceRoot).TrimEnd("\")
    if ($existingTarget -ine $expectedTarget) {
        throw "The Android build alias points to a different directory: $existingTarget"
    }
}
else {
    New-Item -ItemType Junction -Path $buildAlias -Target $workspaceRoot | Out-Null
}

$projectPath = Join-Path $buildAlias "Attendance.Mobile\src\Attendance.Mobile\Attendance.Mobile.csproj"
$assetsPath = Join-Path $buildAlias "Attendance.Mobile\src\Attendance.Mobile\obj\project.assets.json"
$buildExitCode = 0
Push-Location $buildAlias
try {
	if (-not (Test-Path -LiteralPath $assetsPath)) {
		& dotnet restore $projectPath -p:TargetFrameworks=net10.0-android
		$buildExitCode = $LASTEXITCODE
	}
	if ($buildExitCode -eq 0) {
		& dotnet build $projectPath -c Release -f net10.0-android -p:TargetFrameworks=net10.0-android --no-restore -v minimal
		$buildExitCode = $LASTEXITCODE
	}
}
finally {
	Pop-Location
}
if ($buildExitCode -ne 0) { exit $buildExitCode }

$apkPath = Join-Path $buildAlias "Attendance.Mobile\src\Attendance.Mobile\bin\Release\net10.0-android\com.example.approvalflow.attendance.dev-Signed.apk"
if (-not (Test-Path -LiteralPath $apkPath)) {
    throw "Android build completed without producing the expected signed APK: $apkPath"
}

$artifactDirectory = Join-Path $PSScriptRoot "artifacts"
New-Item -ItemType Directory -Path $artifactDirectory -Force | Out-Null
$artifactPath = Join-Path $artifactDirectory "Attendance.Mobile-preview.apk"
Copy-Item -LiteralPath $apkPath -Destination $artifactPath -Force
Write-Output "Android preview APK: $artifactPath"
