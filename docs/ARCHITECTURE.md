# Architettura — FinancialDataAnalyzer

*Versione 2 — la bozza 1 è stata approvata e implementata. Le differenze tra progetto e implementazione sono elencate nel §12. I codici RF/RNF rimandano a `REQUIREMENTS.md`.*

## 1. Visione d'insieme

L'applicazione è organizzata in quattro strati con dipendenze in una sola direzione, dall'alto verso il basso.

Lo strato di **interfaccia (UI)** gestisce menu, input dell'utente e stampa dei risultati. Non contiene logica di elaborazione e non conosce thread, canali o semafori.

Lo strato di **orchestrazione (Runners)** contiene un "esecutore" per ciascuna modalità: sequenziale, pipeline concorrente e parallela, più un esecutore di benchmark che le confronta. Ogni esecutore decide *come* si svolge l'elaborazione, cioè quanti task, quali canali e quale sincronizzazione, ma non *cosa* si calcola.

Lo strato dei **servizi e dei worker** contiene il lavoro vero e proprio. I servizi sono generazione del dataset, lettura e validazione dei CSV e calcolo degli indicatori. I worker sono i task di lunga durata della pipeline: lettori, consumatori, aggregatore, indicatore di avanzamento e ascoltatore della tastiera.

Lo strato dei **modelli** contiene i dati che passano da un componente all'altro. Sono quasi tutti `record` immutabili, ed è proprio l'immutabilità a permettere di scambiarli fra thread senza sincronizzazione.

La scelta più importante è la **separazione tra calcolo e concorrenza**. Le funzioni che calcolano gli indicatori sono pure: ricevono una serie e restituiscono un risultato, senza stato condiviso. Tutte e tre le modalità usano esattamente le stesse funzioni, e cambia soltanto il modo in cui vengono chiamate. È questo che rende possibile verificare che le tre modalità diano risultati identici (RF-09) e confrontarne i tempi in modo onesto.

## 2. Struttura delle cartelle del codice

La struttura segue quella suggerita dal docente (Models, Services, Workers, Utilities), con l'aggiunta di due cartelle, `Runners` e `UI`, per tenere separate orchestrazione e interfaccia.

```
src/FinancialDataAnalyzer/
├── Program.cs                 punto di ingresso: crea le dipendenze e avvia il menu
├── Models/                    record immutabili e configurazione
├── Services/                  generazione dataset, lettura CSV, validazione, analisi
│   └── Indicators/            un file per indicatore
├── Workers/                   task di lunga durata della pipeline
├── Runners/                   le tre modalità di esecuzione e il benchmark
├── UI/                        menu, editor dei parametri, stampa dei risultati, console thread-safe
└── Utilities/                 statistiche condivise, misura dei tempi, helper vari
```

## 3. Classi e responsabilità

Le tabelle seguenti elencano le classi previste. I nomi sono in inglese, come stabilito in `CLAUDE.md`. I dettagli interni, come campi e firme esatte dei metodi, verranno decisi nella fase di implementazione, un componente alla volta.

### 3.1 Modelli (`Models/`)

| Classe | Tipo | Responsabilità |
|---|---|---|
| `PriceBar` | `readonly record struct` | Una riga della serie: data (`DateOnly`), Open, High, Low, Close (`double`), Volume (`long`). È uno struct per occupare poca memoria in array lunghi. |
| `SeriesData` | `record` | Ticker e array ordinato di `PriceBar`. È il messaggio che i lettori inseriscono nel canale. Non viene mai modificato dopo la creazione. |
| `IndicatorSet` | `record` | I valori finali degli indicatori di un titolo (rendimento, ultima SMA, ultima EMA, ultimo RSI, volatilità, drawdown, segnale). |
| `AnalysisResult` | `record` | Ticker, `IndicatorSet` e tempo impiegato per il calcolo. È il messaggio che i consumatori inviano all'aggregatore. |
| `ProcessingError` | `record` | Nome del file, tipo di errore (formato, validazione, timeout, I/O, calcolo) e messaggio. |
| `RunSummary` | `record` | Esito di un'esecuzione: conteggi, tempi di caricamento, calcolo e totale, risultati, errori, flag "parziale" se interrotta. |
| `BenchmarkReport` | `record` | Tempi medi per modalità, speedup, efficienza, esito della verifica di uguaglianza dei risultati, caratteristiche della macchina. |
| `AppSettings` | classe | I parametri configurabili (tabella in RF-02) con i valori di default e il metodo di validazione. Viene modificata solo dal menu, mai durante un'elaborazione. Ogni esecuzione ne riceve una **copia** immutabile (`AppSettingsSnapshot`), così una modifica dei parametri non può interferire con un'elaborazione in corso. |

