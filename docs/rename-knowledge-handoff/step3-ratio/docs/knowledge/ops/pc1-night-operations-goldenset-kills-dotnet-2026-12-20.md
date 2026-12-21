# PC 1 Nachtbetrieb: Golden-Set-Aufgabe beendet alle dotnet-Prozesse (2026-12-20)

Beleg aus der Nacht 2026-12-19/20 auf PC 1 (HOERBIPC, 16 GB).

- **Ursache der ausgefallenen Dienste:** Die Windows-Aufgabe `Klacks-GoldenSet-Nightly-Full` (Skript `run-goldenset-nightly-full.ps1`, Zeile 127)
  startet um 23:00 (Wochentrigger sonntags, dazu ein Lauf am 2026-12-20 um 00:00) und beendet zuerst mit `Stop-Process -Force` alle Prozesse
  namens Klacks.Api, dotnet, testhost, MSBuild und VBCSCompiler. Im Skript steht: "intended at night, destructive by day". Danach baut
  sie Klacks.Api und misst bis zu ca. 7,5 h mit sehr hohem Speicherbedarf.
- **Folge am 2026-12-20 um 00:00:** Das Dictor-API des Owners (5090), sein Stt (5095) und der Ratio-Bildschirmtest (5290) waren weg; freier RAM fiel
  auf ca. 9 MB von 16 GB. Claude Code beendete dabei einen Hintergrundbefehl mit "system critically low on memory". Es gab keinen Absturz
  im Windows-Ereignisprotokoll; der Standby um 23:53 und Windows Update um 23:58 waren nicht die Ursache.
- **Regel:** Nachts auf PC 1 keine dotnet-Dienste starten, die überleben müssen, und keine langen Builds neben dieser Aufgabe. Vor jeder Fehlersuche
  `Get-ScheduledTask Klacks-GoldenSet-Nightly-Full` prüfen. Parallele Prüfagenten mit Builds sind auf diesem PC ein Fehler (nur ein schwerer Lauf,
  vorher mindestens 3 GB frei). Die Aufgabe nicht ohne den Owner ändern oder abschalten.
- **Offene Entscheidung des Owners:** Soll die Aufgabe auf einen anderen Rechner oder eine andere Zeit?
