# ElAmigosChecker

Utility portatile per Windows che confronta app installate, installer e update salvati, chiavi di Registro di Windows e versioni online su `elamigos.site`.

## Funzionalità principali

- Singolo eseguibile portatile (`ElAmigosChecker.exe`) con interfaccia scura, nessuna installazione richiesta.
- Confronto tra versione installata, versione nel Registro, installer/update disponibili e versione online.
- Supporto a più cartelle di installazione e più cartelle di installer, con configurazione separata per PC (`apps.json`).
- Raggruppamento delle copie duplicate dello stesso gioco in una sola riga espandibile.
- Gestione automatica di numeri di versione, date, hotfix e cambi di formato di numerazione.
- Aggiornamento mirato o in blocco delle chiavi di Registro obsolete senza compromettere la disinstallazione.
- Cache locale per avvii rapidi e controlli più veloci.
- Interfaccia in italiano e inglese con cambio rapido, filtri di stato, ricerca, app manuali, elementi nascosti ed esportazione CSV.

## Avvio rapido

Non servono installazioni aggiuntive: usa il `.NET Framework 4.8` già incluso in Windows 10 e 11 e l'icona è già integrata nell'eseguibile.

1. Scarica `ElAmigosChecker.exe` dalla pagina **Releases**.
2. Avvia `ElAmigosChecker.exe`.
3. Al primo avvio, apri **Percorsi** e aggiungi le cartelle delle app installate e degli installer.

## Avvio da sorgente

Il progetto è scritto in C# e va compilato prima dell'avvio. Apri un terminale nella cartella della repository ed esegui:

```powershell
.\build.cmd
.\ElAmigosChecker.exe
```

## Compilazione locale

Non servono Visual Studio né SDK esterni: `build.cmd` usa il compilatore già presente in Windows 10/11.

```powershell
.\build.cmd
```

Il comando genera `ElAmigosChecker.exe` nella cartella principale senza creare cartelle temporanee.

## Uso da CLI

```powershell
.\ElAmigosChecker.exe --self-test
.\ElAmigosChecker.exe --headless-test
```

- `--self-test`: esegue i controlli rapidi sul confronto delle versioni e sull'avvio dell'interfaccia.
- `--headless-test`: esegue la scansione completa usando `apps.json` e il catalogo di `elamigos.site` (con fallback alla cache locale), stampando la tabella dei risultati in console.

## Struttura della repository

```text
ElAmigosChecker/
├── src/                  # Sorgenti C# e icona dell'app (app.ico)
├── .github/workflows/    # Automazione build e pubblicazione release
├── apps.example.json     # Esempio di configurazione iniziale
├── build.cmd             # Script di compilazione locale
├── CHANGELOG.md          # Storico delle versioni
├── LICENSE               # Licenza GPL-3.0
└── README.md
```

## Licenza e crediti

Realizzato da [AleBenUni](https://github.com/AleBenUni).

Rilasciato sotto licenza **GNU General Public License v3.0 (GPL-3.0)**. Vedi [LICENSE](LICENSE) per il testo completo.
