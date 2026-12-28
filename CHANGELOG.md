# Changelog

## [1.2.1]

- Aggiunta verifica dell'integrità SHA-256 prima di applicare gli aggiornamenti automatici in-app.
- Aggiunto workflow CI su `main` (compilazione e test automatici su push e pull request) e aggiornata la pipeline di rilascio su `actions/checkout@v7` con checkout esplicito del tag richiesto.

## [1.2.0]

- Aggiunto controllo automatico di nuove versioni di ElAmigosChecker su GitHub Releases con pulsante di aggiornamento in-app e riavvio automatico.
- Aggiunto badge **`NUOVO`** / **`NEW`** (con versione precedente al passaggio del mouse e conteggio nel riepilogo) per evidenziare gli aggiornamenti usciti di recente rispetto al controllo precedente.
- Le cartelle di sistema ignorate di default (inclusa `GameSave`) ora vengono ereditate automaticamente anche dagli `apps.json` già esistenti.
- Aggiunto rilevamento di fallback della versione locale dall'eseguibile principale del gioco quando mancano file `.xxh128` e chiave di Registro, con filtri per evitare versioni dei motori o placeholder.
- Aggiunti screenshot dell'interfaccia e badge nel `README.md`, e calcolo automatico dello SHA-256 nelle note delle GitHub Releases.

## [1.1.2]

- Aggiunta `GameSave` (cartella di sistema Xbox / Microsoft Store) alle cartelle ignorate di default.

## [1.1.1]

- Risolti i falsi abbinamenti tra capitoli diversi della stessa serie (es. giochi con numeri singoli o senza numero di seguito) e aggiunto il riconoscimento tra numeri romani e arabi (es. `II` ↔ `2`, `III` ↔ `3`, `V` ↔ `5`).
- Risoluzione automatica di versione e data dalla pagina dettaglio del gioco per i titoli con formato diverso o senza tag versione in homepage (es. `Farming Simulator 19`, `F1 22`, `F1 Manager 2024`), con salvataggio in cache locale per evitare richieste ripetute.

## [1.1.0]

- Rafforzata la sicurezza e l'affidabilità dell'aggiornamento del Registro di Windows con privilegi amministrativi, segnalando correttamente eventuali errori.
- Salvataggio atomico e backup automatico di `apps.json` per evitare perdite della configurazione in caso di file danneggiato o temporaneamente bloccato (es. OneDrive).
- Protezione della cache del catalogo da risposte vuote o pagine di blocco, e gestione più sicura dei link esterni.
- La versione locale impostata manualmente ora ha la precedenza sul rilevamento automatico e i file `.xxh128` non numerici vengono ignorati.
- Migliorato il riconoscimento di versioni, date, hotfix, prefissi `v` e archivi multi-volume (`.part1.rar`, `.7z.001`), riducendo le collisioni tra edizioni diverse (es. `Remastered`, `Anniversary`).
- Scansione più precisa di installer, sottocartelle `Updates`, app manuali e giochi con copie multiple su più dischi.
- Supporto DPI `PerMonitorV2` e percorsi lunghi, intestazione adattiva su finestre strette, pannello copie scorrevole e ordinamento coerente delle colonne di versione.
- Completata la traduzione italiano/inglese e aggiornati i controlli automatici pre-release.

## [1.0.1]

- Aggiunta icona dell'applicazione integrata nell'eseguibile.
- Nuova barra del titolo scura integrata con animazioni native di riduzione a icona e ingrandimento.
- Barre di scorrimento scure coerenti con il tema dell'interfaccia.
- Risolta la sovrapposizione tra pulsanti, riepilogo di stato e percorso selezionato in intestazione e piè di pagina.
- Aggiunto parametro opzionale per pubblicare una release indicando il tag direttamente da GitHub Actions.

## [1.0.0]

Prima release di **ElAmigosChecker**.

- Applicazione Windows portatile in singolo eseguibile (`ElAmigosChecker.exe`) senza dipendenze esterne.
- Confronto tra versioni installate, Registro di Windows, installer/update locali ed `elamigos.site`.
- Supporto a percorsi multipli e a più PC tramite `apps.json`.
- Raggruppamento delle copie duplicate dello stesso gioco in una riga espandibile.
- Rilevamento automatico di date, numeri di versione, hotfix e cambi di formato.
- Aggiornamento singolo o in blocco delle chiavi di Registro obsolete senza compromettere i programmi di disinstallazione.
- Cache locale per avvii e verifiche rapidi.
- Interfaccia bilingue italiano/inglese con tema scuro, filtri, ricerca, app manuali, elementi nascosti ed esportazione CSV.

[1.2.1]: https://github.com/AleBenUni/ElAmigosChecker/compare/v1.2.0...v1.2.1
[1.2.0]: https://github.com/AleBenUni/ElAmigosChecker/compare/v1.1.2...v1.2.0
[1.1.2]: https://github.com/AleBenUni/ElAmigosChecker/compare/v1.1.1...v1.1.2
[1.1.1]: https://github.com/AleBenUni/ElAmigosChecker/compare/v1.1.0...v1.1.1
[1.1.0]: https://github.com/AleBenUni/ElAmigosChecker/compare/v1.0.1...v1.1.0
[1.0.1]: https://github.com/AleBenUni/ElAmigosChecker/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/AleBenUni/ElAmigosChecker/releases/tag/v1.0.0
