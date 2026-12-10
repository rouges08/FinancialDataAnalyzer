# Prompt 04 - MVP: lettura CSV, indicatori e modalità sequenziale

> **Nota sulla provenienza.** Dalla fase 2 in poi lo studente ha delegato all'agente il completamento del progetto con un'unica istruzione ("finisci il progetto per fasi e poi spiegamelo"). Questo prompt è stato quindi **redatto dall'agente** come specifica del passo, seguendo il piano di `docs/ARCHITECTURE.md` §10, ed è conservato per documentare cosa è stato chiesto in ogni fase. Le decisioni prese dall'agente sono elencate in fondo e sono da rivedere e confermare dallo studente.

```text
Implementa la versione SEQUENZIALE di riferimento, senza alcuna concorrenza:
- `CsvSeriesReader` (lettura con `InvariantCulture`, versione sincrona e asincrona);
- `SeriesValidator` con le regole di RF-05;
- `SeriesLoader` che trasforma ogni errore atteso in un `LoadOutcome` di errore (RF-06);
- gli indicatori come classi che implementano `IIndicator`, tutte funzioni pure;
- `SeriesAnalyzer`, `SequentialRunner` e la schermata finale `ResultPrinter`.
Aggiungi una voce "Autoverifica" che controlla gli indicatori su serie costruite a mano con risultato noto.
```

---

**Esito:** Implementati lettore, validatore, sette indicatori + VaR Monte Carlo, modalità sequenziale e autoverifica con 19 controlli. Punto da saper spiegare: i numeri si leggono con `CultureInfo.InvariantCulture` perché con la cultura italiana il separatore decimale è la virgola.
