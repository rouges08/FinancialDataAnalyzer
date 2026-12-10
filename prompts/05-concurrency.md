# Prompt 05 - Estensione: pipeline concorrente produttori-consumatori

> **Nota sulla provenienza.** Dalla fase 2 in poi lo studente ha delegato all'agente il completamento del progetto con un'unica istruzione ("finisci il progetto per fasi e poi spiegamelo"). Questo prompt è stato quindi **redatto dall'agente** come specifica del passo, seguendo il piano di `docs/ARCHITECTURE.md` §10, ed è conservato per documentare cosa è stato chiesto in ogni fase. Le decisioni prese dall'agente sono elencate in fondo e sono da rivedere e confermare dallo studente.

```text
Implementa `PipelineRunner` secondo ARCHITECTURE §4-§6:
- produttore con un task per file, `SemaphoreSlim` sui lettori, timeout per file con token collegato che parte DOPO l'ingresso nel semaforo;
- `Channel<SeriesData>` e `Channel<AnalysisResult>` limitati con `FullMode.Wait`;
- N consumatori avviati con `Task.Run`, aggregatore unico lettore;
- chiusura a catena dei canali nei blocchi `finally`;
- contatori con `Interlocked`, registro errori con `ConcurrentQueue`, avanzamento con `PeriodicTimer`;
- interruzione con Esc/Q tramite `CancellationTokenSource` e risultati parziali.
Rispetta le regole di `CLAUDE.md`: niente `.Result`/`.Wait()`, `Release()` sempre nel `finally`, nessun `await` dentro un `lock`, mai due risorse tenute insieme.
```

---

**Esito:** Implementata la pipeline. Rispetto alla bozza: i canali vengono chiusi con `TryComplete()` senza passare l'eccezione (gli errori sono raccolti dai task, non dal canale); l'ascoltatore della tastiera è avviato dal menu per tutte le operazioni lunghe, non dal solo `PipelineRunner`; un errore imprevisto in un componente annulla tutta l'esecuzione tramite un token collegato (funzione `Guard`).
