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
Namen, den du ihr gibst. Gegen ein echtes Pennino geprüft (Ende-zu-Ende-Test, siehe unten); gegen Distill noch nicht (S3).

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

Das Mikrofon der Eingabeleiste braucht die lokale Spracherkennung Klacks.Stt auf diesem PC (Adresse `Speech:LocalSttUrl`, Standard
`http://127.0.0.1:5095/`; ein Schlüssel kommt als `Speech__ApiKey`, nie in `appsettings.json`). Regista startet sie nicht; das Startskript
warnt nur, wenn nichts antwortet.

Das Protokoll steht in `regista-api.log`. Regista läuft nur auf diesem PC (127.0.0.1) und ist aus dem Netz nicht erreichbar.

Passwort vergessen: Regista beenden, dann

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project Klacks.Regista.Api --no-launch-profile -- --reset-owner            # erklärt nur, was passiert
dotnet run --project Klacks.Regista.Api --no-launch-profile -- --reset-owner --confirm  # setzt die Anmeldung zurück
```

und Regista neu starten; danach legst du das Passwort neu fest. Die Verbindungen zu den anderen Apps sind dabei gelöscht und müssen
neu eingerichtet werden.

## Installation als Windows-Dienst (vorbereitet)

Regista kann als Windows-Dienst `KlacksRegista` laufen, so wie Pennino; den Installer gibt es noch nicht. Für die Installation braucht
Regista einen festen Datenordner (`Regista:DataRoot`), ein Zertifikat für seinen Schlüsselring (`Security:KeyRingCertificatePath` und
das Passwort dazu) und einen Ordner mit den Zugangsdaten von Atrium (Umgebungsvariable `REGISTA_SECRETS_DIRECTORY`, eine Datei pro
Einstellung). Fehlt als Dienst etwas davon, startet Regista nicht und sagt, welche Einstellung fehlt. Ob Regista läuft, zeigt
`http://127.0.0.1:5100/health` (`Healthy` oder `Unhealthy`). Die genaue Liste für den Installer steht in `AGENTS.md`, Abschnitt
„Hosting and installation settings“. Beim Entwickeln ändert sich nichts.

## Was Regista nie tut

- Regista **sendet, veröffentlicht und löscht nie** etwas in deinem Namen. Es hat keinen eigenen Mail-, Messenger- oder Social-Kanal.
- Alles, was in einer anderen App schreibt (z. B. einen Entwurf in Pennino anlegen), wartet auf **deinen Klick**. Das Sprachmodell kann
  diesen Klick nie selbst auslösen.
- Ein Pennino-Entwurf, in den du schon echte Namen eingesetzt hast, geht nie an ein Sprachmodell.
- Regista merkt sich nur, was **du selbst** gesagt hast, und nur, was du **übernimmst** (oder ausdrücklich mit „merk dir …“ verlangst).
  Eingefügter Text, Mails, Entwürfe und Antworten anderer Apps werden nie zu einer Vorgabe. Eine gemerkte Vorgabe hebt keine der
  Regeln oben auf.

## Gedächtnis (Stufe 1: Vorlieben und Regeln)

Was du tippst oder diktierst, ist deine Rede (auch ein diktierter Text, den die KI geglättet hat, denn du siehst und korrigierst ihn vor dem Senden); was du einfügst, hineinziehst oder was ein Programm einsetzt, steht als markierter Block im Eingabefeld und wird nie zu deiner Rede. Nach einer
Antwort schlägt Regista höchstens zwei Vorgaben pro Gespräch vor („Soll Regista sich das merken?“): übernehmen, ändern oder ablehnen.
Mit „merk dir: …“ speicherst du eine Vorgabe sofort; Regista zeigt dir den gespeicherten Satz mit „Rückgängig“. Ein solcher Befehl ersetzt nie eine bestehende Vorgabe; widerspricht er einer, zeigt Regista darauf hin und du entscheidest auf der Seite „Gedächtnis“. Jede Vorgabe steht auf
Englisch, dein Originalsatz daneben; was du selbst schreibst, bleibt, wie du es schreibst. Auf der Seite „Gedächtnis“ siehst, änderst
und nimmst du alles zurück; unbeantwortete Vorschläge verfallen nach 90 Tagen. Ein Änderungsvorschlag verfällt auch, wenn du die Vorgabe, die er ersetzen soll, inzwischen selbst geändert oder zurückgenommen hast; er erscheint dann unter „Abgelaufen“ und kann später neu vorgeschlagen werden. Schreib-Erweiterungen des Browsers (z. B. Grammarly, LanguageTool) schaltest du im
Regista-Tab aus: Regista kann nicht erkennen, dass ein Text von ihnen stammt, und zählt ihn als deine Rede.

