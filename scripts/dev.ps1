# Estaleiro — one-shot local dev orchestrator (Windows / pwsh).
# Usage: ./scripts/dev.ps1 [-SkipSupabase]
param([switch]$SkipSupabase)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if (-not $SkipSupabase) {
    Write-Host "==> Starting local Supabase stack (Docker)..." -ForegroundColor Cyan
    npx supabase start
    Write-Host "==> Supabase status (copy anon/service keys into env files if first run):" -ForegroundColor Cyan
    npx supabase status
}

Write-Host "==> Applying EF Core migrations..." -ForegroundColor Cyan
dotnet ef database update --project api/src/Estaleiro.Infrastructure --startup-project api/src/Estaleiro.Api

Write-Host "==> Starting API (http://localhost:5000) and Web (http://localhost:5173)..." -ForegroundColor Cyan
$api = Start-Process pwsh -ArgumentList '-NoExit','-Command',"dotnet run --project $root/api/src/Estaleiro.Api" -PassThru
$web = Start-Process pwsh -ArgumentList '-NoExit','-Command',"npm --prefix $root/web run dev" -PassThru
Write-Host "API pid=$($api.Id) Web pid=$($web.Id). Ctrl+C in each window to stop; 'npx supabase stop' to stop the DB stack."
