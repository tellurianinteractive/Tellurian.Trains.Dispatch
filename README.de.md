# Train Dispatch

Train Dispatch ist eine App für die Zugabfertigung auf einer Modelleisenbahn, wie beim Vorbild. Jeder Fahrdienstleiter hat ein Tablet
oder einen Computer mit den Zügen seines Bahnhofs. Die Fahrdienstleiter bieten einander Züge an, nehmen sie an und melden sie mit einem
Tippen statt per Telefon. Die App ist für Fahrbetrieb mit Fahrplan und Modellzeituhr gemacht, zum Beispiel bei Modultreffen.
Eine Strecke mit unbesetzten Betriebsstellen, zum Beispiel eine Nebenbahn, kann ein **Zugleiter** betreiben (Zugleitbetrieb), der alle ihre Züge abfertigt, während die Triebfahrzeugführer anrufen.

Der Server läuft auf einem Computer im Netzwerk der Anlage. Die Fahrdienstleiter brauchen nur einen Webbrowser.

> **In anderen Sprachen:** [English](README.md) | [Dansk](README.da.md) | [Norsk](README.nb.md) | [Svenska](README.sv.md)

## Das Wichtigste

- **Eine Seite für jeden Bahnhof**, mit ankommenden und abfahrenden Zügen und Tasten nur für das, was der Fahrdienstleiter jetzt tun kann.
  Sie aktualisiert sich von selbst, wenn ein anderer Fahrdienstleiter etwas tut, und kennzeichnet verspätete Züge.