### 3.2 Servizi (`Services/`)

| Classe | Responsabilità |
|---|---|
| `DatasetGenerator` | Genera i CSV con il moto browniano geometrico (RF-03) e, se richiesto, i file difettosi (RF-04). Usa un `Random` con seme diverso per ogni titolo, derivato dal seme globale, così il risultato non dipende dall'ordine di generazione. Scrive i file in modo asincrono e accetta un `CancellationToken`. |
| `CsvSeriesReader` | Legge un file in modo asincrono, riga per riga, e restituisce un `SeriesData`. Non decide nulla sulla concorrenza: è il chiamante a limitarla. |
| `SeriesValidator` | Controlla le regole di RF-05 (ordine delle date, prezzi positivi, coerenza High/Low). Restituisce un esito con l'eventuale motivo dello scarto. |
| `IIndicator` | Interfaccia di un indicatore: nome e calcolo su una serie. Ogni indicatore (`TotalReturn`, `SimpleMovingAverage`, `ExponentialMovingAverage`, `RelativeStrengthIndex`, `AnnualizedVolatility`, `MaxDrawdown`, `MovingAverageCrossover`) è una classe separata in `Services/Indicators/`. Aggiungerne uno nuovo non richiede di modificare il resto del codice (principio aperto/chiuso). |
| `SeriesAnalyzer` | Riceve l'elenco degli indicatori e applica tutti gli indicatori a una serie, producendo un `AnalysisResult`. È una funzione pura senza stato condiviso, e per questo può essere chiamata contemporaneamente da più thread senza alcuna sincronizzazione. |

### 3.3 Worker (`Workers/`)

| Classe | Responsabilità |
|---|---|
| `SeriesLoaderProducer` | Produttore. Per ogni file avvia un task di caricamento che attende il `SemaphoreSlim` dei lettori, legge e valida il file con timeout e scrive la serie nel canale delle serie. Quando tutti i caricamenti sono terminati, con successo o con errore, chiude il canale. |
| `AnalysisConsumer` | Consumatore, di cui esistono N istanze. Preleva serie dal canale finché il canale non è chiuso e vuoto, calcola gli indicatori con `SeriesAnalyzer` e scrive il risultato nel canale dei risultati. |
| `ResultAggregator` | Unico lettore del canale dei risultati. Accumula i risultati in una lista privata e alla fine costruisce classifiche e statistiche. Essendo l'unico a toccare quella lista, non servono lock: è il modello "un solo proprietario" (simile a un attore). |
| `ProgressReporter` | Ogni 250 ms, con un `PeriodicTimer`, legge i contatori condivisi e ridisegna la riga di avanzamento in console. Non modifica mai i contatori: li legge soltanto. |
| `KeyboardCancellationListener` | Controlla periodicamente se è stato premuto un tasto (`Console.KeyAvailable`) e, se è `Esc` o `Q`, annulla il `CancellationTokenSource` dell'esecuzione. Usa il polling invece di `Console.ReadKey`, che bloccherebbe un thread. |

### 3.4 Esecutori (`Runners/`)

| Classe | Responsabilità |
|---|---|
| `IAnalysisRunner` | Interfaccia comune: "esegui l'analisi su questo elenco di file con questi parametri e questo token, e restituisci un `RunSummary`". Il menu e il benchmark usano solo l'interfaccia. |
| `SequentialRunner` | Un file alla volta: lettura, validazione e calcolo nello stesso thread, senza canali né semafori. È il riferimento per lo speedup. Per non falsare il confronto legge i file in modo sincrono. |
| `PipelineRunner` | La modalità concorrente (RF-08). Crea i due canali limitati e il semaforo, avvia produttore, consumatori, aggregatore, reporter e ascoltatore della tastiera, attende la fine con `Task.WhenAll` e restituisce il riepilogo. È descritto nel dettaglio al §4. |
| `ParallelRunner` | Prima carica tutte le serie in memoria in modo asincrono, poi calcola gli indicatori con `Parallel.ForEach` (§7). Misura separatamente caricamento e calcolo. |
| `BenchmarkRunner` | Esegue le tre modalità sullo stesso dataset: un giro di riscaldamento, poi *k* ripetizioni misurate. Calcola medie, speedup ed efficienza, confronta i risultati delle tre modalità titolo per titolo e produce il `BenchmarkReport` (RF-09, RF-10). |

