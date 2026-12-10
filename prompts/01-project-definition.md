# Prompt 01 - Definizione del progetto

Voglio sviluppare un'applicazione Console in C# con .NET 10.

Il progetto si chiama **FinancialDataAnalyzer** ed è basato sulla proposta n. 4 della consegna del docente ("Financial Data Analyzer").

L'obiettivo è realizzare un'applicazione che elabori grandi quantità di dati finanziari simulati, salvati su file CSV: serie storiche giornaliere di prezzi (apertura, massimo, minimo, chiusura, volume) di molti titoli azionari fittizi.

Il sistema deve gestire:
- La generazione di un dataset simulato di serie storiche, salvato su file CSV, con numero di titoli e numero di giorni configurabili.
- Il caricamento asincrono dei file, con un limite al numero di file letti contemporaneamente e con timeout.
- Un'elaborazione concorrente a pipeline (produttori che leggono i file, consumatori che calcolano gli indicatori) con buffer limitati.
- Il calcolo parallelo di indicatori finanziari (media mobile semplice ed esponenziale, RSI, volatilità, rendimento, massimo drawdown).
- Il confronto tra elaborazione sequenziale, concorrente e parallela, con misura dei tempi.
- Un menu testuale con configurazione dei parametri, possibilità di interrompere l'elaborazione e schermata finale dei risultati e degli errori.

Vincoli: C#, .NET 10, applicazione Console, nessuna dipendenza esterna, versionamento con Git e GitHub. Devono essere coperte almeno tre aree tra concorrenza con Task, async/await, produttori-consumatori, sincronizzazione con SemaphoreSlim e programmazione parallela.

Prima di scrivere codice:
1. Analizza il problema.
2. Individua i requisiti funzionali.
3. Individua i requisiti non funzionali.
4. Proponi un'architettura (classi e responsabilità, uso di `Channel<T>`, `SemaphoreSlim`, `CancellationToken`).
5. Individua le problematiche di concorrenza (race condition, deadlock, starvation) e come prevenirle.

Per ora non scrivere codice. Scrivi le bozze di `docs/REQUIREMENTS.md` e `docs/ARCHITECTURE.md`: voglio prima discutere e approvare la soluzione.

---

**Esito (nota dello studente):** l'agente ha creato la struttura del repository, `CLAUDE.md` e le bozze di `docs/REQUIREMENTS.md` e `docs/ARCHITECTURE.md`. Nessuna logica applicativa scritta. Bozze approvate dallo studente e registrate nel primo commit.