- **Sicherer Betrieb auf der Strecke:** immer nur ein Zug auf jedem Gleis, ein- und zweigleisig, mit Signalen und Abzweigungen unterwegs.
- **Eine Zugübersicht**, die zeigt, wo jeder Zug ist, auf einem Gleisplan im Stil einer echten Betriebszentrale.
- **Dein Fahrplan**, geladen aus einer im Timetable Planner gespeicherten Plandatei.
- **Deine Uhr:** Die App folgt der Tellurian Fastclock, sodass jeder Bahnhof sieht, was verspätet ist und was als Nächstes kommt.
- **Zugleitbetrieb:** Ein Zugleiter betreibt eine ganze Strecke mit unbesetzten Betriebsstellen und erteilt den Triebfahrzeugführern die Fahrerlaubnis, wenn sie anrufen. [Mehr](#strecken-im-zugleitbetrieb)
- **Bahnhöfe ohne Tablet** werden per Telefon abgefertigt, zusammen mit denen, die eines haben.
- **Ein Zugmeldebuch** über alles, was getan wird. Nach einem Neustart macht der Server dort weiter, wo er aufgehört hat.
- **Ein Simulator**, der die Bahnhöfe selbst abfertigt, damit du die App allein ausprobieren kannst.
- **Fünf Sprachen:** Dänisch, Deutsch, Englisch, Norwegisch und Schwedisch. Die Seite jedes Bahnhofs ist in der Sprache des Bahnhofs.
- **Offen für andere Clients:** ein Webdienst für eigene Stellpulte, Apps und andere Systeme.

## Erste Schritte

1. Lade den Server für deinen Computer von den [Releases](https://github.com/tellurianinteractive/Tellurian.Trains.Dispatch/releases) herunter.
   Es gibt Downloads für Windows, Linux und Raspberry Pi. Du musst .NET nicht installieren.
2. Entpacke ihn in einen eigenen Ordner und starte `Tellurian.Trains.Dispatch.Server` in einem Terminal **aus diesem Ordner**.
3. Öffne `http://localhost` in einem Browser. Beim ersten Mal fragt die Seite nach der Plandatei und nach Adresse und Name der Uhr.
4. Öffne `http://<Adresse des Servercomputers>` auf dem Tablet jedes Fahrdienstleiters und wähle den Bahnhof.

Der Server benutzt Port 80. Ist der Port belegt oder braucht er ein besonderes Recht wie unter Linux, siehe
[Running the server](Tellurian.Trains.Dispatch.Server/README.md#running-the-server) (auf Englisch).

**Zum Ausprobieren ohne Anlage oder Uhr** startest du den Server mit dem [Simulator](#simulator).
Die [Client-Anleitung](Clients/README.md#install-and-start-the-server) (auf Englisch) zeigt Schritt für Schritt, wie das geht, mit einem Testplan zum Herunterladen.

## Weitere Dokumentation

| Dokument | Inhalt |
|---|---|
| [Der Server](Tellurian.Trains.Dispatch.Server/README.md) (auf Englisch) | Alle Einstellungen, Uhren, Quellen für den Fahrplan, die Bahnhofsseiten im Einzelnen und der Webdienst |
| [Clients](Clients/README.md) (auf Englisch) | Einen eigenen Client schreiben: eine Anleitung, die OpenAPI-Beschreibung und ein funktionierendes Beispiel |
| [Versionshinweise](RELEASENOTES.md) (auf Englisch) | Was in jeder Version neu ist |
| [Die Bibliothek](#die-bibliothek) | Die Regeln der Zugabfertigung in einem eigenen .NET-Programm verwenden |

## So wird ein Zug abgefertigt

Zwei Fahrdienstleiter arbeiten zusammen, um einen Zug von Bahnhof A nach Bahnhof B zu fahren:

| Schritt | Wer | Taste | Bedeutung |
|---|---|---|---|
| 1 | A | **Anbieten** | Darf ich den Zug schicken? |
| 2 | B | **Annehmen** oder **Ablehnen** | Ja, oder jetzt nicht |
| 3 | A | **Abgefahren** | Der Zug ist abgefahren |
| 4 | B | **Angekommen** | Der Zug ist hier |

- Am ersten Bahnhof des Zuges meldet der Fahrdienstleiter den Zug zuerst als **Besetzt**, wenn er seinen Triebfahrzeugführer hat.
- Bis der Zug abgefahren ist, kann eine Annahme mit **Widerrufen** zurückgenommen werden.
- Wo unterwegs ein Signal steht, meldet der Fahrdienstleiter, der es bedient, wenn der Zug es **passiert** hat.
- Der nächste Abschnitt des Zuges kann abgefertigt werden, wenn der Zug im vorherigen abgefahren ist.
- Das Gleis eines Zuges in einem Bahnhof kann auf der Seite des Bahnhofs geändert werden, bis der Zug angekommen oder abgefahren ist.

### Züge besetzen und ausfallen lassen

- Ein Zug, der an einem Ort ohne Fahrdienstleiter nach einem früheren Zug desselben Triebfahrzeugführerdienstes am selben Tag beginnt, gilt als
  besetzt, sobald der Dienst besetzt ist. An einem Bahnhof mit Fahrdienstleiter wird die Besetzung erneut geprüft, falls der Triebfahrzeugführer vergessen hat, im Dienst umzublättern.
- Ein Zug kann an seinem ersten Bahnhof ausfallen, bevor er fährt. Fährt er schon, kann ihn der Fahrdienstleiter, bei dem er abfährt, ab dort ausfallen lassen.
- Fällt ein Zug zu einem Ort ohne Fahrdienstleiter aus, fällt auch der Rückzug des Dienstes von dort aus, nur für diese Sitzung.
- Die letzte Besetzung oder der letzte Ausfall kann rückgängig gemacht werden. Mit einem Ausfall kommt dann auch der Rückzug zurück, und er kann auch für sich zurückgeholt werden.

## Wer die Strecke hat

Jedes Streckengleis hat immer nur ein Zug, vom Anbieten bis er es verlassen hat. So lange kann kein anderer Zug für dieses
Gleis angeboten werden: Die Seite des Bahnhofs sagt, welcher Zug es hat. Auf zweigleisiger Strecke haben die Züge jeder
Richtung ihr eigenes Gleis. Ist das eigene Gleis belegt und das andere frei, kann der Zug auf dem anderen angeboten werden
("Linkes Gleis anbieten"), und der Nachbar sieht beim Annehmen, um welches Gleis es geht.

Wo ein Fahrdienstleiter unterwegs ein Signal bedient, gilt die Regel für die Strecke bis zum Signal: Dort kann ein Zug
warten, hinter einem anderen oder an einer Abzweigung.

## Abfahrt ohne Anbieten

Auf einer durchgehend zweigleisigen Strecke können die Fahrdienstleiter an beiden Enden vereinbaren, dass Züge ohne Anbieten und Annehmen abfahren.
Das ist ausgeschaltet, wenn das Treffen es nicht in der `appsettings.json` des Servers einschaltet:

```json
"Dispatching": { "AllowDepartureWithoutRequest": true }
```

- **Jeder der beiden Bahnhöfe kann es vorschlagen,** auf seiner Seite, und der andere nimmt an oder lehnt ab. Es gilt für Züge in beiden Richtungen.
- **Wenn es vereinbart ist,** meldet der Fahrdienstleiter den Zug direkt als **Abgefahren**, sobald er im Bahnhof und sein Gleis frei ist, und der andere
  meldet ihn als **Angekommen**. Weiterhin hat jedes Gleis nur ein Zug zur gleichen Zeit.
- **Auf dem anderen Gleis** wird ein Zug wie sonst angeboten und angenommen, ebenso ein Zug, der unterwegs an der Strecke beginnt.
- **Jeder der beiden kann es widerrufen,** jederzeit, zum Beispiel wenn seine Gleise voll sind. Züge auf der Strecke kommen wie sonst an, die nächsten werden angeboten.

Die Vereinbarung steht im Zugmeldebuch und bleibt bei einem Neustart erhalten. Sie endet, wenn einer der Bahnhöfe auf Abfertigung per Telefon umgestellt wird.

## Bahnhöfe mit Abfertigung per Telefon

Ein Bahnhof, dessen Fahrdienstleiter kein Tablet und keinen Computer hat, wird als **per Telefon abgefertigt**
markiert, auf der Startseite mit dem Kontrollkästchen **Per Telefon**. Die Auswahl bleibt bei einem Neustart erhalten. Der
Fahrdienstleiter am anderen Ende jeder Strecke dorthin übernimmt nach einem Anruf seinen Teil in der App:

- **Einen Zug dorthin schicken:** Ein Zug, der hier beginnt, muss weiterhin besetzt sein. Es wird nichts angefragt:
  Nach dem Anruf nimmt der Fahrdienstleiter den Zug im Namen des Telefonbahnhofs an, meldet ihn ab und meldet seine
  Ankunft, sobald der Telefonbahnhof sie bestätigt hat.
- **Einen Zug von dort annehmen:** Der Telefonbahnhof ruft an, und die Annahme ist die Abfahrerlaubnis: Der Zug ist
  unterwegs, da vom Telefonbahnhof keine Abfahrt gemeldet wird. Der Fahrdienstleiter meldet die Ankunft und bestätigt
  sie per Telefon.
- **Ein Zug nach dem anderen:** Auf einer Strecke zu einem Telefonbahnhof kann kein Zug angenommen werden, solange ein
  anderer angenommen oder zwischen den beiden Bahnhöfen unterwegs ist (bei zweigleisiger Strecke einer je Richtung),
  bis seine Ankunft gemeldet ist.
- Ein Zug, der an einem Telefonbahnhof beginnt, gilt als besetzt; das andere Ende kann ihn ausfallen lassen.
- Mehrere Telefonbahnhöfe können hintereinander oder auf beiden Seiten eines Bahnhofs liegen: Zwischen zwei
  Telefonbahnhöfen meldet niemand die Züge, und der nächste Abschnitt des Zuges wartet nicht auf sie.

## Strecken im Zugleitbetrieb

Im Timetable Planner kann eine Strecke mit unbesetzten Betriebsstellen, meist eine Nebenbahn, von einem **Zugleiter**
betrieben werden: der Triebfahrzeugführer ruft den Zugleiter an jeder Betriebsstelle an, die dieser betreibt.

- **Zwischen zwei Betriebsstellen des Zugleiters** erteilt der Zugleiter nur die Fahrerlaubnis (**Fahrerlaubnis**,
  wenn der Triebfahrzeugführer fragt) und meldet den Zug als **angekommen**, wenn der Triebfahrzeugführer es meldet.
  Ein Zug, der ohne Halt durchfährt, wird in einem Anruf gemeldet: die Fahrerlaubnis weiter meldet auch seine Ankunft.
- **Am Anschlussbahnhof**, zwischen dem Bahnhof, an dem die Strecke beginnt, und der ersten Betriebsstelle des
  Zugleiters, verständigen sich der Fahrdienstleiter und der Zugleiter wie zwei Fahrdienstleiter: einer bietet an, der
  andere nimmt an.
- **Besetzung:** wo ein Dienst an einer Betriebsstelle des Zugleiters beginnt, meldet der Zugleiter den Zug als besetzt;
  spätere Züge desselben Dienstes gelten damit als besetzt.
- Ein Zugleiter **mit eigenem Arbeitsplatz** hat eine eigene Seite unter den Fahrdienstleitern; einer, der auf einem
  besetzten Bahnhof sitzt, arbeitet auf dessen Seite.

## Zugübersicht

Die **Zugübersicht** zeigt, wo jeder aktive Zug ist, auf einem Gleisplan im Stil von EBICOS 900. Ein Zug ist aktiv, sobald
er besetzt ist, bis einige Minuten (Modellzeit) nach der Ankunft an seinem Zielbahnhof (`TrainOverview:MinutesShownAfterArrival`,
normalerweise 10). Er ist entweder an einem Ort oder auf der Strecke zwischen zwei Orten, an denen Fahrdienstleiter ihn
melden: Ein Zug von Gårdsjö nach Rotebro ist zuerst zwischen Gårdsjö und Tjärby und, nachdem er die Abzweigung Tjärby
passiert hat, zwischen Tjärby und Rotebro.

Ein Bahnhof ist ein Kasten mit seinen planmäßigen Gleisen, angeordnet wie im Timetable Planner, aber mit Platz für Zugnummern. Gleise sind
grün, wenn sie für einen Zug freigegeben sind, rot, wo ein Zug ist, und grau, wenn sie frei sind. Die Nummer eines Zuges steht in Grün an
allen Gleisen und Strecken, für die er freigegeben ist, und in Rot dort, wo er ist. Neben dem Gleis stehen die Nummer des Zuges, ein Pfeil in seine Fahrtrichtung und wie viele Minuten er
vor Plan (`+2`, rot), hinter Plan (`−5`, gelb) oder pünktlich (`±0`, grün) ist. Ab einer Stunde stehen Stunden und Minuten (`−1:05`). Der Plan ist so groß, wie das Fenster es zulässt,
und kann mit den Zoomtasten vergrößert werden.
Ist der Plan aus einer Anlagenzeichnung entstanden, in der alle planmäßigen Gleise eines Bahnhofs zugeordnet sind, wird der Bahnhof mit seinen wirklichen Gleisen und Weichen
gezeichnet, und auch der Weg zur Strecke ist grün, wenn ein Zug freigegeben ist. Ein Gleis, das nicht zur Strecke des Zuges führt, ist dann bei der Gleiswahl mit ⚠ markiert.
Zeige auf einen Zug oder tippe ihn an, um sein Unternehmen, seine ganze Bezeichnung und seinen Zielbahnhof zu sehen.
Die Flaggen wählen die Sprache der Übersicht und der Startseite; sonst ist es die des Browsers.

Eine oder mehrere der Fahrplanstrecken können gewählt werden, dann werden nur sie und die Züge auf ihnen gezeigt; die Auswahl
steht in der Adresse der Seite.

## Das Zugmeldebuch

Alles, was die Fahrdienstleiter tun, wird mit der Modellzeit in das Zugmeldebuch eingetragen. Die Seite jedes Bahnhofs verweist auf sein Zugmeldebuch,
mit dem neuesten Eintrag zuerst. Es zeigt auch, wie verspätet jeder Zug ist, unter seiner Zeit auf der Seite des Bahnhofs.

Das Zugmeldebuch wird gespeichert, bevor etwas angezeigt wird. Nach einem Neustart oder Absturz macht der Server deshalb dort weiter, wo er aufgehört hat.
Es ist eine CSV-Datei, `train-register.csv`, im Ordner `State` des Setup-Ordners oder in `DispatchState:Folder`.
Es gehört zu seinem Fahrplan: Mit einem anderen Fahrplan beginnt das Zugmeldebuch von vorn.

## Simulator

Mit `"Clock": { "Source": "Simulator" }` in `appsettings.json` lässt der Server die Züge selbst abfertigen, um die Bahnhofsseiten und die
Zugübersicht ohne Personal an jedem Bahnhof auszuprobieren. Die Uhr läuft `Simulator:Speed` mal schneller als die
Echtzeit, normalerweise 10 (eine Minute dauert dann 6 Sekunden), und die Leertaste in der Konsole des Servers hält sie an und
setzt sie fort. An jedem Bahnhof erledigt ein simulierter Fahrdienstleiter, was nach dem Fahrplan fällig
ist: besetzt Züge, bietet an, nimmt an, lässt abfahren, meldet Signale und Ankünfte, alles im Zugmeldebuch eingetragen. Er
lehnt nie ab, widerruft, streicht oder bricht nie ab, und schickt nie einen Zug gegen einen anderen auf eingleisiger
Strecke oder in einen Blockabschnitt, den ein vorausfahrender Zug nicht verlassen hat.

| Einstellung | Normal | |
|---|---|---|
| `Simulator:Speed` | 10 | Wie viel schneller als Echtzeit die Uhr läuft. |
| `Simulator:StationsLeftToPeople` | keine | Bahnhöfe, mit Kürzel oder Namen, die Menschen abfertigen; der Simulator wartet auf sie. |
| `Simulator:DelayChance` | 0,2 | Die Wahrscheinlichkeit, dass ein Zug verspätet beginnt; die Hälfte, dass er auf einem Abschnitt Zeit verliert. |
| `Simulator:MaxDelayMinutes` | 10 | Höchstens so viele Minuten beginnt ein Zug verspätet; auf der Strecke die Hälfte. |
| `Simulator:FreightEarlyChance` | 0,3 | Die Wahrscheinlichkeit, dass ein Güterzug zu früh beginnt; Reisezüge sind nie zu früh. |
| `Simulator:FreightMaxEarlyMinutes` | 10 | Höchstens so viele Minuten beginnt ein Güterzug zu früh; er bleibt so früh und hält an den Bahnhöfen so lange wie geplant. |
| `Simulator:Seed` | keiner | Derselbe Wert ergibt dieselben Verspätungen. |
| `Simulator:MinutesManningBeforeDeparture` | 15 | Wann ein Zug vor der Abfahrt besetzt wird. |
| `Simulator:MinutesRequestingBeforeDeparture` | 5 | Wann ein Zug angeboten wird, bevor er abfahrbereit ist. |
| `Simulator:MinimumMinutesAtStation` | 1 | Wie lange ein Zug mindestens an einem Bahnhof braucht, auch wenn er nur durchfährt. |
| `Simulator:MinimumMinutesForPassengers` | 2 | Dasselbe für einen Reisezug, der für Fahrgäste hält. |
| `Simulator:MetresForTwoTrains` | 5 | Wie viele Meter ein Bahnhofsgleis für zwei Züge lang sein muss; sonst wechselt der zweite auf ein freies Gleis oder wartet. |

## Die Bibliothek

Die Regeln der Zugabfertigung sind in eigenen .NET-Bibliotheken, auf denen der Server aufbaut. Du kannst sie in einem Programm mit eigener
Benutzeroberfläche, eigenen Daten und eigener Uhr verwenden. Willst du nur eine andere Benutzeroberfläche für den Server machen, schreibe stattdessen einen [Client](Clients/README.md).

| NuGet-Paket | Inhalt |
|---|---|
| [Tellurian.Trains.Dispatch](https://www.nuget.org/packages/Tellurian.Trains.Dispatch) | Die Regeln der Zugabfertigung und der Zustand jedes Zuges |
| [Tellurian.Trains.Dispatch.Data](https://www.nuget.org/packages/Tellurian.Trains.Dispatch.Data) | Fahrpläne aus dem Timetable Planner und XPLN und das Zugmeldebuch in einer Datei. [Mehr](Tellurian.Trains.Dispatch.Data/README.md) |
| [Tellurian.Trains.Dispatch.Diagrams](https://www.nuget.org/packages/Tellurian.Trains.Dispatch.Diagrams) | Der Stil des Gleisplans, EBICOS 900. [Mehr](Tellurian.Trains.Dispatch.Diagrams/README.md) |

Sie erfordern .NET 11.0 oder höher.

### Den Broker verwenden

```csharp
// Erstelle den Broker mit deinen Implementierungen
var broker = new Broker(dataProvider, registerProvider, logger);
await broker.InitAsync();

// Hole einen Bahnhofs-Fahrdienstleiter (Station Dispatcher)
var dispatcher = broker.GetDispatchers()
    .First(d => d.Station.Name == "München");

// Verfügbare Aktionen abfragen
var departureActions = dispatcher.DepartureActions;
var arrivalActions = dispatcher.ArrivalActions;
```

Der Broker ist der zentrale Koordinator. Jeder Bahnhofs-Fahrdienstleiter präsentiert die für diesen Bahnhof relevanten Ankünfte und Abfahrten, mit Aktionen gefiltert auf das, was der Fahrdienstleiter ausführen kann.

`dispatcher.GetArrivals()` und `GetDepartures()` liefern die Zugabschnitte selbst in zeitlicher Reihenfolge, auch solche, für die der Fahrdienstleiter noch keine Aktion hat. `StationDirections` gruppiert die Züge eines Bahnhofs nach Richtung: der Strecke aus dem Bahnhof hinaus, sodass Züge zu verschiedenen Fahrdienstleitern über einen gemeinsamen Abschnitt in derselben Richtung fahren. `section.NeighbourOf(station)` liefert das andere Ende.

`broker.TrainPositionsAt` sagt, wo jeder aktive Zug ist, und `broker.TrackUsesAt`, welches Gleis jeder Zug benutzt.

### Integration

Implementiere diese Schnittstellen zur Integration der Bibliothek:

#### IBrokerDataProvider
Liefert Initialdaten in einer bestimmten Reihenfolge:
1. Betriebsstellen (Bahnhöfe, Signale, Haltepunkte)
2. Streckenabschnitte (physische Infrastruktur)
3. Dispositionsstrecken (logische Routen)
4. Züge
5. Zugfahrplaneinträge (der Fahrplan)

#### ITrainRegisterProvider
Führt [das Zugmeldebuch](#das-zugmeldebuch): jede ausgeführte Handlung, jedes geänderte Gleis und jeden Bahnhof, der auf Abfertigung per
Telefon umgestellt wird (`IBroker.SetDispatchedByPhoneAsync`). Jeder Eintrag wird aufgezeichnet, bevor der Broker ihn ausführt, und der Broker wiederholt sie
der Reihe nach, wenn er wieder startet. `CsvTrainRegisterProvider` speichert das Zugmeldebuch in einer CSV-Datei.

`ICompositeStateProvider`, das den Zustand selbst statt der Handlungen aufzeichnet, kann dem Broker stattdessen übergeben werden.

#### ITime
Die Zeit als Eingabe, unabhängig von einer bestimmten Uhr: Die Uhr meldet jede neue Modellzeit als `ClockTime`, die Tageszeit und ihren Tag: eine Sitzungsnummer, einen Wochentag oder keinen, wenn die Uhr keine Tage verwendet. `DispatchTime` hält die letzte (`IClock.Reading`), und `broker.OperatingTimeFrom(clock.Reading.Time)` entscheidet, welche Züge verspätet sind und welche kommen; ein Wochentag zählt als die Sitzung ab dem Starttag des Fahrplans.

### Das Modell

#### Physische Infrastruktur

**Betriebsstelle** (Operation Place) ist die Basis für alle Orte, an denen Züge verkehren:
- **Station** – Besetzte Orte, an denen Züge für Passagiere oder Fracht halten
- **Signalgesteuerte Stelle** (Signal Controlled Place) – Blocksignale, Ausweichgleise oder Weichen, die von einem Fahrdienstleiter gesteuert werden
- **Andere Stelle** (Other Place) – Einfache Haltepunkte oder unsignalisierte Kreuzungen

Jede Betriebsstelle hat **Bahnhofsgleise** (Station Track), die verfügbare Gleise/Bahnsteige darstellen, mit Eigenschaften für die Anzeigereihenfolge und Bahnsteiglänge (die die Möglichkeit zum Fahrgastwechsel anzeigt).

**Streckenabschnitt** (Track Stretch) repräsentiert die physische Strecke zwischen zwei benachbarten Orten, mit einem oder mehreren Gleisen (eingleisig, zweigleisig usw.). Optionale Eigenschaften umfassen Länge (für grafische Darstellung und Fahrzeitberechnungen) und CSS-Klasse (für UI-Styling).

#### Logische Dispositionsrouten

**Dispositionsstrecke** (Dispatch Stretch) definiert die logische Route zwischen zwei Bahnhöfen. Sie kann mehrere Streckenabschnitte umfassen und zwischenliegende signalgesteuerte Stellen einschließen. Jede Dispositionsstrecke unterstützt bidirektionalen Betrieb durch **Dispositionsstreckenrichtung** (Dispatch Stretch Direction). Eine optionale CSS-Klasseneigenschaft ermöglicht die UI-Styling-Differenzierung zwischen Routen.

#### Züge

- **Zug** (Train) – Identifiziert durch Eisenbahnverkehrsunternehmen und Zugnummer (z.B. "DB ICE 123")
- **Zughaltestelle** (Train Station Call) – Eine geplante Ankunft oder Abfahrt an einem bestimmten Ort und Gleis
- **Zugabschnitt** (Train Section) – Die Fahrt eines Zuges über eine Dispositionsstrecke, vom Abfahrtseintrag zum Ankunftseintrag

### Zustände

#### Zugzustände
```
Planned → Manned → Running → Completed
   ↓         ↓         ↓
Canceled  Canceled  Aborted
```

Ein Zug geht von geplant (Planned) über besetzt (Manned) in Betrieb (Running). Er ist Running ab seiner ersten Abfahrt: Dafür gibt es
keine eigene Aktion. Die Regeln stehen unter [Züge besetzen und ausfallen lassen](#züge-besetzen-und-ausfallen-lassen).

##### Zugzustand rückgängig machen

Fahrdienstleiter können bestimmte Zugzustandsänderungen rückgängig machen, um Fehler zu korrigieren. Das Rückgängigmachen kehrt zu dem Zustand zurück, in dem sich der Zug vor der Änderung befand:

| Aktueller Zustand | Vorheriger Zustand | Rückgängig macht | Anzeigename |
|-------------------|-------------------|------------------|-------------|
| Manned | Planned | Planned | "Besetzt rückgängig" |
| Canceled | Planned | Planned | "Ausfall rückgängig" |
| Canceled | Manned | Manned | "Ausfall rückgängig" |
| Aborted | Running | Running | "Abbruch rückgängig" |

Die Rückgängig-Aktion ist nur unmittelbar nach der Zustandsänderung verfügbar (eine Ebene des Rückgängigmachens). Nach dem Rückgängigmachen kehrt der Zug in seinen vorherigen Zustand zurück, und Rückgängig ist nicht mehr verfügbar, bis eine weitere Zustandsänderung eintritt.

#### Dispositionszustände
```
None → Requested → Accepted → Departed → Arrived
                        ↓
                   Rejected/Revoked
```

Jeder Zugabschnitt verfolgt seinen Dispositionsfortschritt unabhängig, von der ersten Anfrage über Abfahrt bis zur Ankunft.

#### Zugabschnittssequenzierung

Die Reise eines Zuges besteht aus mehreren Zugabschnitten, die über die Eigenschaft `Previous` verknüpft sind:

- **Erster Abschnitt** (`Previous` ist null): Hier sind Zugzustandsaktionen (Manned, Canceled) verfügbar. Ein Zug muss Manned sein, bevor seine erste Abfahrt angefordert werden kann.
- **Nachfolgende Abschnitte**: Dispositionsaktionen sind erst verfügbar, nachdem der vorherige Abschnitt abgefahren ist. Nur die Aborted-Aktion ist für Zugzustandsänderungen verfügbar.

Dies stellt sicher, dass Züge ihre Reise in Reihenfolge durchlaufen - du kannst keine Abfahrt von Bahnhof B anfordern, bevor der Zug Bahnhof A verlassen hat.

### Aktionen

Fahrdienstleiter interagieren durch explizite Aktionen. Die **Aktionszustandsmaschine** (Action State Machine) bestimmt, welche Aktionen basierend auf dem aktuellen Zustand und der Rolle des Fahrdienstleiters gültig sind:

| Aktion | Ausgeführt von | Beschreibung |
|--------|----------------|--------------|
| Request | Abfahrts-Fahrdienstleiter | Anfrage zur Abfahrt von Zügen |
| Accept/Reject | Ankunfts-Fahrdienstleiter | Antwort auf die Anfrage zur Abfahrt des Zuges |
| Revoke | Beide Fahrdienstleiter | Eine akzeptierte Anfrage stornieren (vor der Abfahrt) |
| Depart | Abfahrts-Fahrdienstleiter | Zug verlässt den Bahnhof |
| Pass | Kontrollpunkt-Fahrdienstleiter | Bestätigt, dass der Zug ein Signal passiert hat |
| Arrive | Ankunfts-Fahrdienstleiter | Der Zug erreicht den nächsten Bahnhof |

Jeder Fahrdienstleiter sieht nur die Aktionen, zu deren Ausführung er berechtigt ist.

### Kapazität

Die Bibliothek erzwingt Kapazitätsbeschränkungen auf Streckenabschnittsebene:

- **Gleisverfügbarkeit** – Jedes physische Gleis kann nur von einem Zug gleichzeitig belegt werden
- **Richtungskonflikte** – Auf eingleisigen Strecken werden Gegenfahrten blockiert
- **Blockabschnitte** – Signalgesteuerte Stellen unterteilen Strecken in Blöcke, was mehrere Züge mit sicherem Abstand ermöglicht

Wenn ein Zug abfährt, belegt er den ersten Streckenabschnitt. Wenn er jeden Kontrollpunkt passiert, rückt er zum nächsten Abschnitt vor und gibt den vorherigen für nachfolgende Züge frei.

## Lizenz

GPL-3.0
