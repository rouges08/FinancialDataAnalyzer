# Prompt 06 - Estensione: modalità parallela e benchmark

> **Nota sulla provenienza.** Dalla fase 2 in poi lo studente ha delegato all'agente il completamento del progetto con un'unica istruzione ("finisci il progetto per fasi e poi spiegamelo"). Questo prompt è stato quindi **redatto dall'agente** come specifica del passo, seguendo il piano di `docs/ARCHITECTURE.md` §10, ed è conservato per documentare cosa è stato chiesto in ogni fase. Le decisioni prese dall'agente sono elencate in fondo e sono da rivedere e confermare dallo studente.

```text
Implementa:
- `ParallelRunner`: caricamento asincrono di tutte le serie, poi `Parallel.ForEach` con `MaxDegreeOfParallelism`, scrivendo il risultato i nella cella i di un array (nessun lock);
- `BenchmarkRunner`: riscaldamento, ripetizioni, tempi medi di caricamento/calcolo/totale, speedup ed efficienza, scalabilità per grado 1, 2, 4, ... core;
- `ResultComparer`: confronto ESATTO dei risultati delle tre modalità;
- l'esportazione CSV dei risultati e la voce di menu "Esperimento race condition" (`count++` contro `lock` contro `Interlocked`).
```

---

**Esito:** Implementati. Il confronto esatto è possibile perché ogni serie è sempre calcolata per intero da un solo thread con le stesse funzioni e il VaR usa un seme derivato dal ticker, non dall'ordine di esecuzione.
