# Prompt 08 - Ottimizzazione e misure

> **Nota sulla provenienza.** Dalla fase 2 in poi lo studente ha delegato all'agente il completamento del progetto con un'unica istruzione ("finisci il progetto per fasi e poi spiegamelo"). Questo prompt è stato quindi **redatto dall'agente** come specifica del passo, seguendo il piano di `docs/ARCHITECTURE.md` §10, ed è conservato per documentare cosa è stato chiesto in ogni fase. Le decisioni prese dall'agente sono elencate in fondo e sono da rivedere e confermare dallo studente.

```text
Esegui il benchmark in build Release con i parametri predefiniti e poi variando:
grado di parallelismo, capacità del buffer, numero di lettori, latenza I/O simulata.
Riporta in `docs/EXPERIMENTS.md` SOLO misure realmente ottenute, con parametri e macchina, e commentale
(legge di Amdahl, I/O-bound contro CPU-bound, backpressure). Non inventare numeri.
```

---

**Esito:** misure reali ottenute sul PC dello studente con `tools/finish.ps1` (benchmark con parametri predefiniti e con latenza simulata di 20 ms, prove di robustezza, esperimento sulla race condition), riportate e commentate in `docs/EXPERIMENTS.md`. Restano da misurare la variazione del numero di lettori e della capacità del buffer.