### 3.5 Interfaccia e utilità (`UI/`, `Utilities/`)

| Classe | Responsabilità |
|---|---|
| `MainMenu` | Ciclo del menu principale (RF-01). Smista le scelte, crea il `CancellationTokenSource` di ogni operazione e intercetta le eccezioni per mostrarle senza far terminare il programma. |
| `SettingsEditor` | Mostra e modifica `AppSettings` con validazione dell'input (RF-02). |
| `ResultPrinter` | Stampa la schermata finale (RF-12) e la tabella del benchmark. |
| `SafeConsole` | Unico punto da cui si scrive sulla console. Protegge ogni scrittura con un lock, perché il reporter e il menu potrebbero scrivere nello stesso momento e mescolare righe e colori. |
| `PipelineStats` | Contatori condivisi: file trovati, letti, scartati, serie in coda, serie elaborate, errori. Aggiornati con `Interlocked.Increment`/`Decrement` e letti con `Volatile.Read`, senza lock. |
| `ErrorLog` | Raccolta thread-safe degli errori, basata su una `ConcurrentQueue<ProcessingError>`. |
| `MachineInfo` | Raccoglie processore, numero di core logici, sistema operativo e versione di .NET da riportare nei benchmark (RNF-07). |

### 3.6 Relazioni fra i componenti

`Program` crea un'unica istanza dei servizi e la passa al `MainMenu` attraverso il costruttore (iniezione manuale delle dipendenze, senza librerie). Il `MainMenu` dipende soltanto da `IAnalysisRunner`, `DatasetGenerator`, `SettingsEditor` e `ResultPrinter`. Gli esecutori dipendono dai servizi e i worker sono creati dal `PipelineRunner` per ogni esecuzione e poi scartati. Nessun servizio dipende dalla UI, e nessuna classe conserva tra un'esecuzione e l'altra stato che possa essere condiviso per errore.

## 4. Flusso dei dati nella pipeline concorrente

```
                 SemaphoreSlim (max = lettori concorrenti)
                          │
 elenco file ──► [ task di caricamento × F ] ──► Channel<SeriesData> ──► [ AnalysisConsumer × N ] ──► Channel<AnalysisResult> ──► ResultAggregator ──► RunSummary
                 lettura async + validazione      bounded, capacità C        calcolo indicatori         bounded                    lista privata
                 + timeout per file                FullMode = Wait            (CPU-bound)
                          │                                                        │
                          └──────────── errori ──► ErrorLog (ConcurrentQueue) ◄────┘
                                        contatori ──► PipelineStats (Interlocked) ──► ProgressReporter (ogni 250 ms)

 KeyboardCancellationListener ──► CancellationTokenSource ──► token passato a TUTTI i componenti
```

Il percorso di un singolo file si svolge in sette passi.

Primo: il produttore crea per il file un task di caricamento. Questo task attende di poter entrare nel `SemaphoreSlim`, così non più di *L* file ("lettori concorrenti") sono aperti contemporaneamente. Il disco è la risorsa limitata, e aprire centinaia di file insieme peggiorerebbe le prestazioni.

Secondo: ottenuto il semaforo, il task crea un token di timeout collegato al token globale (`CreateLinkedTokenSource` + `CancelAfter`) e legge il file in modo asincrono. Il timeout parte *dopo* l'ingresso nel semaforo. Se partisse prima, anche il tempo passato in coda verrebbe contato, e con molti file scatterebbero timeout falsi pur senza alcun problema reale di lettura.

Terzo: la serie letta viene validata. Il semaforo viene rilasciato subito dopo la lettura, in un blocco `finally`, prima di scrivere nel canale. In questo modo un lettore bloccato perché il canale è pieno non tiene occupato un "posto" del disco.

Quarto: la serie viene scritta nel canale delle serie con `WriteAsync(token)`. Se il canale è pieno (capacità *C*), il task attende in modo asincrono senza occupare un thread finché un consumatore non libera un posto. Questa è la **backpressure**: i lettori rallentano automaticamente quando i consumatori non tengono il passo, e la memoria resta limitata (RNF-06).

