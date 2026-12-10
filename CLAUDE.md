# CLAUDE.md — Istruzioni di progetto per l'agente

Questo file contiene le regole persistenti del progetto. Leggilo per intero all'inizio di ogni sessione e non contraddirlo. Se una richiesta dello studente è in conflitto con queste regole, segnalalo prima di procedere.

## Progetto

**FinancialDataAnalyzer** è un'applicazione Console in C# che carica in modo asincrono serie storiche di prezzi finanziari (generate in modo simulato e salvate su file CSV), le elabora con una pipeline concorrente produttori-consumatori, calcola indicatori finanziari (media mobile semplice ed esponenziale, RSI, volatilità, rendimento, massimo drawdown) e confronta i tempi dell'elaborazione sequenziale, concorrente e parallela.

Il progetto nasce dalla consegna "Progetto di sviluppo software con C#, programmazione concorrente e AI" (repository del docente `ITT-Blaise-Pascal-2627-4E/Concurrent_Parallel_Programming`), proposta n. 4 "Financial Data Analyzer".

La documentazione di riferimento è in `docs/REQUIREMENTS.md` e `docs/ARCHITECTURE.md`. Quando cambi qualcosa che le riguarda, aggiornale nello stesso passo.

## Vincoli del docente (non negoziabili)

| Elemento | Requisito |
|---|---|
| Linguaggio | C# |
| Framework | .NET 10 (`net10.0`) |
| Tipologia | Applicazione Console, avviabile da terminale |
| Interfaccia | Menu e output testuale (niente GUI, web o mobile) |
| Versionamento | Git + GitHub |
| Database / servizi esterni | Facoltativi: in questo progetto **non** si usano |

L'applicazione deve avere un menu iniziale, la possibilità di avviare un'elaborazione, la configurazione di alcuni parametri, la possibilità di interrompere le operazioni in corso e una schermata finale con i risultati.

Il progetto copre tutte e cinque le aree dei requisiti di programmazione (ne sono obbligatorie almeno tre): A concorrenza con Task e risorse condivise, B async/await con `Task.WhenAll` e gestione errori asincroni, C produttori-consumatori con buffer limitati (`Channel<T>` bounded), D sincronizzazione con `SemaphoreSlim`, mutua esclusione e prevenzione dei deadlock, E programmazione parallela con `Parallel.ForEach` e confronto dei tempi.

## Struttura del repository

```
FinancialDataAnalyzer/
├── src/FinancialDataAnalyzer/     codice (Program.cs, Models/, Services/, Workers/, Utilities/)
├── docs/                          REQUIREMENTS.md, ARCHITECTURE.md, AI_USAGE.md, EXPERIMENTS.md
├── prompts/                       un file .md numerato per ogni prompt significativo
├── CLAUDE.md                      questo file
├── README.md
├── .gitignore
└── FinancialDataAnalyzer.slnx
```

Non creare file fuori da questa cartella e non modificare file fuori dal repository.

## Regola fondamentale: sviluppo per fasi

Il progetto procede per fasi, nell'ordine: **Analisi → Architettura → MVP → Estensione → Ottimizzazione → Documentazione**. Non anticipare le fasi successive. In particolare:

1. Nelle fasi di Analisi e Architettura non si scrive logica applicativa in C#.
2. Ogni richiesta di implementazione riguarda una porzione piccola e ben delimitata (una funzione, una classe, un modulo), rispettando i principi SOLID.
3. Prima di modificare più di un file, presenta un piano e attendi conferma.
4. Al termine di ogni passo mostra il riepilogo dei file creati o modificati e il risultato della compilazione (`dotnet build`) e, quando previsti, dei test.

Fase attuale: **Implementazione completata (MVP, estensione, parallelo, benchmark, documentazione). Da fare: compilazione e verifica sul PC dello studente, misure reali in `docs/EXPERIMENTS.md`, revisione dello studente in vista dell'orale.**

Repository remoto: `https://github.com/rouges08/FinancialDataAnalyzer` (privato), branch `main`.

## Versionamento dei prompt

Ogni prompt significativo dello studente va salvato in `prompts/` come file Markdown numerato in modo progressivo (`02-architecture.md`, `03-first-implementation.md`, …), con il testo del prompt e, in fondo, una breve nota su cosa ha prodotto e quali decisioni ha preso lo studente. Se lo studente ti dà un prompt significativo e non l'ha ancora salvato, proponi di salvarlo prima di eseguirlo. Tieni aggiornato `docs/AI_USAGE.md` con il registro delle fasi.

## Git

Non fare commit né push senza autorizzazione esplicita dello studente. Quando ti viene chiesto un commit, usa messaggi brevi in italiano che dicano la fase e cosa cambia (es. `MVP: caricamento asincrono dei CSV`).

## Regole tecniche di concorrenza

Queste regole derivano da `docs/ARCHITECTURE.md` e servono a prevenire race condition, deadlock e starvation. Ogni deroga va discussa e documentata.

1. **Async fino in fondo**: mai `.Result`, `.Wait()` o `GetAwaiter().GetResult()` su un `Task`; `Main` è `async Task Main`.
2. **Cancellazione**: ogni metodo asincrono o di lunga durata riceve un `CancellationToken` e lo propaga (anche a `WriteAsync`, `ReadAllAsync`, `WaitAsync`, `Task.Delay`, `ParallelOptions`). L'interruzione da tastiera e i timeout passano tutti da `CancellationTokenSource`.
3. **SemaphoreSlim**: `WaitAsync(token)` seguito da `try { … } finally { Release(); }`, senza eccezioni. Mai acquisire un semaforo tenendone già un altro.
4. **lock**: solo per sezioni critiche brevi e sincrone; mai un `await` dentro un `lock`; mai lock annidati. Per i contatori usare `Interlocked`.
5. **Channel**: i canali sono sempre `Bounded` con capacità configurabile e `FullMode = Wait` (backpressure). Chi produce chiama `Writer.Complete(ex)` in un `finally`, anche in caso di errore, così i consumatori terminano.
6. **Stato condiviso**: preferire dati immutabili (`record`) e passaggio di messaggi tramite canale; le collezioni condivise sono `ConcurrentDictionary` o protette da un unico lock.
7. **Errori**: nessuna eccezione deve essere persa; le eccezioni dei task vengono raccolte (`Task.WhenAll`, `AggregateException`) e mostrate nella schermata finale. Un file CSV malformato non deve fermare l'intera elaborazione.
8. **Benchmark onesti**: non inventare mai risultati. I tempi si misurano con `Stopwatch` eseguendo davvero il programma (build `Release`), con un giro di riscaldamento, e si riportano insieme a parametri e caratteristiche della macchina in `docs/EXPERIMENTS.md`.

## Stile del codice

Codice pulito, nomi in inglese, commenti in italiano solo dove la logica non è ovvia (in particolare sui punti di sincronizzazione). `Nullable` e `ImplicitUsings` abilitati. Nessuna dipendenza NuGet esterna senza chiedere allo studente.

## Comandi

```
dotnet build
dotnet run --project src/FinancialDataAnalyzer
dotnet run --project src/FinancialDataAnalyzer -c Release   # per i benchmark
```
