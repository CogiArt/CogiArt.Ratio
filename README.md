# CogiArt Ratio

CogiArt Ratio (kurz: die Ratio) ist die Schaltzentrale, die deine CogiArt-Apps auf diesem PC zusammenarbeiten lässt: Du sagst, was du brauchst („Fass zusammen, was diese Woche von der
Spitex-Gruppe kam, und entwirf eine Antwort“), Ratio liest über Auditus und legt über Dictor einen Entwurf an. Fertig machst du
die Arbeit immer in der App, der sie gehört: freigeben in Dictor, antworten in Auditus.

Neu in der Beta? Lies die [Kurzanleitung](docs/beta-guide.md).

**Stand: Ausbaustufe S2b (Orchestrierung im Hintergrund).** Es gibt die Anmeldung, das Profil (Darstellung und Sprache, Anmeldung bei Ratio), die Einstellungen (Sprachmodell, Verbindungen zu
anderen Apps, Spracherkennung) und auf der Hauptseite das Gespräch mit Ratio: Du schreibst deine Anfrage, Ratio nutzt die Werkzeuge,
die du in den verbundenen Apps erlaubt hast, und zeigt für alles, was schreibt, eine Karte mit „Erlauben“ und „Ablehnen“. Fehlt eine
App oder das Sprachmodell, sagt Ratio das. Eine Anfrage läuft im Hintergrund weiter (bis zu 10 Minuten Arbeitszeit, deine
Bedenkzeit zählt nicht); die Seite zeigt den Stand laufend, und mit „Abbrechen“ hältst du sie an. Braucht Dictor für einen Entwurf
länger (bis etwa 2 Minuten), wartet Ratio selbst darauf. Dictor und Auditus erkennt Ratio am Servernamen der Verbindung, nicht am
Namen, den du ihr gibst. Gegen ein echtes Dictor geprüft (Ende-zu-Ende-Test, siehe unten); gegen Auditus noch nicht (S3).

## Starten

Alle Befehle laufen in **PowerShell 7** (`pwsh`), nicht in der in Windows eingebauten „Windows PowerShell“ 5.1.

### 1. Voraussetzungen

