param(
    [string]$Configuration = 'Release',
    [switch]$SkipIntegration,
    [switch]$SkipAudit,
    [switch]$IncludeInfrastructure,
    [switch]$IncludeServices,
    [switch]$IncludeRender
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

# Reads the line coverage of one assembly from the report the coverage collector wrote under $results.
function Get-LineCoverage([string]$results, [string]$assembly) {
    # TRX also copies attachments under <machine>/In; read the collector output, once.
    $reports = @(Get-ChildItem -LiteralPath $results -Directory | ForEach-Object {
        Get-ChildItem -LiteralPath $_.FullName -File -Filter coverage.cobertura.xml
    })
    if ($reports.Count -ne 1) { throw "Expected exactly one fresh coverage report in $results." }
    [xml]$report = Get-Content -Raw -LiteralPath $reports[0].FullName
    $package = @($report.coverage.packages.package | Where-Object name -eq $assembly)
    if ($package.Count -ne 1) { throw "The whole $assembly assembly must be present in coverage." }
    $rate = [double]::Parse($package[0].'line-rate', [Globalization.CultureInfo]::InvariantCulture)
    return [Math]::Round(100 * $rate, 2)
}

Push-Location $root
try {
    $run = Join-Path $root ('evidence/run-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    New-Item -ItemType Directory -Force -Path $run | Out-Null

    # This repository treats warnings as errors, so a NuGet advisory on any package stops the restore.
    # -SkipAudit turns the audit off for a run when the advisory is known and the package decision is still open.
    $audit = @()
    if ($SkipAudit) { $audit += '-p:NuGetAudit=false' }
    dotnet restore Vairas.DocumentManagement.slnx @audit
    if ($LASTEXITCODE -ne 0) { throw 'Restore or NuGet audit failed.' }
    dotnet build Vairas.DocumentManagement.slnx -c $Configuration --no-restore --nologo @audit
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'EF tool restore failed.' }
    dotnet ef migrations has-pending-model-changes --project Vairas.DocumentManagement.Persistence --startup-project Vairas.DocumentManagement.Persistence --configuration $Configuration --no-build
    if ($LASTEXITCODE -ne 0) { throw 'EF model differs from its snapshot.' }

    # Unit tests need no Docker: Domain and Business have their own projects, the API project has a few of its own.
    dotnet test Vairas.DocumentManagement.Domain.Tests -c $Configuration --no-build --no-restore --settings coverage.runsettings --collect:'XPlat Code Coverage' --logger 'trx;LogFileName=unit.trx' --results-directory (Join-Path $run 'domain')
    if ($LASTEXITCODE -ne 0) { throw 'Domain unit tests failed.' }
    dotnet test Vairas.DocumentManagement.Business.Tests -c $Configuration --no-build --no-restore --settings coverage.runsettings --collect:'XPlat Code Coverage' --logger 'trx;LogFileName=unit.trx' --results-directory (Join-Path $run 'business')
    if ($LASTEXITCODE -ne 0) { throw 'Business unit tests failed.' }
    dotnet test Vairas.DocumentManagement.Tests -c $Configuration --no-build --no-restore --filter 'TestCategory=Unit' --logger 'trx;LogFileName=unit.trx' --results-directory (Join-Path $run 'api-unit')
    if ($LASTEXITCODE -ne 0) { throw 'API unit tests failed.' }

    # Each layer is measured by its own unit tests: Domain by Domain.Tests, Business by Business.Tests.
    $metrics = [ordered]@{
        'Vairas.DocumentManagement.Business' = Get-LineCoverage (Join-Path $run 'business') 'Vairas.DocumentManagement.Business'
        'Vairas.DocumentManagement.Domain'   = Get-LineCoverage (Join-Path $run 'domain') 'Vairas.DocumentManagement.Domain'
    }
    foreach ($name in $metrics.Keys) {
        if ($metrics[$name] -lt 70) { throw "Unit coverage below 70% for ${name}: $($metrics[$name])" }
        Write-Output "Unit-test line coverage of ${name}: $($metrics[$name])%"
    }

    $integration = 'NOT RUN'; $infrastructure = 'NOT RUN'; $services = 'NOT RUN'; $render = 'NOT RUN'
    if ($SkipIntegration) {
        Write-Output 'Integration tests NOT RUN: unit-only verification requested.'
    } else {
        # The API over HTTP with a PostgreSQL container.
        dotnet test Vairas.DocumentManagement.Tests -c $Configuration --no-build --no-restore --filter 'TestCategory=Integration' --logger 'trx;LogFileName=integration.trx' --results-directory (Join-Path $run 'integration')
        if ($LASTEXITCODE -ne 0) { throw 'PostgreSQL/HTTP integration tests failed.' }
        $integration = 'PASSED'
    }
    if ($IncludeInfrastructure) {
        # The storage and scanner adapters against real Azurite and ClamAV containers.
        dotnet test Vairas.DocumentManagement.Tests -c $Configuration --no-build --no-restore --filter 'TestCategory=Infrastructure' --logger 'trx;LogFileName=infrastructure.trx' --results-directory (Join-Path $run 'infrastructure')
        if ($LASTEXITCODE -ne 0) { throw 'Real Azurite/ClamAV tests failed.' }
        $infrastructure = 'PASSED'
    }
    if ($IncludeServices) {
        $learning = Join-Path $root '../Vairas.LearningTracking'
        if (-not (Test-Path (Join-Path $learning 'Vairas.LearningTracking.slnx'))) { throw 'Sibling service sources required for the six-service suite.' }
        Push-Location $learning
        try {
            dotnet restore Vairas.LearningTracking.slnx
            if ($LASTEXITCODE -ne 0) { throw 'Sibling restore failed.' }
            dotnet test Vairas.LearningTracking.slnx -c $Configuration --no-restore --filter FullyQualifiedName~FiveServiceTests --logger 'trx;LogFileName=six-services.trx' --results-directory (Join-Path $run 'services')
            if ($LASTEXITCODE -ne 0) { throw 'Six-service HTTP suite failed.' }
            $services = 'PASSED'
        } finally { Pop-Location }
    }
    if ($IncludeRender) {
        & (Join-Path $PSScriptRoot 'verify-render.ps1')
        $render = 'PASSED'
    }

    $npmCommand = if ($env:OS -eq 'Windows_NT') { 'npm.cmd' } else { 'npm' }
    Push-Location scripts/contract-tools
    try {
        & $npmCommand ci --ignore-scripts --no-fund
        if ($LASTEXITCODE -ne 0) { throw 'Contract tooling restore failed.' }
        & $npmCommand audit --audit-level=low
        if ($LASTEXITCODE -ne 0) { throw 'Contract tooling vulnerability audit failed.' }
    } finally { Pop-Location }
    node scripts/validate-contracts.cjs
    if ($LASTEXITCODE -ne 0) { throw 'Contract/source validation failed.' }
    node scripts/check-links.cjs
    if ($LASTEXITCODE -ne 0) { throw 'Local documentation link validation failed.' }

    $packages = dotnet list Vairas.DocumentManagement.slnx package --vulnerable --include-transitive --format json
    if ($LASTEXITCODE -ne 0) { throw 'NuGet vulnerability query failed.' }
    $packages | Set-Content -Encoding UTF8 (Join-Path $run 'dependency-audit.json')
    $data = ($packages -join "`n") | ConvertFrom-Json
    foreach ($project in $data.projects) {
        foreach ($framework in $project.frameworks) {
            foreach ($package in @($framework.topLevelPackages) + @($framework.transitivePackages)) {
                if ($package.vulnerabilities) { throw 'Vulnerable package reported.' }
            }
        }
    }

    @{
        verifiedAt      = (Get-Date).ToUniversalTime().ToString('o')
        unitCoverage    = $metrics
        postgres        = $integration
        infrastructure  = $infrastructure
        services        = $services
        render          = $render
        brokerTransport = 'NOT RUN'
    } | ConvertTo-Json -Depth 6 | Set-Content -Encoding UTF8 (Join-Path $run 'verification-summary.json')
    $rows = ($metrics.GetEnumerator() | ForEach-Object { "<tr><td>$($_.Key)</td><td>$($_.Value)%</td></tr>" }) -join ''
    "<!doctype html><html lang='en'><meta charset='utf-8'><title>Document Management verification</title><h1>Unit coverage</h1><table>$rows</table><p>PostgreSQL: $integration. Infrastructure: $infrastructure. Services: $services. Renderer: $render.</p>" | Set-Content -Encoding UTF8 (Join-Path $run 'coverage.html')
    Write-Output "Verification passed: $run"
} finally { Pop-Location }
