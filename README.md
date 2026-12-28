# ElAmigosChecker

[![Release](https://img.shields.io/github/v/release/AleBenUni/ElAmigosChecker?label=Release&color=89b4fa)](https://github.com/AleBenUni/ElAmigosChecker/releases/latest)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011-cba6f7)](https://github.com/AleBenUni/ElAmigosChecker/releases/latest)
[![License](https://img.shields.io/github/license/AleBenUni/ElAmigosChecker?color=a6e3a1)](LICENSE)

Utility portatile per Windows che confronta app installate, installer e update salvati, chiavi di Registro di Windows e versioni online su `elamigos.site`.

![ElAmigosChecker](assets/screenshot.png)

## Funzionalità principali

- Singolo eseguibile portatile (`ElAmigosChecker.exe`) con interfaccia scura, nessuna installazione richiesta e aggiornamento automatico in-app da GitHub Releases con verifica SHA-256.
- Confronto tra versione installata, versione nel Registro, installer/update disponibili e versione online, con badge **`NUOVO`** per gli aggiornamenti usciti di recente.
- Supporto a più cartelle di installazione e più cartelle di installer, con configurazione separata per PC (`apps.json`).
- Raggruppamento delle copie duplicate dello stesso gioco in una sola riga espandibile.
- Gestione automatica di numeri di versione, date, hotfix, cambi di formato e recupero versione dalle pagine dettaglio del sito quando manca in homepage.
- Aggiornamento mirato o in blocco delle chiavi di Registro obsolete senza compromettere la disinstallazione.
- Cache locale per avvii rapidi e controlli più veloci.
- Interfaccia in italiano e inglese con cambio rapido, filtri di stato, ricerca, app manuali, elementi nascosti ed esportazione CSV.

## Avvio rapido

Non servono installazioni aggiuntive: usa il `.NET Framework 4.8` già incluso in Windows 10 e 11 e l'icona è già integrata nell'eseguibile.

1. Scarica `ElAmigosChecker.exe` dalla pagina [**Releases**](https://github.com/AleBenUni/ElAmigosChecker/releases/latest).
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
├── assets/               # Screenshot dell'interfaccia
├── src/                  # Sorgenti C#, manifest e icona dell'app (app.ico)
├── .github/workflows/    # Automazione CI (build e test) e pubblicazione release
├── apps.example.json     # Esempio di configurazione iniziale
├── build.cmd             # Script di compilazione locale
├── CHANGELOG.md          # Storico delle versioni
├── LICENSE               # Licenza GPL-3.0
└── README.md
```

## Licenza e crediti

Realizzato da [AleBenUni](https://github.com/AleBenUni).

Rilasciato sotto licenza **GNU General Public License v3.0 (GPL-3.0)**. Vedi [LICENSE](LICENSE) per il testo completo.
