# =============================================================================
# quality_gate.ps1 — Ejecuta las suites por categoría y exige 80% independiente
#
# Uso:
#   .\tool\quality_gate.ps1
#
# Requisitos:
#   - dotnet SDK instalado
#   - reportgenerator: dotnet tool install -g dotnet-reportgenerator-globaltool
# =============================================================================

$ErrorActionPreference = 'Stop'

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..'))
$CoverageDir = Join-Path $RepoRoot 'coverage'
$Threshold = 80
$RunId = "$(Get-Date -Format 'yyyyMMdd-HHmmss')-$PID"
$RunDir = Join-Path $CoverageDir "run-$RunId"
$script:GateFailed = $false

Set-Location $RepoRoot
New-Item -ItemType Directory -Force -Path $RunDir | Out-Null

if (-not (Get-Command reportgenerator -ErrorAction SilentlyContinue)) {
    Write-Host "reportgenerator no encontrado. Instalando la herramienta global..."
    dotnet tool install -g dotnet-reportgenerator-globaltool
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR: no se pudo instalar reportgenerator."
        exit 1
    }
}

if (-not (Get-Command reportgenerator -ErrorAction SilentlyContinue)) {
    Write-Host "ERROR: reportgenerator no está disponible en PATH."
    exit 1
}

function Invoke-CategoryGate {
    param(
        [string]$Category,
        [string]$Include,
        [bool]$EnforceThreshold,
        [string[]]$Projects
    )

    $CategoryDir = Join-Path $RunDir $Category
    $ResultsDir = Join-Path $CategoryDir 'results'
    $SummaryFile = Join-Path $CategoryDir 'report\Summary.txt'
    $TestFailed = $false

    New-Item -ItemType Directory -Force -Path $ResultsDir | Out-Null
    Write-Host ""
    Write-Host "========================================"
    Write-Host "  Ejecutando categoría: $Category"
    Write-Host "========================================"

    foreach ($Project in $Projects) {
        Write-Host "dotnet test $Project"
        $TestArguments = @(
            $Project,
            '--collect:XPlat Code Coverage',
            '--results-directory',
            $ResultsDir,
            '--',
            "DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Include=$Include",
            'DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Exclude=[*Tests]*,[*Test]*'
        )
        dotnet test @TestArguments
        if ($LASTEXITCODE -ne 0) {
            Write-Host "ERROR: falló la suite $Project."
            $TestFailed = $true
        }
    }

    $ReportsPattern = Join-Path $ResultsDir '**\coverage.cobertura.xml'
    reportgenerator `
        "-reports:$ReportsPattern" `
        "-targetdir:$(Join-Path $CategoryDir 'report')" `
        "-reporttypes:Html;TextSummary;Cobertura" `
        '-verbosity:Warning'
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR: no se pudo generar el reporte de $Category."
        $script:GateFailed = $true
        return
    }

    if (-not (Test-Path $SummaryFile)) {
        Write-Host "ERROR: no se encontró el resumen: $SummaryFile"
        $script:GateFailed = $true
        return
    }

    $LineCoverageLine = Select-String -Path $SummaryFile -Pattern '^Line coverage:'
    if (-not $LineCoverageLine) {
        Write-Host "ERROR: el resumen no contiene cobertura de línea: $SummaryFile"
        $script:GateFailed = $true
        return
    }

    $LineCoverageStr = ($LineCoverageLine.Line -split ':')[1].Trim().TrimEnd('%').Trim()
    [double]$LineCoverage = 0
    $Parsed = [double]::TryParse(
        $LineCoverageStr,
        [System.Globalization.NumberStyles]::Number,
        [System.Globalization.CultureInfo]::InvariantCulture,
        [ref]$LineCoverage
    )
    if (-not $Parsed) {
        Write-Host "ERROR: cobertura de línea inválida: $LineCoverageStr"
        $script:GateFailed = $true
        return
    }

    Write-Host "Cobertura de línea ($Category): $LineCoverage%"
    if ($EnforceThreshold) {
        if ($LineCoverage -ge $Threshold) {
            Write-Host "PASS: $Category alcanza el umbral independiente de $Threshold%."
        }
        else {
            Write-Host "FAIL: $Category no alcanza el umbral de $Threshold%."
            $TestFailed = $true
        }
    }
    else {
        Write-Host "Cobertura funcional informativa; no compensa ni aprueba otra categoría."
    }

    if ($TestFailed) {
        Write-Host "FAIL: $Category contiene suites fallidas o no satisface su gate."
        $script:GateFailed = $true
    }
    else {
        Write-Host "Reporte: $(Join-Path $CategoryDir 'report\index.html')"
    }
}

Invoke-CategoryGate `
    -Category 'unitarias' `
    -Include '[VibraHeka.Domain]*,[VibraHeka.Application]*,[VibraHeka.Infrastructure]*,[Infrastructure.Persistence]*,[Infrastructure.Rest.Client]*' `
    -EnforceThreshold $true `
    -Projects @(
        'tests/Domain.UnitTests/Domain.UnitTests.csproj',
        'tests/Application.UnitTests/Application.UnitTests.csproj',
        'tests/Infrastructure.UnitTests/Infrastructure.UnitTests.csproj',
        'tests/Infrastructure.Persistence.UnitTest/Infrastructure.Persistence.UnitTest.csproj',
        'tests/Infrastructure.Rest.Client.UnitTests/Infrastructure.Rest.Client.UnitTests.csproj'
    )

Invoke-CategoryGate `
    -Category 'functional' `
    -Include '[VibraHeka.Domain]*,[VibraHeka.Application]*,[VibraHeka.Infrastructure]*,[Infrastructure.Persistence]*,[Infrastructure.Rest.Client]*' `
    -EnforceThreshold $false `
    -Projects @('tests/Application.FunctionalTests/Application.FunctionalTests.csproj')

Invoke-CategoryGate `
    -Category 'integracion' `
    -Include '[VibraHeka.Infrastructure]*,[Infrastructure.Persistence]*,[Infrastructure.Rest.Client]*' `
    -EnforceThreshold $true `
    -Projects @(
        'tests/Infrastructure.IntegrationTests/Infrastructure.IntegrationTests.csproj',
        'tests/Infrastructure.Persistence.IntegrationTests/Infrastructure.Persistence.IntegrationTests.csproj',
        'tests/Infrastructure.Rest.Client.IntegrationTests/Infrastructure.Rest.Client.IntegrationTests.csproj'
    )

Invoke-CategoryGate `
    -Category 'aceptacion' `
    -Include '[VibraHeka.Web]*' `
    -EnforceThreshold $true `
    -Projects @('tests/Web.AcceptanceTests/Web.AcceptanceTests.csproj')

Write-Host ""
Write-Host "========================================"
Write-Host "  Verificando formato"
Write-Host "========================================"
dotnet format --verify-no-changes
if ($LASTEXITCODE -ne 0) {
    Write-Host "ERROR: dotnet format --verify-no-changes falló."
    $script:GateFailed = $true
}
else {
    Write-Host "PASS: formato correcto."
}

if ($script:GateFailed) {
    Write-Host ""
    Write-Host "QUALITY GATE FAILED. Reportes conservados en: $RunDir"
    exit 1
}

Write-Host ""
Write-Host "QUALITY GATE PASSED. Reportes conservados en: $RunDir"
