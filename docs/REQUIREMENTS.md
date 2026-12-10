# Requisiti — FinancialDataAnalyzer

*Versione 2 — approvata la bozza 1 (fase di Analisi) e aggiornata con le decisioni prese durante l'implementazione (§9).*

## 1. Contesto e obiettivo

FinancialDataAnalyzer è un'applicazione Console in C# (.NET 10) che simula il lavoro di un piccolo motore di analisi quantitativa. Il programma dispone di un insieme di serie storiche giornaliere di prezzi, una per ciascun titolo azionario fittizio, memorizzate in file CSV. Le carica dal disco, calcola su ciascuna serie un gruppo di indicatori finanziari e mostra una classifica dei titoli con statistiche riassuntive.

Il dominio finanziario è solo il pretesto. Lo scopo didattico è affrontare in modo concreto i problemi della programmazione concorrente, asincrona e parallela. Il caricamento dei file è un'operazione di I/O lenta e va quindi resa asincrona. Il calcolo degli indicatori è invece CPU-bound e si presta alla parallelizzazione. Il passaggio dei dati dal caricamento al calcolo è un tipico problema produttori-consumatori, e l'accesso al disco e alle statistiche condivise richiede sincronizzazione. Il confronto fra la versione sequenziale, quella concorrente e quella parallela permette di misurare quanto rende ciascun approccio e di spiegarne il motivo.

Seguendo l'indicazione della consegna, il progetto resta circoscritto dal punto di vista funzionale, così da lasciare spazio all'approfondimento dei meccanismi di concorrenza.

## 2. Glossario

Una **serie storica** è la sequenza ordinata per data delle quotazioni giornaliere di un titolo. Ogni riga, detta **barra** o *candela*, contiene la data, il prezzo di apertura (*Open*), il massimo (*High*), il minimo (*Low*), il prezzo di chiusura (*Close*) e il volume scambiato. Il **ticker** è il codice identificativo del titolo, per esempio `ALFA` o `BETA`. Un **indicatore** è un valore calcolato a partire dalla serie. La **finestra** di un indicatore è il numero di giorni consecutivi su cui viene calcolato. Il **dataset** è l'insieme dei file CSV presenti nella cartella dei dati.

## 3. Attori

L'unico attore è l'utente che usa il programma da terminale. Il sistema non ha utenti multipli, non usa la rete e non si collega a database.

## 4. Requisiti funzionali

Ogni requisito ha un codice, così da poterlo citare nei prompt, nei commit e nella discussione orale. La priorità indica se il requisito fa parte dell'**MVP** (prima versione funzionante), dell'**Estensione** o dell'**Ottimizzazione**.

### 4.1 Menu e interazione

**RF-01 — Menu principale (MVP).** All'avvio il programma mostra un menu testuale numerato con queste voci: genera dataset, configura parametri, analisi con pipeline concorrente, analisi sequenziale, analisi parallela, confronto prestazioni (benchmark), mostra ultimi risultati, esporta risultati, autoverifica degli indicatori, esperimento sulla race condition, esci. Una scelta non valida produce un messaggio d'errore e ripropone il menu, senza far terminare il programma.

**RF-02 — Configurazione dei parametri (MVP per i parametri base, Estensione per gli altri).** L'utente può visualizzare e modificare i parametri di esecuzione. Ogni valore inserito viene validato: deve essere un numero, deve stare nell'intervallo ammesso e non deve rendere incoerente la configurazione. Se il valore non è valido, il parametro mantiene il valore precedente e l'utente viene avvisato. I parametri previsti sono riportati nella tabella seguente.