Quinto: uno degli *N* consumatori preleva la serie con `ReadAllAsync(token)`. Il canale consegna ogni elemento a un solo consumatore e in ordine di arrivo, quindi nessuna serie viene elaborata due volte o persa. Il consumatore calcola gli indicatori, che sono la parte pesante per la CPU, e scrive il risultato nel canale dei risultati.

Sesto: l'aggregatore, che è l'unico lettore del canale dei risultati, aggiunge il risultato alla sua lista privata.

Settimo: errori e contatori vengono aggiornati in strutture thread-safe che il reporter legge periodicamente.

## 5. Gestione dei task e terminazione ordinata

La parte più delicata di una pipeline non è farla partire ma farla **terminare**. Ogni stadio deve capire quando non arriveranno più dati, anche in caso di errore o di interruzione. La terminazione è affidata a una catena di completamenti, in cui ciascuno stadio chiude il canale a valle soltanto dopo che lui stesso ha finito.

Il produttore attende tutti i task di caricamento con `Task.WhenAll`. Nel blocco `finally` chiama `Writer.Complete()` sul canale delle serie, passando l'eventuale eccezione. I consumatori escono da `ReadAllAsync` quando il canale è chiuso e vuoto. Il `PipelineRunner` attende tutti i consumatori con `Task.WhenAll` e nel `finally` chiude il canale dei risultati. L'aggregatore termina quando il canale dei risultati è chiuso e vuoto. A quel punto il `PipelineRunner` ferma il reporter e l'ascoltatore della tastiera, con un token interno, e costruisce il `RunSummary`.

Tutti i worker sono avviati come `Task` sul thread pool. I consumatori, che fanno lavoro CPU-bound, vengono avviati con `Task.Run`, così il calcolo non gira mai sul thread che gestisce la console. Nessun worker crea `Thread` manualmente: il thread pool gestisce meglio il numero di thread, e i task si combinano con `async/await`, `Task.WhenAll` e la cancellazione. Nella relazione si spiegherà comunque la differenza fra `Thread` e `Task`.

## 6. Strategie di sincronizzazione, deadlock e starvation

### 6.1 Risorse condivise e come sono protette

| Risorsa condivisa | Chi la usa | Protezione | Motivazione |
|---|---|---|---|
| Accesso al disco (file aperti) | Task di caricamento | `SemaphoreSlim(L, L)` con `WaitAsync(token)` | Limita la risorsa senza bloccare thread: chi attende cede il thread al pool. |
| Buffer delle serie | Produttore → consumatori | `Channel<SeriesData>` bounded | Il canale è già thread-safe e realizza internamente mutua esclusione e attesa su buffer pieno o vuoto: non serve aggiungere lock. |
| Buffer dei risultati | Consumatori → aggregatore | `Channel<AnalysisResult>` bounded | Come sopra. Con `SingleReader = true` il canale può ottimizzarsi. |
| Lista dei risultati | Solo l'aggregatore | Nessuna (un solo proprietario) | Se un dato ha un solo thread che lo modifica, non c'è race condition. |
| Contatori di avanzamento | Tutti i worker / reporter | `Interlocked` e `Volatile.Read` | Operazioni atomiche su interi, più leggere di un lock. Un `++` normale perderebbe incrementi (race condition classica: leggi, modifica, scrivi). |
| Registro degli errori | Lettori e consumatori | `ConcurrentQueue<T>` | Inserimenti concorrenti senza lock esplicito. |
| Console | Reporter, menu, messaggi di errore | Un solo `lock` dentro `SafeConsole` | La console non è thread-safe rispetto a posizione del cursore e colori: le scritture vanno serializzate. Sezione critica breve e senza `await`. |
| Parametri (`AppSettings`) | Menu / esecuzione | Copia immutabile per esecuzione | Nessuna condivisione mutabile: il problema è eliminato alla radice. |
| `SeriesData`, `PriceBar` | Tutti | Immutabilità | Un dato che non cambia può essere letto da qualunque numero di thread. |

### 6.2 Prevenzione dei deadlock