- **Windows** mit **PowerShell 7** (`winget install Microsoft.PowerShell`) und [Git](https://git-scm.com/download/win).
- [**.NET 10 SDK**](https://dotnet.microsoft.com/download/dotnet/10.0).
- [**Node.js 24**](https://nodejs.org) (ab 24.15.0; 22 geht ab 22.22.3). `node --version` zeigt, welches zuerst im Suchpfad liegt;
  ein anderes lehnt das Startskript ab, bevor es etwas installiert.
- [**PostgreSQL**](https://www.postgresql.org/download/windows/) auf diesem PC (geprüft mit 19), siehe den nächsten Punkt.

### 2. PostgreSQL einrichten

Ratio erwartet die Datenbank auf `localhost`, **Port 5434**, Benutzer `postgres`, Passwort `admin`
(`CogiArt.Ratio.Api/appsettings.Development.json`). Im Installationsprogramm also als Port 5434 statt des vorgeschlagenen 5432 und
als Passwort `admin` eingeben. Diese Zugangsdaten gelten nur für die Entwicklung auf dem eigenen Rechner. Die Datenbank `ratio` legt
Ratio beim ersten Start selbst an; dabei steht im Protokoll einmal eine Zeile `fail: … database 'ratio'`, das ist normal.
**pgvector** ist freiwillig: ohne die Erweiterung findet das Gedächtnis Einträge nur über Stichwörter. Die Suche nach Bedeutung braucht
zusätzlich das lokale Sprachmodell für Vektoren (etwa 415 MB, Apache-2.0); Ratio lädt es nie selbst. **Unter Windows schaltet nichts
das Modell von selbst ein.** Die Bibliothek, die es ausführt (ONNX Runtime 1.31.0), lässt ihre Telemetrie dort nicht über
`ORT_DISABLE_TELEMETRY` abschalten: Sie schreibt Ereignisse (Angaben zur Hardware wie Prozessor, Kernzahl, Speicher; keinen Text
von dir) in die Windows-Ereignisablaufverfolgung. Ob Windows sie hochlädt, ist nicht belegt. Ob Ratio das Modell auf Windows-PCs
einschalten soll, ist noch nicht entschieden. Wer entwickelt, kann es von Hand setzen: die Dateien in **Git Bash** im Ordner
`CogiArt.Ratio` holen und vor dem Start `Memory__Embedding__ModelDirectory` auf den Ordner stellen (es braucht die
Visual-C++-Laufzeit).

```bash
bash deploy/fetch-embedding-model.sh "$LOCALAPPDATA/CogiArt.Ratio/models/granite-embedding-97m-multilingual-r2"
```

Läuft dein PostgreSQL mit anderem Port oder Passwort, oder soll die Datenbank anders heissen, gib das vor dem Start im selben
Fenster an:

```powershell
$env:ConnectionStrings__Default = 'Host=localhost;Port=5432;Database=ratio;Username=postgres;Password=DEIN-PASSWORT'
```

Nicht als dauerhafte Windows-Umgebungsvariable setzen: andere CogiArt-Apps lesen denselben Namen und bekämen die falsche
Datenbank.

### 3. Holen und starten

```powershell
git clone --recurse-submodules https://github.com/CogiArt/CogiArt.Ratio.git
cd CogiArt.Ratio
pwsh -File scripts\start-ratio.ps1    # baut beim ersten Mal die Oberfläche, startet Ratio im Hintergrund
```

Bei einem Klon ohne Submodul (Ordner `common/CogiArt.Common` leer): `git submodule update --init --recursive`. Beim ersten Bauen
erscheinen viele Warnungen; entscheidend ist die letzte Zeile (`Ratio runs on …` oder ein Satz, was fehlt). Scheitert der Start an
der Datenbank, sagt das Skript, woran (nicht erreichbar, Anmeldung abgewiesen, falscher Port) und wo das Protokoll liegt.

Dann im Browser `http://127.0.0.1:5100` öffnen. Beim ersten Mal legst du dein Passwort fest (mindestens 12 Zeichen); danach meldest du
dich damit an. Unter **Einstellungen** richtest du das Sprachmodell ein (auch ein lokales Modell geht) und verbindest Dictor und
Auditus.

### 4. Dictor und Auditus verbinden

Die andere App muss laufen. In Ratio unter **Einstellungen** › **Verbundene Apps** › „Verbindung hinzufügen“ brauchst du die
**Adresse des Werkzeug-Servers** und einen Zugangsschlüssel, den du in der anderen App anlegst:

| App | Adresse des Werkzeug-Servers | Wo der Zugangsschlüssel entsteht |
| --- | --- | --- |
| Dictor | `http://127.0.0.1:5090/mcp` | Einstellungen › „Externe KI-Werkzeuge (MCP)“, dort die Zeile „Für Fachleute: andere KI-Werkzeuge verbinden“ aufklappen |
| Auditus | `http://127.0.0.1:5080/mcp` | Seite „Einstellungen“: externe KI-Werkzeuge zuerst einschalten, dann einen Token anlegen |

Auf einem Server verbindet `ratio-connect visus` Ratio zusätzlich mit Visus. Dann beantwortet Ratio Fragen nach dem Wetter von heute und
morgen am Ort, den du in Visus gewählt hast, zeigt dir die amtlichen Unwetterwarnungen für diesen Ort (den amtlichen Text zeigt Ratio
selbst, er geht nicht an den KI-Anbieter) und kann im Internet suchen: Vor jeder Suche zeigt Ratio die genauen Suchwörter und
fragt dich ([docs/server.md](docs/server.md)).

### Beenden, neu bauen, neue Node.js-Version

```powershell
pwsh -File scripts\stop-ratio.ps1                 # beendet nur das Ratio, das das Startskript gestartet hat
pwsh -File scripts\start-ratio.ps1 -RebuildUi     # Oberfläche neu bauen, z. B. nach einem Update
```

Nach einem Wechsel der Node.js-Version installiert das Startskript beim nächsten Bauen die Pakete neu, wenn es sie selbst
installiert hat. Einen Ordner `CogiArt.Ratio.Ui\node_modules`, den du selbst (oder ein älteres Startskript) angelegt hast, rührt es
nicht an: dann von Hand löschen. Dasselbe gilt, wenn ein Update neue Pakete mitbringt.

Das Mikrofon der Eingabeleiste ist freiwillig. Es braucht die lokale Spracherkennung
[Klacks.Stt](https://github.com/HeribertG/Klacks.Stt) auf diesem PC (Adresse `Speech:LocalSttUrl`, Standard
`http://127.0.0.1:5095/`; ein Schlüssel kommt als `Speech__ApiKey`, nie in `appsettings.json`). Ratio startet sie nicht, das
Startskript warnt nur, wenn nichts antwortet; Dictors Startskript kann sie bauen und starten (siehe dessen README).

Das Protokoll steht in `ratio-api.log`, Fehlermeldungen des Starts in `ratio-api.log.err`. Ratio läuft nur auf diesem PC
(127.0.0.1) und ist aus dem Netz nicht erreichbar.

Passwort vergessen: Ratio beenden, dann im Ordner `CogiArt.Ratio`

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project CogiArt.Ratio.Api --no-launch-profile -- --reset-owner            # erklärt nur, was passiert
dotnet run --project CogiArt.Ratio.Api --no-launch-profile -- --reset-owner --confirm  # setzt die Anmeldung zurück
```

und Ratio neu starten; danach legst du das Passwort neu fest. Die Verbindungen zu den anderen Apps sind dabei gelöscht und müssen
neu eingerichtet werden.

## Installation als Windows-Dienst (vorbereitet)

Ratio kann als Windows-Dienst `CogiArtRatio` laufen, so wie Dictor; den Installer gibt es noch nicht. Für die Installation braucht
Ratio einen festen Datenordner (`Ratio:DataRoot`), ein Zertifikat für seinen Schlüsselring (`Security:KeyRingCertificatePath` und
das Passwort dazu) und einen Ordner mit den Zugangsdaten von Atrium (Umgebungsvariable `RATIO_SECRETS_DIRECTORY`, eine Datei pro
Einstellung). Fehlt als Dienst etwas davon, startet Ratio nicht und sagt, welche Einstellung fehlt. Ob Ratio läuft, zeigt
`http://127.0.0.1:5100/health` (`Healthy` oder `Unhealthy`). Die genaue Liste für den Installer steht in `AGENTS.md`, Abschnitt
„Hosting and installation settings“. Beim Entwickeln ändert sich nichts.

## Was Ratio nie tut

- Ratio **sendet, veröffentlicht und löscht nie** etwas in deinem Namen. Es hat keinen eigenen Mail-, Messenger- oder Social-Kanal.
- Alles, was in einer anderen App schreibt (z. B. einen Entwurf in Dictor anlegen), wartet auf **deinen Klick**. Das Sprachmodell kann
  diesen Klick nie selbst auslösen.
- Ein Dictor-Entwurf, in den du schon echte Namen eingesetzt hast, geht nie an ein Sprachmodell.
- Ratio merkt sich nur, was **du selbst** gesagt hast, und nur, was du **übernimmst** (oder ausdrücklich mit „merk dir …“ verlangst).
  Eingefügter Text, Mails, Entwürfe und Antworten anderer Apps werden nie zu einer Vorgabe. Eine gemerkte Vorgabe hebt keine der
  Regeln oben auf.

## Gedächtnis (Stufe 1: Vorlieben und Regeln)

Was du tippst oder diktierst, ist deine Rede (auch ein diktierter Text, den die KI geglättet hat, denn du siehst und korrigierst ihn vor dem Senden); was du einfügst, hineinziehst oder was ein Programm einsetzt, steht als markierter Block im Eingabefeld und wird nie zu deiner Rede. Nach einer
Antwort schlägt Ratio höchstens zwei Vorgaben pro Gespräch vor („Darf ich mir das merken?“): „Ja, gern“ oder „Lieber nicht“ (ändern geht auf der Seite Gedächtnis). Die Liste abgelehnter Vorschläge geht nicht an den KI-Anbieter: Ratio prüft selbst, ob derselbe Satz schon abgelehnt wurde, und schlägt ihn dann nicht wieder vor.
Angaben über dich (Beruf, Alltag, wichtige Menschen und Dinge, Gewohnheiten, Pläne, Interessen) sind immer nur ein Vorschlag, ohne diese Höchstzahl; bestätigt gehen höchstens 20 davon bei jeder Nachricht mit. Steht dieselbe Angabe unter „Über mich“, gilt die dortige.
Mit „merk dir: …“ speicherst du eine Vorgabe sofort; Ratio zeigt dir den gespeicherten Satz mit „Rückgängig“. Ein solcher Befehl ersetzt nie eine bestehende Vorgabe; widerspricht er einer, zeigt Ratio darauf hin und du entscheidest auf der Seite „Gedächtnis“. Jede Vorgabe steht auf
Englisch, dein Originalsatz daneben; was du selbst schreibst, bleibt, wie du es schreibst. Auf der Seite „Gedächtnis“ siehst, änderst
und nimmst du alles zurück; unbeantwortete Vorschläge verfallen nach 90 Tagen. Ein Änderungsvorschlag verfällt auch, wenn du die Vorgabe, die er ersetzen soll, inzwischen selbst geändert oder zurückgenommen hast; er erscheint dann unter „Abgelaufen“ und kann später neu vorgeschlagen werden. Schreib-Erweiterungen des Browsers (z. B. Grammarly, LanguageTool) schaltest du im
Ratio-Tab aus: Ratio kann nicht erkennen, dass ein Text von ihnen stammt, und zählt ihn als deine Rede.

Stufe 2 merkt sich zusätzlich **Projekte** (Fakten zu einem deiner Projekte oder zu einem Kunden oder Lieferanten deines Geschäfts, auch seine Bedingungen) und **Entscheidungen** (was du entschieden hast, mit Grund). Auf der Karte stehen die **Stichwörter** des Eintrags (bis zu acht, in deiner Sprache und auf Englisch) und die Art des Eintrags; beim Ändern kannst du beides anpassen, ein Projekt oder eine Entscheidung braucht mindestens ein Stichwort. Solange es höchstens 20 Einträge sind und sie zusammen in die Längengrenze passen, gehen alle geltenden Einträge bei jeder Nachricht mit; Projekte und Entscheidungen aus eingefügtem Text nur auf ein Stichwort. Darüber kommt ein Projekt oder eine Entscheidung nur in eine Anfrage, wenn **deine eigenen Worte** eines seiner Stichwörter nennen (oder die Suche nach Bedeutung es findet); eingefügter Text wählt nie etwas aus (Ratio zeigt dann nur einen Hinweis, ohne Namen). Beim Verwenden steht dein Originalsatz mit Datum als Quelle dabei. Wie gut die Stichwörter in der Praxis treffen, ist noch nicht an einem echten Sprachmodell gemessen. Bei Anschlussfragen kann Ratio dein KI-Modell ein zusätzliches Mal aufrufen: Es macht aus bis zu 3 deiner letzten eigenen Nachrichten (ohne solche mit eingefügtem Text) einen Suchsatz für das Gedächtnis, der nicht gespeichert wird.

## Aufbau

| Ordner | Inhalt |
| --- | --- |
| `CogiArt.Ratio.Api` | .NET-10-API (Port 5100), Datenbank `ratio`, Bereiche von CogiArt.Common: Einstellungen, Sprache (Mikrofon über Klacks.Stt), LLM, Anmeldung, McpClient, eigene Tabellen für das Gedächtnis (`memory_items`, `memory_candidates`) |
| `CogiArt.Ratio.Ui` | Angular-Oberfläche, wird nach `CogiArt.Ratio.Api/wwwroot` gebaut |
| `CogiArt.Ratio.Tests` | NUnit-Tests (Datenbank `ratio_test`) inklusive Wächter-Tests |
| `common/CogiArt.Common` | gemeinsame Bibliothek als Git-Submodul |
| `scripts` | Start- und Stoppskript, Ende-zu-Ende-Test gegen Dictor (`e2e-dictor.ps1`, `e2e/fake-llm-server.mjs`) |

Entwicklung:

```powershell
dotnet build CogiArt.Ratio.slnx -m:1
dotnet test CogiArt.Ratio.slnx -m:1
cd CogiArt.Ratio.Ui; npx ng test --watch=false; npx ng lint; npm run build
```

Ende-zu-Ende-Test gegen ein echtes Dictor (Wegwerf-Instanz, nie dein laufendes Dictor):

```powershell
.\scripts\e2e-dictor.ps1            # baut Dictor und Ratio, prüft fünf Abläufe, räumt danach alles weg (etwa 4 Minuten)
.\scripts\e2e-dictor.ps1 -Keep      # lässt Datenbanken, Protokolle und Arbeitsordner zum Nachsehen stehen
```

Das Skript startet ein Dictor auf Port 5193 (Datenbank `dictor_e2e_ratio`), ein Ratio auf 5194 (Datenbank `ratio_e2e`) und ein
gespieltes Sprachmodell (`scripts/e2e/fake-llm-server.mjs`, ohne echten Anbieter und ohne Schlüssel). Geprüft werden: Lesen
(`list_drafts`), Schreiben mit Karte, Erlauben und Warten auf den Dictor-Auftrag, „Namen zuletzt“ (ein Entwurf mit eingesetzten echten
Namen erreicht das Modell nur als fester Hinweis, in der Liste fehlt nur dieser Eintrag), Abbrechen (Karte offen, Schreiben unterwegs, Warten auf den Auftrag) und ein falscher
bzw. widerrufener Zugangsschlüssel. Voraussetzungen wie oben, dazu Node.js und eine ausgecheckte CogiArt.Dictor-Arbeitskopie neben Ratio.

Konventionen für Code und Agenten: `AGENTS.md`. Lizenz: AGPL-3.0-only (`LICENSE`).