| Parametro | Significato | Default | Intervallo |
|---|---|---|---|
| Numero di titoli | Quanti file CSV generare | 200 | 1 – 5000 |
| Giorni per titolo | Lunghezza di ogni serie | 2520 (≈10 anni di borsa) | 50 – 20000 |
| File malformati | File difettosi aggiunti al dataset (RF-04) | 0 | 0 – 50 |
| Seme casuale | Rende ripetibile la generazione del dataset | 42 | intero ≥ 0 |
| Cartella dati | Dove leggere e scrivere i CSV | `data` | percorso valido |
| Lettori concorrenti | Massimo numero di file letti insieme (`SemaphoreSlim`) | 4 | 1 – 64 |
| Consumatori | Numero di worker che calcolano gli indicatori | numero di core logici | 1 – 64 |
| Capacità del buffer | Dimensione dei canali limitati | 16 | 1 – 1024 |
| Timeout per file | Tempo massimo per caricare un singolo file | 5000 ms | 100 – 60000 ms |
| Latenza I/O simulata | Attesa aggiunta alla lettura di ogni file, per simulare uno storage lento | 0 ms | 0 – 5000 ms |
| Grado di parallelismo | `MaxDegreeOfParallelism` per la modalità parallela | numero di core logici | 1 – 64 |
| SMA breve / SMA lunga | Periodi delle medie mobili (la breve deve essere minore della lunga) | 20 / 50 | 2 – 250 / 3 – 500 |
| EMA, RSI | Periodi degli indicatori | 20, 14 | 2 – 250 |
| Finestra volatilità | Giorni su cui si calcola la volatilità | 252 | 2 – 5000 |
| Simulazioni Monte Carlo, orizzonte VaR | Parametri del Value at Risk | 5000, 21 giorni | 100 – 100000, 1 – 252 |
| Ripetizioni del benchmark | Misure mediate per ogni modalità | 3 | 1 – 20 |

### 4.2 Dataset

**RF-03 — Generazione del dataset simulato (MVP).** Il programma genera un file CSV per ciascun titolo nella cartella dati, con un'intestazione e una riga per giorno. I prezzi seguono un modello di moto browniano geometrico: a ogni giorno il prezzo varia di una percentuale casuale con media e volatilità proprie del titolo. In questo modo le serie sono realistiche, non negative e diverse fra loro. Con lo stesso seme la generazione produce sempre gli stessi file, così i benchmark sono ripetibili. Durante la generazione viene mostrato l'avanzamento, ed è possibile interromperla.

**RF-04 — File malformati (Estensione).** Su richiesta, la generazione può inserire nel dataset alcuni file volutamente difettosi: righe con campi mancanti, numeri non validi, date fuori ordine o file vuoti. Servono a verificare che la gestione degli errori funzioni.

**RF-05 — Caricamento asincrono (MVP).** L'analisi elenca i file `.csv` della cartella dati e li carica in modo asincrono. Il numero di file letti nello stesso momento non supera mai il parametro "lettori concorrenti". Ogni file viene letto e convertito in una serie storica validata: almeno due righe, valori numerici positivi, date strettamente crescenti e High ≥ max(Open, Close) ≥ min(Open, Close) ≥ Low.

**RF-06 — Timeout e scarto dei file non validi (MVP).** Se il caricamento di un file supera il timeout, o se il file non supera la validazione, quel file viene scartato. L'errore viene registrato con il nome del file e il motivo, e l'elaborazione degli altri file prosegue. Un singolo file difettoso non deve mai interrompere l'intera analisi.

### 4.3 Elaborazione

**RF-07 — Calcolo degli indicatori (MVP per SMA, rendimento e volatilità; Estensione per gli altri).** Per ogni serie valida il programma calcola questi indicatori:

| Indicatore | Definizione sintetica |
|---|---|
| Rendimento totale | (ultima chiusura − prima chiusura) / prima chiusura |
| SMA(n) | Media aritmetica delle ultime *n* chiusure, calcolata su tutta la serie con finestra scorrevole |
| EMA(n) | Media mobile esponenziale con fattore α = 2 / (n + 1) |
| RSI(n) | Relative Strength Index secondo Wilder, compreso tra 0 e 100 |
| Volatilità annualizzata | Deviazione standard dei rendimenti logaritmici giornalieri moltiplicata per √252 |
| Massimo drawdown | Massima perdita percentuale da un picco al minimo successivo |
| Segnale di incrocio | Ultimo incrocio tra SMA breve e SMA lunga (rialzista o ribassista) |
| VaR 95% Monte Carlo | Perdita sull'orizzonte scelto superata solo nel 5% di molte simulazioni ottenute ripescando a caso i rendimenti storici; è l'indicatore più pesante per la CPU |

**RF-08 — Analisi in modalità pipeline concorrente (MVP).** La voce "avvia analisi" elabora l'intero dataset con una pipeline produttori-consumatori. I produttori caricano i file in modo asincrono e mettono le serie in un buffer di capacità limitata. Più consumatori prelevano le serie dal buffer e calcolano gli indicatori. Un aggregatore raccoglie i risultati. Durante l'elaborazione la console mostra in tempo reale l'avanzamento: file letti, file in attesa nel buffer, serie elaborate, errori e tempo trascorso.

