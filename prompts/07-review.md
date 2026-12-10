# Prompt 07 - Analisi critica del codice

> **Nota sulla provenienza.** Dalla fase 2 in poi lo studente ha delegato all'agente il completamento del progetto con un'unica istruzione ("finisci il progetto per fasi e poi spiegamelo"). Questo prompt è stato quindi **redatto dall'agente** come specifica del passo, seguendo il piano di `docs/ARCHITECTURE.md` §10, ed è conservato per documentare cosa è stato chiesto in ogni fase. Le decisioni prese dall'agente sono elencate in fondo e sono da rivedere e confermare dallo studente.

```text
Rivedi tutto il codice come farebbe un revisore, senza modificarlo subito.
Cerca: race condition, possibili deadlock o attese infinite, `SemaphoreSlim` non rilasciati, canali non chiusi,
eccezioni perse, uso di `Random` condiviso fra thread, blocchi sincroni su codice asincrono, input non validati.
Riporta prima i problemi più importanti con file e motivazione, poi correggi.
```

---

**Esito:** Esito della revisione documentato in `docs/ARCHITECTURE.md` §12 (verifica punto per punto delle regole di concorrenza). Problemi trovati e corretti in fase di stesura: seme del generatore inizialmente basato su `HashCode.Combine` (non ripetibile tra avvii), sostituito; conteggio "in coda" ricavato direttamente da `Channel.Reader.Count` invece che da un contatore separato che poteva diventare temporaneamente negativo.
