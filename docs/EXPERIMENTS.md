# Esperimenti e misure

Questo documento raccoglie le misure delle prestazioni. Come stabilito in `CLAUDE.md` e in RNF-07, qui vanno **solo valori realmente misurati** eseguendo il programma, insieme a parametri e macchina. Le tabelle vuote vanno compilate copiando l'output della voce 6 del menu (benchmark).

## Procedura

Le misure si fanno sempre in build Release, perché in Debug il compilatore non ottimizza e i tempi non sono significativi:

```
dotnet run --project src/FinancialDataAnalyzer -c Release
```

Dal menu si genera prima il dataset (voce 1) con i parametri predefiniti, poi si avvia il benchmark (voce 6). Il programma esegue un giro di riscaldamento non misurato, poi ripete ogni modalità più volte e riporta le medie. Durante le misure conviene chiudere gli altri programmi pesanti, perché sottraggono core e falsano i risultati.

## Macchina

*(copiare la riga "Macchina:" stampata dal benchmark)*

## Esperimento 1 — Confronto tra le tre modalità (parametri predefiniti)

Parametri: 200 titoli × 2520 giorni, 4 lettori, buffer 16, latenza simulata 0 ms, 5000 simulazioni Monte Carlo.

| Modalità | Grado | Caricamento ms | Calcolo ms | Totale ms | Speedup totale | Speedup calcolo | Efficienza |
|---|---|---|---|---|---|---|---|
| Sequenziale | 1 | | | | 1,00x | 1,00x | |
| Pipeline concorrente | | | – | | | – | |
| Parallela | | | | | | | |

Esito della verifica di correttezza: *(OK / FALLITA)*

**Cosa aspettarsi e come commentarlo.** Il calcolo degli indicatori, dominato dal VaR Monte Carlo, è CPU-bound: la modalità parallela dovrebbe ridurre il tempo di calcolo quasi in proporzione ai core *fisici*. Lo speedup resterà comunque inferiore al numero di core logici per vari motivi: overhead di creazione e coordinamento dei task, parte sequenziale non parallelizzabile (legge di Amdahl), contesa sulla memoria, hyper-threading (due core logici condividono un core fisico) e riduzione della frequenza del processore quando tutti i core lavorano. Il caricamento da disco locale, dopo il riscaldamento, legge i file dalla cache del sistema operativo e pesa poco.

## Esperimento 2 — Scalabilità del calcolo parallelo

Copiare la seconda tabella del benchmark (grado 1, 2, 4, 8, … fino ai core logici).

| Grado | Calcolo ms | Speedup calcolo | Efficienza |
|---|---|---|---|
| 1 | | | |
| 2 | | | |
| 4 | | | |
| 8 | | | |
| … | | | |

**Commento.** Bisogna individuare il grado oltre il quale lo speedup smette di crescere e collegarlo al numero di core fisici della macchina. L'efficienza (speedup / grado) di norma cala al crescere del grado.

## Esperimento 3 — Effetto dell'asincronia con storage lento

Si imposta "Latenza I/O simulata" a 20 ms (voce 2 del menu) e si ripete il benchmark. Con 200 file, la modalità sequenziale aspetta 200 × 20 ms = 4 secondi solo di latenza. La pipeline, con 4 lettori concorrenti, sovrappone le attese, e il tempo di latenza dovrebbe scendere a circa un quarto. Si prova poi con 1, 4 e 16 lettori.

| Lettori | Sequenziale ms | Pipeline ms | Parallela ms |
|---|---|---|---|
| 1 | | | |
| 4 | | | |
| 16 | | | |

**Commento.** Questo esperimento mostra la differenza fra concorrenza e parallelismo. Le attese di I/O non occupano la CPU: con `async/await` il thread torna al pool mentre aspetta, quindi anche molte letture "contemporanee" non richiedono molti thread. Il `SemaphoreSlim` stabilisce quante attese possono sovrapporsi.

## Esperimento 4 — Capacità del buffer e backpressure

Con latenza 0 si esegue l'analisi a pipeline (voce 3) con buffer 1, 16 e 256, osservando il valore "in coda" nella riga di avanzamento. Con buffer 1 la pipeline deve comunque terminare senza blocchi (criterio di accettazione dell'MVP), e i risultati devono essere identici.

| Capacità buffer | Totale ms | "In coda" massimo osservato |
|---|---|---|
| 1 | | |
| 16 | | |
| 256 | | |

## Esperimento 5 — Race condition sui contatori

Voce 10 del menu. Va riportato il numero di incrementi persi con `count++` e i tempi delle tre versioni.

| Versione | Totale | Persi | Tempo ms |
|---|---|---|---|
| `count++` | | | |
| `lock` | | | |
| `Interlocked.Increment` | | | |

**Commento.** `count++` non è atomico: si scompone in lettura, somma e scrittura, e due thread possono leggere lo stesso valore, con la perdita di un incremento. `lock` è corretto ma mette i thread in fila. `Interlocked` usa un'istruzione atomica della CPU ed è per questo la scelta usata in `PipelineStats`.

## Esperimento 6 — Robustezza

Si impostano "File malformati" a 7 e si rigenera il dataset. L'analisi deve scartare esattamente i 7 file difettosi, ciascuno con il motivo corretto, ed elaborare tutti gli altri. Poi si imposta "Timeout per file" a 100 ms e "Latenza I/O simulata" a 200 ms: tutti i file devono essere scartati per timeout senza che il programma si blocchi.
