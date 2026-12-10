# tools/finish.ps1 - Verifica completa del progetto, misure e commit.
# 1) compila; 2) prova automatica (dataset, pipeline, autoverifica, race condition);
# 3) prove di robustezza (file malformati, 1 lettore/1 consumatore/buffer 1, timeout);
# 4) benchmark in Release; 5) commit e push SOLO se compilazione e autoverifica sono OK.
# Tutto l'output finisce in tools/last-run.log (escluso da Git).

$ErrorActionPreference = "Continue"
Set-Location -Path (Join-Path $PSScriptRoot "..")
$log = "tools\last-run.log"
"=== Esecuzione del $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') ===" | Out-File $log -Encoding utf8

function Log([string]$text) {
    $text | Out-File $log -Append -Encoding utf8
    Write-Host $text
}

function RunApp([string]$title, [string]$keys, [string]$config) {
    Log ""
    Log "################ $title ################"
    $out = $keys | dotnet run -c $config --project src/FinancialDataAnalyzer 2>&1 | Out-String
    Log $out
    return $out
}

Get-ChildItem -Path src -Recurse -Filter .gitkeep -Force -ErrorAction SilentlyContinue | Remove-Item -Force

Log "################ BUILD ################"
$build = dotnet build -c Release 2>&1 | Out-String
Log $build
if ($LASTEXITCODE -ne 0) { Log "ESITO: BUILD FALLITA - nessun commit."; exit 1 }

if (Test-Path data) { Remove-Item -Recurse -Force data }

# 1 genera, 3 pipeline, 4 sequenziale, 5 parallela, 9 autoverifica, 10 race condition, 0 esci
$smoke = RunApp "PROVA FUNZIONALE" "1`n3`n4`n5`n9`n10`n0" "Release"
if ($smoke -notmatch "fallite: 0") { Log "ESITO: AUTOVERIFICA NON SUPERATA - nessun commit."; exit 1 }

# Benchmark con i parametri predefiniti
RunApp "BENCHMARK (parametri predefiniti)" "6`n0" "Release" | Out-Null

# Latenza I/O simulata 20 ms (parametro 10) e benchmark
RunApp "BENCHMARK (latenza I/O simulata 20 ms)" "2`n10`n20`n`n6`n0" "Release" | Out-Null

# Robustezza 1: 7 file malformati (parametro 3), rigenera (conferma s), analisi pipeline
RunApp "ROBUSTEZZA: 7 FILE MALFORMATI" "2`n3`n7`n`n1`ns`n3`n0" "Release" | Out-Null

# Robustezza 2: 1 lettore (6), 1 consumatore (7), buffer 1 (8): deve terminare senza blocchi
RunApp "ROBUSTEZZA: 1 LETTORE, 1 CONSUMATORE, BUFFER 1" "2`n6`n1`n7`n1`n8`n1`n`n3`n0" "Release" | Out-Null

# Robustezza 3: timeout 100 ms (9) con latenza 200 ms (10): tutti scartati per timeout
RunApp "ROBUSTEZZA: TIMEOUT 100 ms CON LATENZA 200 ms" "2`n9`n100`n10`n200`n`n3`n0" "Release" | Out-Null

# Ripristina il dataset standard
if (Test-Path data) { Remove-Item -Recurse -Force data }

Log ""
Log "################ GIT ################"
git add -A 2>&1 | Out-String | ForEach-Object { Log $_ }
git commit -m "Implementazione completa (prompt 02-07): pipeline concorrente, modalita sequenziale e parallela, benchmark, autoverifica, documentazione v2" 2>&1 | Out-String | ForEach-Object { Log $_ }
git push 2>&1 | Out-String | ForEach-Object { Log $_ }
Log "ESITO: COMPLETATO"
