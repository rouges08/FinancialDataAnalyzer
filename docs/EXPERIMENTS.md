# Esperimenti e misure

Questo documento raccoglie le misure delle prestazioni. Come stabilito in `CLAUDE.md` e in RNF-07, qui compaiono **solo valori realmente misurati** eseguendo il programma. Tutte le misure provengono dall'esecuzione dello script `tools/finish.ps1` del 10/12/2026 sul PC dello studente, il cui output completo è stato salvato in `tools/last-run.log` (non versionato).

## Procedura

Le misure si fanno in build Release, perché in Debug il compilatore non ottimizza:

```
dotnet run --project src/FinancialDataAnalyzer -c Release
```

Dal menu si genera il dataset (voce 1) e si avvia il benchmark (voce 6). Per ogni modalità il benchmark esegue un giro di riscaldamento non misurato e poi 3 ripetizioni, di cui riporta la media. Lo script `tools/finish.ps1` ripete automaticamente tutte le prove di questo documento.

## Macchina

Microsoft Windows 10.0.28000, X64, 24 core logici, .NET 10.0.9, build Release.

## Esperimento 1 — Confronto tra le tre modalità (parametri predefiniti)

Parametri: 200 titoli × 2520 giorni (504.000 barre), 4 lettori, 24 consumatori, buffer 16, latenza simulata 0 ms, 5000 simulazioni Monte Carlo, 3 ripetizioni.

| Modalità | Grado | Caricamento ms | Calcolo ms | Totale ms | Speedup totale | Speedup calcolo | Efficienza |
|---|---|---|---|---|---|---|---|
| Sequenziale | 1 | 250,2 | 197,7 | 447,9 | 1,00x | 1,00x | 100% |
| Pipeline concorrente | 24 | 120,3 | – | 121,2 | 3,69x | – | 15% |
| Parallela | 24 | 104,7 | 24,2 | 128,9 | 3,47x | 8,18x | 34% |

Esito della verifica di correttezza: **OK**, risultati identici su 200 titoli.

**Commento.** Con i dati su disco locale entrambe le modalità concorrenti sono circa 3,5-3,7 volte più veloci della sequenziale. Il tempo totale è ormai dominato dal caricamento (circa 100-120 ms), che ha un limite suo: l'apertura e la lettura dei file e il parsing delle righe CSV. Nella pipeline il calcolo è completamente "nascosto" dentro il caricamento. Il tempo totale (121,2 ms) è praticamente uguale all'istante in cui finisce la lettura (120,3 ms): mentre i lettori leggono, i consumatori calcolano già le serie arrivate. Questo è il vantaggio della pipeline rispetto alla modalità parallela, che fa prima tutto il caricamento e solo dopo tutto il calcolo. L'efficienza della pipeline è bassa (15%) perché 24 consumatori sono molti più di quanti ne servano: il collo di bottiglia sono i lettori, non il calcolo.

## Esperimento 2 — Scalabilità del calcolo parallelo

| Grado | Calcolo ms | Speedup rispetto al grado 1 |
|---|---|---|
| 1 | 168,3 | 1,00x |
| 2 | 85,2 | 1,98x |
| 4 | 43,8 | 3,84x |
| 8 | 24,3 | 6,93x |
| 16 | 21,9 | 7,68x |
| 24 | 21,7 | 7,76x |

Lo speedup qui è calcolato rispetto alla stessa modalità parallela con grado 1, che è il riferimento più corretto. La tabella del programma lo calcola invece rispetto alla sequenziale, i cui tempi di calcolo risultano un po' più alti (197,7 ms invece di 168,3 ms), e per questo mostra efficienze superiori al 100% con gradi bassi. La differenza dipende dal fatto che nella modalità sequenziale lettura e calcolo si alternano a ogni file: la CPU passa continuamente dal codice di I/O a quello di calcolo, e cache e predizione dei salti funzionano peggio rispetto a un ciclo di solo calcolo.

**Commento.** Fino a 4 thread lo speedup è quasi lineare (1,98x con 2, 3,84x con 4). Con 8 cresce ancora (6,93x), poi si ferma intorno a 7,7x, anche se la macchina ha 24 core logici. Le cause probabili sono tre. Prima: i core logici non sono core fisici, perché con l'hyper-threading due thread condividono le stesse unità di calcolo, e molti processori recenti hanno anche core "efficienti" più lenti. Seconda: con 200 serie e circa 0,8 ms di lavoro ciascuna, ogni thread riceve pochi elementi, e il costo fisso di avvio e coordinamento di `Parallel.ForEach` diventa una parte significativa di soli 20 ms. Terza: si applica la legge di Amdahl, perché le parti sequenziali (avvio del ciclo, raccolta dei risultati) non si riducono aggiungendo thread. Oltre il grado 8 aggiungere thread non conviene più.

## Esperimento 3 — Effetto dell'asincronia con storage lento

Parametri come nell'esperimento 1, con latenza I/O simulata di 20 ms per file.

| Modalità | Grado | Caricamento ms | Calcolo ms | Totale ms | Speedup totale |
|---|---|---|---|---|---|
| Sequenziale | 1 | 6046,2 | 454,7 | 6501,2 | 1,00x |
| Pipeline concorrente (4 lettori) | 24 | 1566,2 | – | 1568,0 | 4,15x |
| Parallela (4 lettori) | 24 | 1576,0 | 33,6 | 1609,7 | 4,04x |

