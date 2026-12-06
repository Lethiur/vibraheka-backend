#!/usr/bin/env bash
# =============================================================================
# quality_gate.sh — Ejecuta las suites por categoría y exige 80% independiente
#
# Uso:
#   ./tool/quality_gate.sh
#
# Requisitos:
#   - dotnet SDK instalado
#   - reportgenerator: dotnet tool install -g dotnet-reportgenerator-globaltool
# =============================================================================

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
COVERAGE_DIR="$REPO_ROOT/coverage"
THRESHOLD=80
RUN_ID="$(date +%Y%m%d-%H%M%S)-$$"
RUN_DIR="$COVERAGE_DIR/run-$RUN_ID"

cd "$REPO_ROOT"
mkdir -p "$RUN_DIR"

if ! command -v reportgenerator >/dev/null 2>&1; then
  echo "reportgenerator no encontrado. Instalando la herramienta global..."
  dotnet tool install -g dotnet-reportgenerator-globaltool || exit 1
fi

if ! command -v reportgenerator >/dev/null 2>&1; then
  echo "ERROR: reportgenerator no está disponible en PATH."
  exit 1
fi

run_category() {
  local category="$1"
  local include="$2"
  local enforce_threshold="$3"
  shift 3

  local category_dir="$RUN_DIR/$category"
  local results_dir="$category_dir/results"
  local summary_file="$category_dir/report/Summary.txt"
  local test_failed=0
  local project

  mkdir -p "$results_dir" || return 1
  echo ""
  echo "========================================"
  echo "  Ejecutando categoría: $category"
  echo "========================================"

  for project in "$@"; do
    echo "dotnet test $project"
    if ! dotnet test "$project" \
      --collect:"XPlat Code Coverage" \
      --results-directory "$results_dir" \
      -- \
      "DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Include=$include" \
      "DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Exclude=[*Tests]*,[*Test]*"; then
      echo "ERROR: falló la suite $project."
      test_failed=1
    fi
  done

  if ! reportgenerator \
    -reports:"$results_dir/**/coverage.cobertura.xml" \
    -targetdir:"$category_dir/report" \
    -reporttypes:"Html;TextSummary;Cobertura" \
    -verbosity:Warning; then
    echo "ERROR: no se pudo generar el reporte de $category."
    return 1
  fi

  if [[ ! -f "$summary_file" ]]; then
    echo "ERROR: no se encontró el resumen: $summary_file"
    return 1
  fi

  local line_coverage
  line_coverage="$(awk -F': ' '/^Line coverage:/{gsub(/%/,"",$2); print $2; exit}' "$summary_file")"
  if [[ -z "$line_coverage" ]]; then
    echo "ERROR: el resumen no contiene cobertura de línea: $summary_file"
    return 1
  fi

  echo "Cobertura de línea ($category): ${line_coverage}%"
  if [[ "$enforce_threshold" == "true" ]]; then
    if awk -v coverage="$line_coverage" -v threshold="$THRESHOLD" 'BEGIN { exit !(coverage >= threshold) }'; then
      echo "PASS: $category alcanza el umbral independiente de ${THRESHOLD}%."
    else
      echo "FAIL: $category no alcanza el umbral de ${THRESHOLD}%."
      test_failed=1
    fi
  else
    echo "Cobertura funcional informativa; no compensa ni aprueba otra categoría."
  fi

  if [[ "$test_failed" -ne 0 ]]; then
    echo "FAIL: $category contiene suites fallidas o no satisface su gate."
    return 1
  fi

  echo "Reporte: $category_dir/report/index.html"
  return 0
}

gate_failed=0

if ! run_category "unitarias" \
  "[VibraHeka.Domain]*,[VibraHeka.Application]*,[VibraHeka.Infrastructure]*,[Infrastructure.Persistence]*,[Infrastructure.Rest.Client]*" \
  true \
  "tests/Domain.UnitTests/Domain.UnitTests.csproj" \
  "tests/Application.UnitTests/Application.UnitTests.csproj" \
  "tests/Infrastructure.UnitTests/Infrastructure.UnitTests.csproj" \
  "tests/Infrastructure.Persistence.UnitTest/Infrastructure.Persistence.UnitTest.csproj" \
  "tests/Infrastructure.Rest.Client.UnitTests/Infrastructure.Rest.Client.UnitTests.csproj"; then
  gate_failed=1
fi

if ! run_category "functional" \
  "[VibraHeka.Domain]*,[VibraHeka.Application]*,[VibraHeka.Infrastructure]*,[Infrastructure.Persistence]*,[Infrastructure.Rest.Client]*" \
  false \
  "tests/Application.FunctionalTests/Application.FunctionalTests.csproj"; then
  gate_failed=1
fi

if ! run_category "integracion" \
  "[VibraHeka.Infrastructure]*,[Infrastructure.Persistence]*,[Infrastructure.Rest.Client]*" \
  true \
  "tests/Infrastructure.IntegrationTests/Infrastructure.IntegrationTests.csproj" \
  "tests/Infrastructure.Persistence.IntegrationTests/Infrastructure.Persistence.IntegrationTests.csproj" \
  "tests/Infrastructure.Rest.Client.IntegrationTests/Infrastructure.Rest.Client.IntegrationTests.csproj"; then
  gate_failed=1
fi

if ! run_category "aceptacion" \
  "[VibraHeka.Web]*" \
  true \
  "tests/Web.AcceptanceTests/Web.AcceptanceTests.csproj"; then
  gate_failed=1
fi

echo ""
echo "========================================"
echo "  Verificando formato"
echo "========================================"
if ! dotnet format --verify-no-changes; then
  echo "ERROR: dotnet format --verify-no-changes falló."
  gate_failed=1
else
  echo "PASS: formato correcto."
fi

if [[ "$gate_failed" -ne 0 ]]; then
  echo ""
  echo "QUALITY GATE FAILED. Reportes conservados en: $RUN_DIR"
  exit 1
fi

echo ""
echo "QUALITY GATE PASSED. Reportes conservados en: $RUN_DIR"