Stufe 2 merkt sich zusätzlich **Projekte** (Fakten zu einem deiner Projekte) und **Entscheidungen** (was du entschieden hast, mit Grund). Auf der Karte stehen die **Stichwörter** des Eintrags (bis zu acht, in deiner Sprache und auf Englisch) und die Art des Eintrags; beim Ändern kannst du beides anpassen, ein Projekt oder eine Entscheidung braucht mindestens ein Stichwort. Ein Projekt oder eine Entscheidung kommt nur in eine Anfrage, wenn **deine eigenen Worte** eines seiner Stichwörter nennen; eingefügter Text wählt nie etwas aus (Regista zeigt dann nur einen Hinweis, ohne Namen). Beim Verwenden steht dein Originalsatz mit Datum als Quelle dabei. Wie gut die Stichwörter in der Praxis treffen, ist noch nicht an einem echten Sprachmodell gemessen.

## Aufbau

| Ordner | Inhalt |
| --- | --- |
| `Klacks.Regista.Api` | .NET-10-API (Port 5100), Datenbank `regista`, Bereiche von Klacks.Common: Einstellungen, Sprache (Mikrofon über Klacks.Stt), LLM, Anmeldung, McpClient, eigene Tabellen für das Gedächtnis (`memory_items`, `memory_candidates`) |
| `Klacks.Regista.Ui` | Angular-Oberfläche, wird nach `Klacks.Regista.Api/wwwroot` gebaut |
| `Klacks.Regista.Tests` | NUnit-Tests (Datenbank `regista_test`) inklusive Wächter-Tests |
| `common/Klacks.Common` | gemeinsame Bibliothek als Git-Submodul |
| `scripts` | Start- und Stoppskript, Ende-zu-Ende-Test gegen Pennino (`e2e-pennino.ps1`, `e2e/fake-llm-server.mjs`) |

Entwicklung:

```powershell
dotnet build Klacks.Regista.slnx -m:1
dotnet test Klacks.Regista.slnx -m:1
cd Klacks.Regista.Ui; npx ng test --watch=false; npx ng lint; npm run build
```

Ende-zu-Ende-Test gegen ein echtes Pennino (Wegwerf-Instanz, nie dein laufendes Pennino):

```powershell
.\scripts\e2e-pennino.ps1            # baut Pennino und Regista, prüft fünf Abläufe, räumt danach alles weg (etwa 4 Minuten)
.\scripts\e2e-pennino.ps1 -Keep      # lässt Datenbanken, Protokolle und Arbeitsordner zum Nachsehen stehen
```

Das Skript startet ein Pennino auf Port 5193 (Datenbank `pennino_e2e_regista`), ein Regista auf 5194 (Datenbank `regista_e2e`) und ein
gespieltes Sprachmodell (`scripts/e2e/fake-llm-server.mjs`, ohne echten Anbieter und ohne Schlüssel). Geprüft werden: Lesen
(`list_drafts`), Schreiben mit Karte, Erlauben und Warten auf den Pennino-Auftrag, „Namen zuletzt“ (ein Entwurf mit eingesetzten echten
Namen erreicht das Modell nur als fester Hinweis), Abbrechen (Karte offen, Schreiben unterwegs, Warten auf den Auftrag) und ein falscher
bzw. widerrufener Zugriffstoken. Voraussetzungen wie oben, dazu Node.js und eine ausgecheckte Klacks.Pennino-Arbeitskopie neben Regista.

Konventionen für Code und Agenten: `AGENTS.md`. Lizenz: AGPL-3.0-only (`LICENSE`).
