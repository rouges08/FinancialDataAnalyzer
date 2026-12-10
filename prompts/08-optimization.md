# Prompt 08 - Ottimizzazione e misure

> **Nota sulla provenienza.** Dalla fase 2 in poi lo studente ha delegato all'agente il completamento del progetto con un'unica istruzione ("finisci il progetto per fasi e poi spiegamelo"). Questo prompt è stato quindi **redatto dall'agente** come specifica del passo, seguendo il piano di `docs/ARCHITECTURE.md` §10, ed è conservato per documentare cosa è stato chiesto in ogni fase. Le decisioni prese dall'agente sono elencate in fondo e sono da rivedere e confermare dallo studente.

```text
Esegui il benchmark in build Release con i parametri predefiniti e poi variando:
grado di parallelismo, capacità del buffer, numero di lettori, latenza I/O simulata.
Riporta in `docs/EXPERIMENTS.md` SOLO misure realmente ottenute, con parametri e macchina, e commentale
(legge di Amdahl, I/O-bound contro CPU-bound, backpressure). Non inventare numeri.
```

---

**Esito:** `docs/EXPERIMENTS.md` contiene la procedura e le tabelle da compilare con le misure reali ottenute sul PC dello studente (l'agente non dispone di .NET nel proprio ambiente e non ha inventato valori).
