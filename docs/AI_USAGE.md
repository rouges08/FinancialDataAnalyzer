# Utilizzo dell'AI

Questo file registra, fase per fase, come è stato usato l'agente AI (Claude), quali prompt sono stati dati (salvati in `prompts/`), che cosa ha prodotto l'agente e quali decisioni sono state prese dallo studente.

## Fase 1-2 — Analisi e Architettura

**Prompt:** `prompts/01-project-definition.md`.

**Prodotto dall'agente:** struttura del repository, `CLAUDE.md` con i vincoli del docente e le regole di concorrenza, bozza di `docs/REQUIREMENTS.md` e `docs/ARCHITECTURE.md`. Nessun codice applicativo.

**Decisioni dello studente:** scelta della proposta n. 4 (Financial Data Analyzer); repository GitHub privato sul proprio account; approvazione delle bozze 1 di requisiti e architettura, con i punti aperti (REQUIREMENTS §9, ARCHITECTURE §11) da sciogliere all'inizio dell'MVP.

## Fasi 3-7 — MVP, estensione, parallelismo, revisione, documentazione

**Come è stato usato l'agente:** dopo l'approvazione dell'architettura lo studente ha delegato all'agente il completamento dell'intero progetto con un'unica istruzione, chiedendo poi una spiegazione completa del codice per prepararsi alla discussione. I prompt `02`–`09` in `prompts/` sono stati **redatti dall'agente** come specifica di ciascun passo e lo dichiarano esplicitamente. Non sono prompt scritti dallo studente.

**Prodotto dall'agente:** tutto il codice in `src/`, l'autoverifica, l'esperimento sulla race condition, la versione 2 di requisiti e architettura, il README e la procedura degli esperimenti.

**Limiti dichiarati:** l'agente lavorava in un ambiente senza SDK .NET. Il codice è stato quindi compilato ed eseguito per la prima volta sul PC dello studente, e gli eventuali errori di compilazione corretti sono registrati qui sotto. Le misure di `EXPERIMENTS.md` provengono solo da esecuzioni reali sul PC dello studente.

**Decisioni prese dall'agente, da rivedere dallo studente:** elencate in `prompts/02-architecture.md` e in `docs/REQUIREMENTS.md` §9.

**Compiti dello studente:** compilare ed eseguire, verificare il comportamento con l'autoverifica e gli esperimenti, compilare `EXPERIMENTS.md`, studiare il codice e la spiegazione fornita dall'agente, essere in grado di giustificare ogni scelta.