**RF-09 — Confronto delle prestazioni (Estensione).** La voce "benchmark" esegue la stessa analisi sullo stesso dataset in tre modalità. La modalità sequenziale usa un solo thread, senza alcuna concorrenza. La modalità concorrente è la pipeline asincrona con canale. La modalità parallela calcola gli indicatori con `Parallel.ForEach` su serie già caricate in memoria. Per ciascuna modalità misura il tempo di caricamento, il tempo di calcolo e il tempo totale, ripetendo la misura più volte dopo un giro di riscaldamento. Mostra poi una tabella con i tempi medi, lo *speedup* rispetto alla versione sequenziale e l'efficienza, cioè lo speedup diviso per il numero di core. Infine verifica che le tre modalità producano esattamente gli stessi indicatori: se i risultati differiscono, il benchmark lo segnala come errore.

**RF-10 — Variazione del grado di parallelismo (Ottimizzazione).** Il benchmark può ripetere la modalità parallela con grado di parallelismo crescente (1, 2, 4, 8, … fino al numero di core). Così si osserva come cresce lo speedup e dove smette di crescere.

### 4.4 Controllo e risultati

**RF-11 — Interruzione (MVP).** Durante la generazione, l'analisi o il benchmark l'utente può premere `Esc` o `Q` per interrompere l'operazione. L'interruzione è cooperativa: tutti i task si fermano in modo ordinato entro breve tempo, senza lasciare thread appesi né file aperti. Il programma torna al menu e mostra i risultati parziali ottenuti fino a quel momento, chiaramente indicati come parziali.

**RF-12 — Schermata finale dei risultati (MVP).** Al termine di ogni analisi viene mostrata una schermata riassuntiva. Contiene il numero di file trovati, caricati, scartati per errore e scartati per timeout, i tempi delle fasi, la classifica dei 10 titoli migliori e dei 10 peggiori per rendimento, i titoli più e meno volatili, il drawdown massimo osservato e l'elenco degli errori con file e motivo.

**RF-13 — Ultimi risultati (Estensione).** La voce "mostra ultimi risultati" ripropone la schermata dell'ultima analisi o dell'ultimo benchmark completati nella sessione corrente.

**RF-14 — Esportazione (Estensione, facoltativa).** I risultati possono essere salvati in un file CSV nella cartella `results/`, con la scrittura del file eseguita in modo asincrono.

## 5. Requisiti non funzionali

**RNF-01 — Piattaforma.** Il programma è scritto in C# per .NET 10 ed è un'applicazione Console avviabile con `dotnet run` su Windows (piattaforma di sviluppo) e, senza modifiche, su Linux e macOS. Non usa librerie esterne: soltanto la libreria standard di .NET (`System.Threading.Channels`, `System.Threading.Tasks`, `System.Diagnostics`).

**RNF-02 — Correttezza in concorrenza.** I risultati dell'analisi non dipendono dal numero di thread, dall'ordine di esecuzione dei task né dalla modalità scelta. A parità di dataset, le tre modalità devono produrre indicatori identici (RF-09). Non devono esistere race condition sui contatori, sulle collezioni condivise o sull'output della console.

**RNF-03 — Assenza di deadlock e di starvation.** Nessuna combinazione di parametri validi deve portare il programma a bloccarsi. Ciò vale in particolare per un buffer di capacità 1, per un solo lettore o un solo consumatore, per più consumatori che file e per l'interruzione in qualsiasi istante. Ogni file inserito nel buffer deve prima o poi essere elaborato, e nessun consumatore deve restare in attesa all'infinito dopo la fine dei dati. Le strategie adottate sono descritte in `ARCHITECTURE.md`, §6.

**RNF-04 — Reattività.** Il menu e l'aggiornamento dell'avanzamento restano reattivi durante l'elaborazione. Il thread principale non viene mai bloccato da attese sincrone. Dopo la pressione di `Esc` le operazioni si fermano entro circa un secondo.

**RNF-05 — Robustezza.** Nessuna eccezione non gestita fa terminare il programma. Le eccezioni dei task vengono raccolte e mostrate. Gli input non validi dell'utente e i file difettosi vengono gestiti con messaggi chiari.

**RNF-06 — Uso limitato della memoria.** Nella modalità pipeline, il numero di serie presenti in memoria in attesa di elaborazione è limitato dalla capacità del buffer (backpressure). I lettori si fermano quando i consumatori sono più lenti, quindi la memoria non cresce senza controllo con il numero dei file. Il valore di default (200 titoli × 2520 giorni, circa 500.000 barre) deve essere elaborato senza problemi su un PC scolastico.