**Commento.** Lo speedup totale (circa 4x) coincide con il numero di lettori concorrenti (4). Il tempo è dominato dalle attese, e il `SemaphoreSlim` permette a 4 attese di sovrapporsi. Le attese non occupano la CPU: con `await Task.Delay` il thread torna al pool mentre aspetta. È la differenza fra concorrenza, cioè sovrapporre attese, e parallelismo, cioè eseguire calcoli contemporaneamente.

Un dettaglio interessante: 200 file × 20 ms dovrebbero dare 4 secondi, ma la modalità sequenziale impiega circa 6 secondi di caricamento, cioè circa 30 ms per file. Il motivo è che su Windows il timer di sistema ha una risoluzione predefinita di circa 15,6 ms, quindi un'attesa di 20 ms viene arrotondata a due "scatti" di timer, circa 31 ms. Infatti la pipeline impiega 1566 ms ≈ 200 / 4 × 31 ms.

Anche il calcolo sequenziale con latenza risulta più lento (454,7 ms contro 197,7 ms senza latenza). Una spiegazione plausibile, non verificata con misure dedicate, è che durante le pause `Thread.Sleep` la CPU riduca la frequenza per risparmiare energia, e che al risveglio il calcolo parta a frequenza più bassa e con le cache "fredde".

La variazione del numero di lettori (1, 4, 16) non è ancora stata misurata: si ottiene cambiando il parametro 6 e ripetendo il benchmark.

## Esperimento 4 — Configurazione minima e backpressure

Analisi a pipeline con 1 lettore, 1 consumatore e buffer di capacità 1, su 207 file (200 validi + 7 malformati).

| Configurazione | Totale ms | Esito |
|---|---|---|
| 4 lettori, 24 consumatori, buffer 16 | 381,2 | 200 elaborati, 7 scartati |
| 1 lettore, 1 consumatore, buffer 1 | 1038,3 | 200 elaborati, 7 scartati, nessun blocco |

**Commento.** La configurazione minima è il caso più a rischio di blocchi, perché ogni stadio deve aspettare l'altro a ogni elemento. Termina comunque correttamente e con gli stessi risultati, come richiesto dai criteri di accettazione dell'MVP. È più lenta perché non c'è alcuna sovrapposizione: il lettore si ferma finché l'unico consumatore non libera l'unico posto del buffer. La riga di avanzamento ha mostrato "in coda 0" per tutta l'esecuzione, perché il consumatore svuota il buffer appena il lettore lo riempie. Le capacità intermedie (16, 256) non sono ancora state confrontate in modo sistematico.

## Esperimento 5 — Race condition sui contatori

Voce 10 del menu: 24 task × 2.000.000 incrementi = 48.000.000 attesi.

| Versione | Totale | Persi | Tempo ms |
|---|---|---|---|
| `count++` | 5.524.527 | 42.475.473 | 10 |
| `lock` | 48.000.000 | 0 | 2165 |
| `Interlocked.Increment` | 48.000.000 | 0 | 565 |

**Commento.** Con `count++` si perde l'88% degli incrementi. L'operazione si scompone in lettura, somma e scrittura, e i thread si sovrascrivono a vicenda. Il compilatore può anche tenere il contatore in un registro e scriverlo in memoria raramente, il che spiega sia la perdita enorme sia il tempo bassissimo. `lock` è corretto ma 4 volte più lento di `Interlocked`, perché i thread si mettono in fila per entrare nella sezione critica. `Interlocked.Increment` usa un'istruzione atomica della CPU ed è corretto e più veloce: per questo è la scelta usata in `PipelineStats`.

## Esperimento 6 — Robustezza

Con "File malformati" a 7 l'analisi ha scartato esattamente i 7 file difettosi, ciascuno con il motivo corretto, e ha elaborato gli altri 200:

| File | Tipo | Motivo |
|---|---|---|
| ZBAD01_vuoto.csv | Format | file vuoto |
| ZBAD02_solo_intestazione.csv | Validation | servono almeno 2 righe di dati, trovate 0 |
| ZBAD03_campo_mancante.csv | Format | riga 3: attesi 6 campi, trovati 5 |
| ZBAD04_numero_non_valido.csv | Format | riga 3: High non valido 'abc' |
| ZBAD05_date_disordinate.csv | Validation | riga 3: date non strettamente crescenti |
| ZBAD06_prezzo_negativo.csv | Validation | riga 3: prezzi non positivi o non finiti |
| ZBAD07_high_minore_low.csv | Validation | riga 3: High/Low incoerenti con Open/Close |

Con timeout 100 ms e latenza simulata 200 ms tutti i 207 file sono stati scartati per timeout, in 5596 ms totali, e il programma è tornato al menu senza blocchi. Il tempo conferma una scelta di progetto: il timeout parte *dopo* l'ingresso nel semaforo. Con 4 lettori e circa 100 ms a file servono 207 / 4 × ~108 ms ≈ 5,6 s. Se il timeout contasse anche l'attesa in coda, il tempo sarebbe molto più breve, ma per la ragione sbagliata: i file verrebbero scartati prima ancora di essere aperti.
