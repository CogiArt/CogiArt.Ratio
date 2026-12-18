# Regista

Regista ist der Regisseur für deine Klacks-Apps auf diesem PC: Du sagst, was du brauchst („Fass zusammen, was diese Woche von der
Spitex-Gruppe kam, und entwirf eine Antwort“), Regista liest über Distill und legt über Pennino einen Entwurf an. Fertig machst du
die Arbeit immer in der App, der sie gehört: freigeben in Pennino, antworten in Distill.

**Stand: Ausbaustufe S2b (Orchestrierung im Hintergrund).** Es gibt die Anmeldung, die Einstellungen (Darstellung, Sprachmodell, Verbindungen zu
anderen Apps, Sicherheit) und auf der Hauptseite das Gespräch mit Regista: Du schreibst deine Anfrage, Regista nutzt die Werkzeuge,
die du in den verbundenen Apps erlaubt hast, und zeigt für alles, was schreibt, eine Karte mit „Erlauben“ und „Ablehnen“. Fehlt eine
App oder das Sprachmodell, sagt Regista das. Eine Anfrage läuft im Hintergrund weiter (bis zu 10 Minuten Arbeitszeit, deine
Bedenkzeit zählt nicht); die Seite zeigt den Stand laufend, und mit „Abbrechen“ hältst du sie an. Braucht Pennino für einen Entwurf
länger (bis etwa 2 Minuten), wartet Regista selbst darauf. Pennino und Distill erkennt Regista am Servernamen der Verbindung, nicht am
Namen, den du ihr gibst. Noch nicht gegen das echte Pennino und Distill getestet (das ist S3).

## Starten

Voraussetzungen: .NET 10, Node.js 24 und die lokale PostgreSQL-Datenbank auf Port 5434 (Benutzer `postgres`). Die Datenbank `regista`
legt Regista beim ersten Start selbst an.

```powershell
cd C:\SourceCode\Klacks.Regista
.\scripts\start-regista.ps1          # baut beim ersten Mal die Oberfläche, startet Regista im Hintergrund
```

Dann im Browser `http://127.0.0.1:5100` öffnen. Beim ersten Mal legst du dein Passwort fest (mindestens 12 Zeichen); danach meldest du
dich damit an. Unter **Einstellungen** richtest du das Sprachmodell ein (auch ein lokales Modell geht) und verbindest Pennino und
Distill mit einem Zugriffstoken, den du in der jeweiligen App anlegst.

```powershell
.\scripts\stop-regista.ps1           # beendet nur das Regista, das das Startskript gestartet hat
.\scripts\start-regista.ps1 -RebuildUi   # Oberfläche neu bauen, z. B. nach einem Update
```

Das Protokoll steht in `regista-api.log`. Regista läuft nur auf diesem PC (127.0.0.1) und ist aus dem Netz nicht erreichbar.

Passwort vergessen: Regista beenden, dann

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project Klacks.Regista.Api --no-launch-profile -- --reset-owner            # erklärt nur, was passiert
dotnet run --project Klacks.Regista.Api --no-launch-profile -- --reset-owner --confirm  # setzt die Anmeldung zurück
```

und Regista neu starten; danach legst du das Passwort neu fest. Die Verbindungen zu den anderen Apps sind dabei gelöscht und müssen
neu eingerichtet werden.

## Was Regista nie tut

- Regista **sendet, veröffentlicht und löscht nie** etwas in deinem Namen. Es hat keinen eigenen Mail-, Messenger- oder Social-Kanal.
- Alles, was in einer anderen App schreibt (z. B. einen Entwurf in Pennino anlegen), wartet auf **deinen Klick**. Das Sprachmodell kann
  diesen Klick nie selbst auslösen.
- Ein Pennino-Entwurf, in den du schon echte Namen eingesetzt hast, geht nie an ein Sprachmodell.

## Aufbau

| Ordner | Inhalt |
| --- | --- |
| `Klacks.Regista.Api` | .NET-10-API (Port 5100), Datenbank `regista`, Bereiche von Klacks.Common: Einstellungen, LLM, Anmeldung, McpClient |
| `Klacks.Regista.Ui` | Angular-Oberfläche, wird nach `Klacks.Regista.Api/wwwroot` gebaut |
| `Klacks.Regista.Tests` | NUnit-Tests (Datenbank `regista_test`) inklusive Wächter-Tests |
| `common/Klacks.Common` | gemeinsame Bibliothek als Git-Submodul |
| `scripts` | Start- und Stoppskript |

Entwicklung:

```powershell
dotnet build Klacks.Regista.slnx -m:1
dotnet test Klacks.Regista.slnx -m:1
cd Klacks.Regista.Ui; npx ng test --watch=false; npx ng lint; npm run build
```

Konventionen für Code und Agenten: `AGENTS.md`. Lizenz: AGPL-3.0-only (`LICENSE`).
