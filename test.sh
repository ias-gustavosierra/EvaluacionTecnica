#!/usr/bin/env bash
# Un solo comando: levanta SQL Server (Docker), corre pruebas del servidor y del cliente (axe-core incluido).
set -euo pipefail
cd "$(dirname "$0")"
[ -f .env ] || cp .env.example .env
docker compose up -d --wait
dotnet test tests/Api.Tests
(cd web && { [ -d node_modules ] || npm ci --silent; } && npx ng test --watch=false --browsers=ChromeHeadless)
