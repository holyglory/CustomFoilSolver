[CmdletBinding()]
param(
    [switch]$IncludeValidation,
    [switch]$SkipRestore,
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$cpuCount = [Environment]::ProcessorCount
$runsettingsPath = Join-Path $repoRoot "tests.runsettings"
$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$logRoot = Join-Path $repoRoot "artifacts\test-logs\$timestamp"

New-Item -ItemType Directory -Path $logRoot -Force | Out-Null

function Invoke-DotNetStep {
    param(
        [string]$Label,
        [string[]]$Arguments
    )

    Write-Host "[$Label] dotnet $($Arguments -join ' ')"
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "[$Label] failed with exit code $LASTEXITCODE."
    }
}

function New-TestShard {
    param(
        [string]$Name,
        [string]$ProjectPath,
        [string]$Filter = ""
    )

    $arguments = @(
        "test",
        $ProjectPath,
        "--no-build",
        "--no-restore",
        "-m:$cpuCount",
        "--settings",
        $runsettingsPath,
        "--logger",
        "console;verbosity=minimal")

    if (-not [string]::IsNullOrWhiteSpace($Filter)) {
        $arguments += @("--filter", $Filter)
    }

    return [pscustomobject]@{
        Name = $Name
        Arguments = $arguments
    }
}

function Start-TestShard {
    param(
        [pscustomobject]$Shard
    )

    $stdoutPath = Join-Path $logRoot "$($Shard.Name).stdout.log"
    $stderrPath = Join-Path $logRoot "$($Shard.Name).stderr.log"
    $process = Start-Process `
        -FilePath "dotnet" `
        -ArgumentList $Shard.Arguments `
        -WorkingDirectory $repoRoot `
        -RedirectStandardOutput $stdoutPath `
        -RedirectStandardError $stderrPath `
        -PassThru

    Write-Host "[start] $($Shard.Name)"
    return [pscustomobject]@{
        Name = $Shard.Name
        Process = $process
        Stdout = $stdoutPath
        Stderr = $stderrPath
    }
}

if (-not (Test-Path $runsettingsPath)) {
    throw "Runsettings file not found: $runsettingsPath"
}

if (-not $SkipRestore) {
    Invoke-DotNetStep -Label "restore" -Arguments @("restore", "CustomFoilSolver.sln", "-m:$cpuCount", "-v:minimal")
}

if (-not $SkipBuild) {
    Invoke-DotNetStep -Label "build" -Arguments @("build", "CustomFoilSolver.sln", "--no-restore", "-m:$cpuCount", "-v:minimal")
}

$numericsProject = Join-Path $repoRoot "tests\CustomFoilSolver.Numerics.Tests\CustomFoilSolver.Numerics.Tests.csproj"
$meshingProject = Join-Path $repoRoot "tests\CustomFoilSolver.Meshing.Tests\CustomFoilSolver.Meshing.Tests.csproj"
$casesProject = Join-Path $repoRoot "tests\CustomFoilSolver.Cases.Tests\CustomFoilSolver.Cases.Tests.csproj"

$shards = @(
    (New-TestShard -Name "cases" -ProjectPath $casesProject),
    (New-TestShard -Name "steady-flow" -ProjectPath $numericsProject -Filter "FullyQualifiedName~SteadyFlowSolverTests"),
    (New-TestShard -Name "turbulent-flow" -ProjectPath $numericsProject -Filter "FullyQualifiedName~TurbulentFlowSolverTests"),
    (New-TestShard -Name "surface-force" -ProjectPath $numericsProject -Filter "FullyQualifiedName~SurfaceForceIntegratorTests"),
    (New-TestShard -Name "bicgstab" -ProjectPath $numericsProject -Filter "FullyQualifiedName~BiCgStabSolverTests"),
    (New-TestShard -Name "least-squares-gradient" -ProjectPath $numericsProject -Filter "FullyQualifiedName~LeastSquaresGradientCalculatorTests"),
    (New-TestShard -Name "komega-transport" -ProjectPath $numericsProject -Filter "FullyQualifiedName~KOmegaModelTransportTests"),
    (New-TestShard -Name "surface-discretizer" -ProjectPath $meshingProject -Filter "FullyQualifiedName~SectionSurfaceDiscretizerTests")
)

if ($IncludeValidation) {
    $validationShards = @(
        (New-TestShard -Name "validation-runtime-mapping" -ProjectPath $numericsProject -Filter "FullyQualifiedName~Benchmark_harness_reuses_runtime_outcomes_with_explicit_condition_mapping"),
        (New-TestShard -Name "validation-high-lift-blocking" -ProjectPath $numericsProject -Filter "FullyQualifiedName~Selected_multi_element_blocking_lane_passes_with_converged_status_and_grouped_body_outputs"),
        (New-TestShard -Name "validation-artifacts" -ProjectPath $numericsProject -Filter "FullyQualifiedName~Gating_cases_emit_machine_and_human_artifacts_from_the_same_comparison_data"),
        (New-TestShard -Name "validation-gate-policy" -ProjectPath $numericsProject -Filter "FullyQualifiedName~Declared_blocking_cases_must_pass_and_any_remaining_report_only_cases_stay_explicitly_non_blocking"),
        (New-TestShard -Name "validation-convergence-artifacts" -ProjectPath $numericsProject -Filter "FullyQualifiedName~Convergence_artifacts_project_from_the_typed_result_for_a_shipped_benchmark_case"),
        (New-TestShard -Name "validation-convergence-ready" -ProjectPath $numericsProject -Filter "FullyQualifiedName~Selected_multi_element_lane_reports_ready_convergence_evidence_on_the_shipped_path")
    )
    $shards += $validationShards
}

$running = $shards | ForEach-Object { Start-TestShard -Shard $_ }

foreach ($entry in $running) {
    $entry.Process.WaitForExit()
    $entry.Process.Refresh()
}

$results = $running | ForEach-Object {
    $exitCode = if ($_.Process.HasExited) { [int]$_.Process.ExitCode } else { -1 }
    [pscustomobject]@{
        Name = $_.Name
        ExitCode = $exitCode
        Stdout = $_.Stdout
        Stderr = $_.Stderr
    }
}

Write-Host ""
Write-Host "Parallel test shard summary"
$results | Sort-Object Name | Format-Table -AutoSize | Out-String | Write-Host

$failed = $results | Where-Object { $_.ExitCode -ne 0 }
if ($failed.Count -gt 0) {
    Write-Host "Failed shards:"
    foreach ($entry in $failed) {
        Write-Host " - $($entry.Name)"
        Write-Host "   stdout: $($entry.Stdout)"
        Write-Host "   stderr: $($entry.Stderr)"
    }

    exit 1
}

Write-Host "All shards passed. Logs: $logRoot"