**RNF-07 — Misure affidabili.** I tempi vengono misurati con `Stopwatch`, in build `Release`, con un giro di riscaldamento e più ripetizioni. I risultati riportati nella documentazione sono soltanto misure reali, accompagnate da parametri e caratteristiche della macchina (processore, numero di core, RAM, sistema operativo).

**RNF-08 — Qualità e comprensibilità del codice.** Il codice è organizzato in classi piccole con una sola responsabilità (principi SOLID), con nomi chiari e commenti sui punti di sincronizzazione. Ogni componente deve poter essere spiegato dallo studente durante la discussione orale, che vale 40 punti su 100.

**RNF-09 — Testabilità (Estensione).** Il calcolo degli indicatori è separato dall'I/O e dalla concorrenza. Le funzioni di calcolo sono pure: ricevono una serie e restituiscono un risultato, senza effetti collaterali. Possono quindi essere verificate con test automatici su serie piccole costruite a mano, di cui si conosce il risultato esatto.

**RNF-10 — Tracciabilità del processo di sviluppo.** Ogni prompt significativo è salvato in `prompts/`. Ogni fase si chiude con un commit Git autorizzato dallo studente, e `docs/AI_USAGE.md` registra quali parti sono state proposte dall'AI e quali decisioni sono state prese dallo studente.

## 6. Copertura delle aree richieste dalla consegna

La consegna chiede almeno tre aree. Il progetto le copre tutte e cinque, come riassunto nella tabella seguente.

| Area | Dove viene affrontata | Requisiti |
|---|---|---|
| A. Programmazione concorrente | Lettori e consumatori come `Task` indipendenti; statistiche condivise aggiornate con `Interlocked` e `ConcurrentDictionary`; console condivisa protetta da un lock | RF-08, RNF-02 |
| B. Programmazione asincrona | Lettura asincrona dei file, `Task.WhenAll` per attendere lettori e consumatori, timeout con `CancellationTokenSource.CancelAfter`, raccolta delle eccezioni asincrone | RF-05, RF-06, RF-11 |
| C. Produttori e consumatori | `Channel<SeriesData>` limitato tra lettori e consumatori e `Channel<AnalysisResult>` verso l'aggregatore, con backpressure | RF-08, RNF-06 |
| D. Sincronizzazione e risorse limitate | `SemaphoreSlim` sul numero di file aperti contemporaneamente; mutua esclusione sulla console; analisi e prevenzione dei deadlock | RF-05, RNF-03 |
| E. Programmazione parallela | `Parallel.ForEach` con `MaxDegreeOfParallelism`, confronto sequenziale / concorrente / parallelo, analisi di speedup ed efficienza | RF-09, RF-10 |

## 7. Fuori dall'ambito

Non fanno parte del progetto i dati reali di borsa scaricati da Internet, i prezzi intraday o in tempo reale, l'interfaccia grafica, il database, il trading o le simulazioni di portafoglio. Restano esclusi anche indicatori diversi da quelli elencati in RF-07. Potranno essere aggiunti solo come estensione concordata con il docente.

## 8. Criteri di accettazione dell'MVP

L'MVP si considera completato quando valgono tutte queste condizioni. Il progetto compila senza errori con `dotnet build`. Dal menu si può generare un dataset di default e avviare l'analisi in modalità pipeline. L'analisi elabora tutti i file validi e scarta con un messaggio quelli non validi. Premendo `Esc` durante l'analisi il programma si ferma in modo ordinato e torna al menu. La schermata finale mostra conteggi, tempi e classifica. Infine, ripetendo l'analisi con 1 lettore, 1 consumatore e buffer 1, il programma termina comunque, senza blocchi, e produce gli stessi risultati.

## 9. Decisioni prese sui punti aperti

I punti aperti della bozza 1 sono stati sciolti così (vedi `prompts/02-architecture.md`). Gli indicatori vengono verificati con una voce di menu "Autoverifica", che confronta i risultati con valori calcolati a mano su serie piccole: in questo modo non serve alcuna dipendenza NuGet. La modalità parallela parallelizza soltanto il calcolo, mentre il caricamento resta asincrono con lo stesso semaforo delle altre modalità: così il confronto con la versione sequenziale isola l'effetto del parallelismo sulla CPU. Il segnale di incrocio è stato mantenuto e l'esportazione CSV (RF-14) è stata realizzata. Sono state aggiunte due cose non previste nella bozza. La prima è il VaR Monte Carlo, perché senza un indicatore pesante il calcolo durava pochi millisecondi e lo speedup non era misurabile. La seconda è la latenza I/O simulata, che permette di osservare il vantaggio dell'asincronia anche su un disco locale veloce.
