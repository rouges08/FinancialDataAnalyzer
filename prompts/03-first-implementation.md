# Prompt 03 - MVP: modelli, configurazione e dataset

> **Nota sulla provenienza.** Dalla fase 2 in poi lo studente ha delegato all'agente il completamento del progetto con un'unica istruzione ("finisci il progetto per fasi e poi spiegamelo"). Questo prompt è stato quindi **redatto dall'agente** come specifica del passo, seguendo il piano di `docs/ARCHITECTURE.md` §10, ed è conservato per documentare cosa è stato chiesto in ogni fase. Le decisioni prese dall'agente sono elencate in fondo e sono da rivedere e confermare dallo studente.

```text
Implementa soltanto:
- i modelli in `Models/` (`PriceBar`, `SeriesData`, `IndicatorSet`, risultati, `AppSettings` con copia immutabile `AppSettingsSnapshot`);
- `DatasetGenerator` con moto browniano geometrico, seme ripetibile e file malformati opzionali;
- `SafeConsole` thread-safe e lo scheletro del menu con le voci "Genera dataset" e "Configura parametri".
Ogni parametro inserito deve essere validato. Non implementare ancora lettura, analisi o concorrenza.
Al termine compila con `dotnet build` e mostra i file creati.
```

---

**Esito:** Creati i modelli, il generatore e il menu. Scelta tecnica da saper spiegare: i semi casuali NON usano `HashCode.Combine` né `string.GetHashCode`, che in .NET cambiano a ogni avvio; si usa una formula fissa (generatore) e un hash FNV-1a (`StableHash`).
