param(
    [ValidateSet("EditMode", "PlayMode")]
    [string]$Platform = "EditMode",
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe"
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$results = Join-Path $repo "TestResults-$Platform.xml"
$log = Join-Path $repo "Logs\test-$Platform.log"
New-Item -ItemType Directory -Force (Join-Path $repo "Logs") | Out-Null
if (Test-Path $results) { Remove-Item $results -Force }

$unityArgs = @("-batchmode", "-projectPath", "`"$repo`"", "-runTests", "-testPlatform", $Platform,
          "-testResults", "`"$results`"", "-logFile", "`"$log`"")
$p = Start-Process -FilePath $Unity -ArgumentList $unityArgs -Wait -PassThru -NoNewWindow

if (-not (Test-Path $results)) {
    Write-Host "No test results (Unity exit $($p.ExitCode)). Compile errors:"
    Select-String -Path $log -Pattern "error CS" | Select-Object -First 20 | ForEach-Object { Write-Host $_.Line }
    exit 1
}
[xml]$xml = Get-Content $results
$run = $xml.'test-run'
foreach ($case in $xml.SelectNodes("//test-case[@result='Failed']")) {
    Write-Host "FAILED: $($case.fullname)"
    Write-Host "  $($case.failure.message.'#cdata-section')"
}
Write-Host "Passed: $($run.passed) Failed: $($run.failed)"
if ([int]$run.failed -gt 0 -or [int]$run.total -eq 0) { exit 1 }
exit 0
