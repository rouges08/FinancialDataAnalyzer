# FinancialDataAnalyzer

*README provvisorio: verrà completato nella fase di Documentazione con funzionalità implementate, esempio di utilizzo e risultati.*

Applicazione Console in C# (.NET 10) che genera e carica in modo asincrono serie storiche di prezzi finanziari simulati, le elabora con una pipeline concorrente produttori-consumatori, calcola indicatori finanziari e confronta i tempi dell'elaborazione sequenziale, concorrente e parallela.

Progetto per la consegna "Progetto di sviluppo software con C#, programmazione concorrente e AI", proposta n. 4 "Financial Data Analyzer".

## Stato

Fase di **Analisi e Architettura**: requisiti in [`docs/REQUIREMENTS.md`](docs/REQUIREMENTS.md), architettura in [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md). La logica applicativa non è ancora stata scritta.

## Tecnologie e concetti

C# e .NET 10, `async`/`await` e `Task.WhenAll`, `System.Threading.Channels` (canali limitati), `SemaphoreSlim`, `CancellationToken`, `Interlocked`, `Parallel.ForEach`, `Stopwatch`. Sviluppo assistito da Claude Code: le istruzioni per l'agente sono in [`CLAUDE.md`](CLAUDE.md) e i prompt versionati in [`prompts/`](prompts/).

## Compilazione ed esecuzione

```
dotnet build
dotnet run --project src/FinancialDataAnalyzer
```

## Autore

Stefano Rossi
