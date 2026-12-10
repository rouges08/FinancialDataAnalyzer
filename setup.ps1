# setup.ps1 - Inizializzazione del repository FinancialDataAnalyzer
# Esegue: git init, creazione della soluzione .NET 10 e del progetto Console.
# NON fa commit: il primo commit si fa dopo l'approvazione di REQUIREMENTS.md e ARCHITECTURE.md.

$ErrorActionPreference = "Stop"
Set-Location -Path $PSScriptRoot

Write-Host "== Controllo strumenti ==" -ForegroundColor Cyan
git --version
$sdks = dotnet --list-sdks
$sdks
if (-not ($sdks -match "^10\.")) {
    Write-Host "ATTENZIONE: nessun SDK .NET 10 trovato. Installalo da https://dotnet.microsoft.com/download/dotnet/10.0 e rilancia lo script." -ForegroundColor Red
    exit 1
}

Write-Host "== Repository Git ==" -ForegroundColor Cyan
if (-not (Test-Path ".git")) {
    git init -b main
} else {
    Write-Host "Repository Git gia' presente, salto git init."
}

Write-Host "== Soluzione e progetto .NET 10 ==" -ForegroundColor Cyan
if (-not (Get-ChildItem -Filter "FinancialDataAnalyzer.sln*" -ErrorAction SilentlyContinue)) {
    dotnet new sln -n FinancialDataAnalyzer
}
if (-not (Test-Path "src/FinancialDataAnalyzer/FinancialDataAnalyzer.csproj")) {
    dotnet new console -n FinancialDataAnalyzer -o src/FinancialDataAnalyzer -f net10.0
    dotnet sln add src/FinancialDataAnalyzer/FinancialDataAnalyzer.csproj
}

Write-Host "== Cartelle del codice ==" -ForegroundColor Cyan
foreach ($dir in "Models", "Services/Indicators", "Workers", "Runners", "UI", "Utilities") {
    $path = "src/FinancialDataAnalyzer/$dir"
    New-Item -ItemType Directory -Force -Path $path | Out-Null
    if (-not (Get-ChildItem -Path $path -Force)) { New-Item -ItemType File -Path "$path/.gitkeep" | Out-Null }
}

Write-Host "== Verifica compilazione ==" -ForegroundColor Cyan
dotnet build

Write-Host "== Stato del repository (nessun commit eseguito) ==" -ForegroundColor Cyan
git status --short
Write-Host "Setup completato." -ForegroundColor Green
