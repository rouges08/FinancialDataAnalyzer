# Prompt 02 - Approvazione dell'architettura e decisioni aperte

> **Nota sulla provenienza.** Dalla fase 2 in poi lo studente ha delegato all'agente il completamento del progetto con un'unica istruzione ("finisci il progetto per fasi e poi spiegamelo"). Questo prompt è stato quindi **redatto dall'agente** come specifica del passo, seguendo il piano di `docs/ARCHITECTURE.md` §10, ed è conservato per documentare cosa è stato chiesto in ogni fase. Le decisioni prese dall'agente sono elencate in fondo e sono da rivedere e confermare dallo studente.

```text
Leggi `docs/REQUIREMENTS.md` e `docs/ARCHITECTURE.md` (bozza 1, approvata).
Prima di scrivere codice sciogli i punti aperti (REQUIREMENTS §9, ARCHITECTURE §11) scegliendo
l'opzione più semplice da spiegare all'orale e coerente con il vincolo "nessuna dipendenza esterna".
Aggiorna i due documenti con le decisioni prese. Non scrivere ancora codice applicativo.
```

---

**Esito:** Decisioni registrate: autoverifica da menu al posto di un progetto xUnit (nessuna dipendenza NuGet); un task per file limitato da `SemaphoreSlim` (mostra meglio semaforo e `Task.WhenAll`); modalità parallela solo sul calcolo; segnale di incrocio mantenuto; esportazione CSV inclusa; `double` per i prezzi; cartelle aggiuntive `Runners/` e `UI/`. Aggiunto un indicatore Monte Carlo (VaR 95%) per avere un carico CPU sufficiente a rendere misurabile il parallelismo, e una "latenza I/O simulata" configurabile per studiare l'effetto dell'asincronia.