Un deadlock richiede che valgano contemporaneamente le quattro condizioni di Coffman: mutua esclusione, possesso e attesa (*hold and wait*), assenza di prelazione e attesa circolare. L'architettura rende impossibile la seconda e la quarta condizione. Inoltre elimina le "attese senza fine" tipiche delle pipeline, che non sono deadlock in senso stretto ma bloccano il programma allo stesso modo.

| Scenario di blocco possibile | Come viene evitato |
|---|---|
| Un task tiene una risorsa e ne attende un'altra (*hold and wait*), formando un ciclo con un altro task. | Regola: nessun componente possiede mai due risorse insieme. Il semaforo dei lettori viene rilasciato **prima** di scrivere nel canale, e non esistono lock annidati né lock tenuti durante un'attesa su semaforo o canale. Senza *hold and wait* il ciclo non si può formare. |
| Un'eccezione o un timeout salta il `Release()` del semaforo, e i posti si esauriscono uno alla volta finché nessun lettore può più entrare. | `Release()` sempre nel `finally`, subito dopo un `WaitAsync` riuscito. Se `WaitAsync` viene annullato, il posto non è stato preso e non va rilasciato: la struttura `try/finally` inizia solo dopo l'acquisizione. |
| Il produttore non chiude il canale (per un'eccezione), quindi i consumatori aspettano per sempre nuovi dati. | `Writer.Complete(ex)` sempre nel `finally` del produttore; lo stesso vale per il canale dei risultati. |
| Tutti i consumatori falliscono, il canale si riempie e il produttore resta per sempre bloccato su `WriteAsync`. | Un errore su una singola serie viene catturato dentro il consumatore, che la registra e passa alla successiva senza morire. Un errore imprevisto e grave annulla il token dell'esecuzione (`CancellationTokenSource` collegato), e `WriteAsync(token)` del produttore si sblocca con `OperationCanceledException`. |
| L'aggregatore termina prima dei consumatori, il canale dei risultati si riempie e i consumatori si bloccano. | L'aggregatore non ha condizioni di uscita anticipata: legge fino alla chiusura del canale. In caso di interruzione tutti escono insieme grazie al token comune. |
| *Sync-over-async*: un `.Result` o `.Wait()` blocca un thread del pool in attesa di un task che ha bisogno proprio di quel thread. | Vietato da `CLAUDE.md`: `async` fino in fondo, a partire da `async Task Main`. |
| Un `await` dentro un `lock` (non compila) oppure una lunga operazione dentro un `lock`, che blocca gli altri thread. | Il lock esiste solo in `SafeConsole` e protegge esclusivamente una scrittura sincrona e breve. |
| Configurazioni estreme (buffer 1, un solo lettore, un solo consumatore). | Nessuna logica dipende dai valori: con capacità 1 la pipeline procede "a passo singolo" ma avanza sempre. Fa parte dei criteri di accettazione dell'MVP. |

### 6.3 Prevenzione della starvation

Si ha starvation quando un task è pronto a procedere ma viene rimandato all'infinito perché altri gli passano sempre davanti. Nel progetto i punti da considerare sono tre.

Il primo è il **semaforo dei lettori**. `SemaphoreSlim` non garantisce di risvegliare i task in attesa nell'ordine di arrivo, quindi un file potrebbe essere servito più tardi di altri arrivati dopo. Ciò non produce starvation: l'insieme dei file è finito e fissato all'inizio, nessun nuovo task si aggiunge alla coda durante l'esecuzione, e ogni rilascio fa entrare qualcuno. Ogni file viene quindi servito in un numero finito di passi. Si tratta di un ritardo, non di un'attesa infinita, ed è anche il motivo per cui il timeout parte dopo l'ingresso nel semaforo.

Il secondo è il **canale delle serie**. Il canale è una coda FIFO: ogni serie inserita verrà consegnata prima di quelle inserite dopo. Nessuna serie può restare nel buffer per sempre mentre i consumatori ne elaborano altre.

Il terzo è il **bilanciamento del carico** fra consumatori. Ogni consumatore preleva una nuova serie appena ha finito la precedente (*work pulling*), invece di ricevere un blocco fisso di file assegnato all'inizio. Così un consumatore che capita su serie lunghe non lascia gli altri inattivi, e nessuno resta senza lavoro finché c'è lavoro.

### 6.4 Race condition evitate per costruzione

L'esempio classico è il contatore delle serie elaborate. Se più consumatori facessero `count++`, l'operazione si scomporrebbe in tre passi (lettura, incremento, scrittura), e due thread potrebbero leggere lo stesso valore e perdere un incremento. L'MVP userà `Interlocked.Increment`. Nella fase di Analisi critica (§10) si potrà mostrare sperimentalmente la versione errata con `++`, documentandola in `docs/EXPERIMENTS.md` e osservando che il totale finale non coincide con il numero di file.

## 7. Modalità parallela e confronto delle prestazioni

Nella modalità parallela il problema viene diviso in due fasi nette. Nella prima tutte le serie vengono caricate in memoria, con lo stesso lettore asincrono e lo stesso semaforo. Nella seconda gli indicatori vengono calcolati con `Parallel.ForEach`, usando `ParallelOptions` con `MaxDegreeOfParallelism` (dal parametro "grado di parallelismo") e il `CancellationToken`.

I risultati vengono scritti in un array preallocato, in cui l'iterazione che elabora la serie *i* scrive solo nella cella *i*. Ogni cella ha un solo scrittore, quindi non serve alcun lock. È un esempio di partizionamento dei dati, e l'assenza di contesa spiega perché questa modalità scala bene.

Il `BenchmarkRunner` confronta le tre modalità tenendo conto di alcuni aspetti, documentati in `docs/EXPERIMENTS.md`. Il calcolo degli indicatori è CPU-bound e beneficia del parallelismo fino al numero di core fisici. Il caricamento, invece, è I/O-bound e dipende dal disco e dalla cache del sistema operativo: dopo la prima lettura i file sono in cache, quindi le letture successive sono molto più veloci. Per questo il giro di riscaldamento non viene conteggiato, e i tempi di caricamento e di calcolo sono riportati separatamente. Il confronto è significativo solo in build `Release`. La verifica di uguaglianza dei risultati è possibile perché ogni serie è sempre elaborata per intero da un solo thread con le stesse funzioni, quindi i valori a virgola mobile coincidono esattamente. Uno speedup inferiore al numero di core è atteso, e la relazione dovrà spiegarne le cause: overhead di creazione e coordinamento dei task, parte sequenziale (legge di Amdahl), contesa sulla memoria e frequenza variabile del processore.

## 8. Cancellazione e timeout

Ogni operazione avviata dal menu crea un proprio `CancellationTokenSource`, la cui sorgente è l'ascoltatore della tastiera. Il suo token viene passato a ogni componente e da questi a ogni chiamata che lo accetta: `WaitAsync` del semaforo, `WriteAsync` e `ReadAllAsync` dei canali, lettura dei file, `ParallelOptions`, `PeriodicTimer`. Il calcolo degli indicatori su una singola serie è breve, quindi il token viene controllato tra una serie e l'altra e non dentro i cicli di calcolo, per non rallentarli.

Per il timeout di ogni file si crea un token collegato (`CreateLinkedTokenSource(tokenGlobale)`), a cui si applica `CancelAfter(timeout)`. Quando arriva una `OperationCanceledException` si distinguono due casi. Se il token globale è annullato, l'utente ha interrotto e l'eccezione va propagata per fermare tutto. Altrimenti è scaduto il timeout di quel file, che va registrato come errore di tipo "timeout" e scartato, senza fermare il resto. I `CancellationTokenSource` creati vengono sempre eliminati con `using`.

Dopo un'interruzione il `PipelineRunner` attende comunque che tutti i task terminino, così nessun task "orfano" continua a girare. Restituisce poi un `RunSummary` con i risultati raccolti fino a quel momento e il flag "parziale".

## 9. Gestione degli errori

Gli errori sono divisi in tre livelli. Gli **errori attesi su un singolo file**, cioè formato non valido, validazione fallita, timeout o file non leggibile, vengono catturati nel punto in cui avvengono, registrati in `ErrorLog` con un tipo preciso e conteggiati. Non interrompono l'elaborazione (RF-06). Gli **errori imprevisti in un worker** annullano l'esecuzione tramite il token collegato e vengono propagati: `Task.WhenAll` restituisce la prima eccezione, mentre la proprietà `Exception` del task contiene l'`AggregateException` con tutte. Il `PipelineRunner` raccoglie tutte le eccezioni, ignorando le `OperationCanceledException` dovute all'annullamento stesso, e le riporta nel riepilogo. Gli **errori dell'utente**, come input del menu non valido o cartella dati inesistente o vuota, vengono gestiti dalla UI con un messaggio e un ritorno al menu. Nessuna eccezione arriva fino a `Main` senza essere gestita (RNF-05).

## 10. Piano di implementazione per fasi

Ogni passo corrisponde a uno o più prompt salvati in `prompts/` e si chiude con compilazione, verifica e commit autorizzato.

| Fase | Contenuto | Prompt previsto |
|---|---|---|
| 1. Analisi | `REQUIREMENTS.md` (questa bozza) | `01-project-definition.md` |
| 2. Architettura | `ARCHITECTURE.md` (questa bozza), revisione e approvazione | `02-architecture.md` |
| 3. MVP — base | Modelli, `AppSettings`, `DatasetGenerator`, menu con generazione dataset | `03-first-implementation.md` |
| 3. MVP — calcolo | `CsvSeriesReader`, `SeriesValidator`, primi indicatori (rendimento, SMA, volatilità), `SeriesAnalyzer`, `SequentialRunner`, schermata dei risultati | `04-sequential-baseline.md` |
| 4. Estensione — concorrenza | `PipelineRunner` con canali, semaforo, consumatori, aggregatore, statistiche, interruzione da tastiera, timeout | `05-concurrency.md` |
| 4. Estensione — parallelo | Indicatori rimanenti, `ParallelRunner`, `BenchmarkRunner`, verifica di uguaglianza | `06-parallel-benchmark.md` |
| 5. Analisi critica | Revisione da parte dell'agente: race condition, deadlock, eccezioni perse; esperimento con `++` non atomico | `07-review.md` |
| 6. Ottimizzazione | Variazione del grado di parallelismo e della capacità del buffer, misure reali in `EXPERIMENTS.md` | `08-optimization.md` |
| 7. Documentazione | README completo, aggiornamento di questo documento, `AI_USAGE.md` | `09-documentation.md` |

## 11. Decisioni da confermare

Prima di passare all'implementazione lo studente deve confermare o modificare alcune scelte. La prima riguarda le cartelle aggiuntive `Runners/` e `UI/` rispetto alla struttura suggerita dal docente. La seconda è l'uso di `double` invece di `decimal` per i prezzi, scelto per la velocità di calcolo e perché gli indicatori statistici non richiedono la precisione monetaria esatta. La terza è la lettura sincrona nella modalità sequenziale, per avere un riferimento "puro" senza alcuna concorrenza. La quarta è l'avvio di un task per ogni file limitato dal semaforo, invece di un numero fisso di task lettori che prelevano i percorsi da un canale. Entrambe le soluzioni sono corrette: la prima mostra meglio l'uso di `SemaphoreSlim` e di `Task.WhenAll`, la seconda consuma meno memoria con decine di migliaia di file. Infine vanno sciolti i punti aperti elencati in `REQUIREMENTS.md`, §9.

## 12. Implementazione: differenze rispetto alla bozza 1 e verifica delle regole

### 12.1 Differenze

L'implementazione segue il progetto, con sei aggiustamenti emersi scrivendo il codice.

**Ascoltatore della tastiera.** Lo avvia il `MainMenu` (metodo `RunCancellableAsync`) per tutte le operazioni lunghe, cioè generazione, tre modalità di analisi e benchmark, invece che il solo `PipelineRunner`. Il menu crea il `CancellationTokenSource`, passa il token all'operazione e alla fine ferma l'ascoltatore. Prima di eliminare il token attende che l'ascoltatore sia terminato, così nessun task gli sopravvive.

**Chiusura dei canali.** I canali vengono chiusi con `TryComplete()` senza passare l'eccezione. Gli errori non viaggiano nel canale ma vengono raccolti dai task stessi (`Task.WhenAll` e la proprietà `Exception`), e ciò semplifica il comportamento dei consumatori, che terminano sempre in modo normale quando il canale è chiuso e vuoto.

**Errori imprevisti.** Un errore imprevisto in un componente annulla l'intera esecuzione. Ogni task della pipeline è avvolto nella funzione locale `Guard`, che in caso di eccezione diversa dalla cancellazione chiama `CancelAsync()` sul token collegato dell'esecuzione. È la difesa contro lo scenario in cui un produttore resta bloccato su un canale pieno perché i consumatori sono morti.

**Indicatori.** Gli indicatori sono in un unico file, `Services/Indicators/Indicators.cs`, invece che uno per file: sono classi brevi ed è più comodo leggerle insieme. Ognuna resta comunque una classe separata che implementa `IIndicator`. Si è aggiunto `MonteCarloValueAtRisk`, che usa un `Random` locale a ogni chiamata, perché `Random` non è thread-safe, con un seme derivato dal ticker tramite `StableHash`. Il risultato non dipende quindi né dal thread né dall'ordine di esecuzione.

**Modalità parallela.** La modalità parallela usa l'overload di `Parallel.ForEach` che fornisce l'indice dell'elemento, così il risultato *i* va nella cella *i* dell'array.

**Menu.** Il menu offre anche l'analisi sequenziale e quella parallela come voci separate, l'esportazione, l'autoverifica e l'esperimento sulla race condition (`UI/RaceConditionDemo.cs`), che mette a confronto `count++`, `lock` e `Interlocked.Increment`.

### 12.2 Dove si trova ogni meccanismo

| Meccanismo | File |
|---|---|
| `SemaphoreSlim` con `WaitAsync` + `Release` nel `finally` | `Workers/SeriesLoaderProducer.cs`, `Services/SeriesLoader.cs` (`LoadAllAsync`) |
| Timeout con token collegato (`CreateLinkedTokenSource` + `CancelAfter`) | `Services/SeriesLoader.cs` (`LoadAsync`) |
| `Channel<T>` limitati, backpressure, chiusura a catena | `Runners/PipelineRunner.cs`, `Workers/SeriesLoaderProducer.cs` |
| Consumatori con `ReadAllAsync` (work pulling) | `Workers/AnalysisConsumer.cs` |
| Proprietario unico dei risultati, senza lock | `Workers/ResultAggregator.cs` |
| `Interlocked` e `Volatile` | `Utilities/PipelineStats.cs` |
| `ConcurrentQueue` | `Utilities/ErrorLog.cs` |
| `lock` (tipo `System.Threading.Lock`) sulla console | `UI/SafeConsole.cs` |
| `PeriodicTimer` | `Workers/ProgressReporter.cs` |
| Cancellazione cooperativa da tastiera | `Workers/KeyboardCancellationListener.cs`, `UI/MainMenu.cs` |
| `Task.WhenAll` e raccolta delle eccezioni | `Runners/PipelineRunner.cs`, `Services/SeriesLoader.cs` |
| `Parallel.ForEach` con `ParallelOptions` | `Runners/ParallelRunner.cs` |
| Misure, speedup, verifica di uguaglianza | `Runners/BenchmarkRunner.cs`, `Services/ResultComparer.cs` |

### 12.3 Verifica delle regole di `CLAUDE.md`

La revisione finale (prompt 07) ha verificato le otto regole di concorrenza file per file, con questo esito.

Nel codice non compare mai `.Result`, `.Wait()` o `GetAwaiter().GetResult()`: il programma è asincrono a partire dalle istruzioni di primo livello di `Program.cs`.

Ogni metodo lungo riceve un `CancellationToken` e lo passa a `WaitAsync`, `WriteAsync`, `ReadAllAsync`, `ReadLineAsync`, `Task.Delay`, `PeriodicTimer` e `ParallelOptions`.

Ogni `WaitAsync` riuscito è seguito da `try { … } finally { Release(); }`, e nessun task possiede contemporaneamente un posto del semaforo e un'attesa sul canale.

L'unico `lock` del programma, escluso l'esperimento didattico, è in `SafeConsole`. Protegge solo scritture sincrone e brevi e non contiene `await` né altri lock.

I canali sono tutti limitati con `FullMode.Wait` e vengono chiusi nei blocchi `finally`.

I dati che passano fra i thread (`SeriesData`, `PriceBar`, `AnalysisResult`, `AppSettingsSnapshot`) sono immutabili. Gli unici dati mutabili condivisi sono i contatori, gestiti con `Interlocked`, e il registro errori, una `ConcurrentQueue`.

Gli errori attesi su un file non interrompono l'elaborazione, mentre le eccezioni impreviste vengono raccolte e mostrate nella schermata finale.

I benchmark si eseguono in Release, con un giro di riscaldamento, e le misure vengono riportate solo se reali (`docs/EXPERIMENTS.md`).
