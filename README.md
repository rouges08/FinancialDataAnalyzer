# FinancialDataAnalyzer

Applicazione Console in C# (.NET 10) che genera un dataset di serie storiche di prezzi finanziari simulati, le carica in modo asincrono, le elabora con una pipeline concorrente produttori-consumatori, calcola indicatori finanziari e confronta i tempi dell'elaborazione sequenziale, concorrente e parallela.

Progetto per la consegna "Progetto di sviluppo software con C#, programmazione concorrente e AI", proposta n. 4 "Financial Data Analyzer".

## Obiettivi

Il dominio finanziario è il pretesto per affrontare in modo concreto i temi del corso. Il caricamento dei file è I/O-bound e viene reso asincrono. Il calcolo degli indicatori è CPU-bound e viene parallelizzato. Il passaggio dei dati dal caricamento al calcolo è un problema produttori-consumatori con buffer limitati. L'accesso al disco e alle statistiche condivise richiede sincronizzazione. Il confronto misurato fra le tre modalità mostra quanto rende ciascun approccio e perché.

## Funzionalità

Il menu testuale permette di generare un dataset ripetibile, cioè con un seme casuale. Le serie seguono il moto browniano geometrico, e si possono aggiungere file volutamente difettosi per verificare la gestione degli errori. Tutti i parametri sono configurabili con validazione. L'analisi si può avviare in tre modalità: pipeline concorrente, sequenziale o parallela. Durante l'analisi l'avanzamento è mostrato in tempo reale, e con `Esc` o `Q` l'elaborazione si interrompe ottenendo risultati parziali. La schermata finale riporta conteggi, tempi, classifiche, statistiche ed errori. Il benchmark confronta le tre modalità con speedup, efficienza, scalabilità per grado di parallelismo e verifica che i risultati siano identici. I risultati si possono esportare in CSV. Infine il menu offre un'autoverifica degli indicatori su valori calcolati a mano e un esperimento didattico sulla race condition.

Per ogni titolo vengono calcolati rendimento totale, SMA, EMA, RSI (Wilder), volatilità annualizzata, massimo drawdown, ultimo incrocio SMA breve/lunga e VaR 95% con simulazione Monte Carlo.

## Tecnologie

C# con .NET 10, applicazione Console, nessuna libreria esterna. Il versionamento è su Git e GitHub, e lo sviluppo è stato assistito da un agente AI (Claude): le istruzioni per l'agente sono in [`CLAUDE.md`](CLAUDE.md), i prompt di ogni fase in [`prompts/`](prompts/) e il registro in [`docs/AI_USAGE.md`](docs/AI_USAGE.md).

## Concetti di programmazione concorrente, asincrona e parallela

| Area della consegna | Applicazione nel progetto |
|---|---|
| A. Concorrenza | Produttore, N consumatori e aggregatore come `Task` indipendenti; contatori condivisi con `Interlocked`; registro errori `ConcurrentQueue`; console protetta da `lock` |
| B. Asincronia | Lettura dei file con `async/await`, `Task.WhenAll`, timeout per file con `CancellationTokenSource` collegati, cancellazione cooperativa, `PeriodicTimer`, raccolta delle eccezioni asincrone |
| C. Produttori-consumatori | `Channel<SeriesData>` e `Channel<AnalysisResult>` limitati con backpressure e chiusura a catena |
| D. Sincronizzazione | `SemaphoreSlim` sul numero di file aperti insieme; analisi e prevenzione di deadlock (condizioni di Coffman) e starvation |
| E. Parallelismo | `Parallel.ForEach` con `MaxDegreeOfParallelism`, partizionamento senza lock, confronto con la versione sequenziale, speedup ed efficienza |

I dettagli sono in [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md), i requisiti in [`docs/REQUIREMENTS.md`](docs/REQUIREMENTS.md) e le misure in [`docs/EXPERIMENTS.md`](docs/EXPERIMENTS.md).

## Compilazione ed esecuzione

Requisito: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
git clone https://github.com/rouges08/FinancialDataAnalyzer.git
cd FinancialDataAnalyzer
dotnet build
dotnet run --project src/FinancialDataAnalyzer              # uso normale
dotnet run --project src/FinancialDataAnalyzer -c Release   # per il benchmark
```

Il dataset viene scritto nella cartella `data/` e le esportazioni in `results/`, a partire dalla cartella da cui si avvia il programma. Entrambe le cartelle sono escluse da Git.

## Esempio di utilizzo

Si avvia il programma e si sceglie **1** per generare il dataset predefinito (200 titoli × 2520 giorni). Si sceglie poi **3** per analizzarlo con la pipeline concorrente: una riga si aggiorna ogni 250 ms con file letti, serie in coda nel buffer, serie elaborate e tempo trascorso. Al termine compare la schermata con le classifiche dei 10 titoli migliori e peggiori. Con **6** si avvia il confronto delle prestazioni, in build Release. Con **2** si possono cambiare per esempio i lettori concorrenti, la capacità del buffer o la latenza I/O simulata, e osservare come cambiano i tempi. Impostando "File malformati" a 7 e rigenerando il dataset, l'analisi elenca i file scartati con il motivo.

## Struttura

```
src/FinancialDataAnalyzer/
├── Program.cs     creazione delle dipendenze e avvio del menu
├── Models/        record immutabili e parametri
├── Services/      generatore, lettore CSV, validatore, caricatore, analizzatore, indicatori, esportazione
├── Workers/       produttore, consumatore, aggregatore, avanzamento, ascoltatore della tastiera
├── Runners/       modalità sequenziale, pipeline, parallela e benchmark
├── UI/            menu, parametri, stampa dei risultati, console thread-safe, autoverifica, esperimento
└── Utilities/     contatori atomici, registro errori, hash stabile, informazioni sulla macchina
```

## Autore

Stefano Rossi
