# Tellurian.Trains.Dispatch

Eine moderne .NET-Bibliothek für die Zugdisposition zwischen Bahnhöfen auf einer Modelleisenbahn.

> **Möchtest du einen eigenen Client schreiben?** Alles, was du brauchst, ist im Ordner [Clients](Clients) (auf Englisch): eine Anleitung, die Beschreibung des Webdienstes (OpenAPI) und ein funktionierendes Beispiel.

## Warum diese Bibliothek?

Der Betrieb einer realistischen Fahrsession auf einer Modelleisenbahn erfordert die Koordination zwischen mehreren Fahrdienstleitern. Diese Bibliothek bietet:

- **Realistischer Dispositionsablauf** nach dem Vorbild des echten Eisenbahnbetriebs
- **Kapazitätsmanagement** für eingleisige und zweigleisige Streckenabschnitte
- **Zwischenkontrollpunkte** für Blocksignale, Ausweichgleise und Weichen
- **Regelbasierte Aktionen** die sicherstellen, dass nur gültige Operationen verfügbar sind
- **Flexible Integration** mit Ihrer Wahl an Benutzeroberfläche, Persistenz und Zeitmanagement

Die Bibliothek übernimmt die komplexe Logik der Zugdisposition, sodass Sie sich auf die Benutzererfahrung konzentrieren können.

## Grundarchitektur

### Physische Infrastruktur

**Betriebsstelle** (Operation Place) ist die Basis für alle Orte, an denen Züge verkehren:
- **Station** – Besetzte Orte, an denen Züge für Passagiere oder Fracht halten
- **Signalgesteuerte Stelle** (Signal Controlled Place) – Blocksignale, Ausweichgleise oder Weichen, die von einem Fahrdienstleiter gesteuert werden
- **Andere Stelle** (Other Place) – Einfache Haltepunkte oder unsignalisierte Kreuzungen

Jede Betriebsstelle hat **Bahnhofsgleise** (Station Track), die verfügbare Gleise/Bahnsteige darstellen, mit Eigenschaften für die Anzeigereihenfolge und Bahnsteiglänge (die die Möglichkeit zum Fahrgastwechsel anzeigt).

**Streckenabschnitt** (Track Stretch) repräsentiert die physische Strecke zwischen zwei benachbarten Orten, mit einem oder mehreren Gleisen (eingleisig, zweigleisig usw.). Optionale Eigenschaften umfassen Länge (für grafische Darstellung und Fahrzeitberechnungen) und CSS-Klasse (für UI-Styling).

### Logische Dispositionsrouten

**Dispositionsstrecke** (Dispatch Stretch) definiert die logische Route zwischen zwei Bahnhöfen. Sie kann mehrere Streckenabschnitte umfassen und zwischenliegende signalgesteuerte Stellen einschließen. Jede Dispositionsstrecke unterstützt bidirektionalen Betrieb durch **Dispositionsstreckenrichtung** (Dispatch Stretch Direction). Eine optionale CSS-Klasseneigenschaft ermöglicht die UI-Styling-Differenzierung zwischen Routen.

### Züge

- **Zug** (Train) – Identifiziert durch Eisenbahnverkehrsunternehmen und Zugnummer (z.B. "DB ICE 123")
- **Zughaltestelle** (Train Station Call) – Eine geplante Ankunft oder Abfahrt an einem bestimmten Ort und Gleis
- **Zugabschnitt** (Train Section) – Die Fahrt eines Zuges über eine Dispositionsstrecke, vom Abfahrtseintrag zum Ankunftseintrag

## Zustandsmaschinen

### Zugzustände
```
Planned → Manned → Running → Completed
   ↓         ↓         ↓
Canceled  Canceled  Aborted
```

Ein Zug schreitet von geplant (Planned) über Personalbesetzung (Manned) zum aktiven Betrieb (Running) voran und wird dann entweder normal abgeschlossen oder abgebrochen. Ein Zug kann storniert werden, bevor er zu fahren beginnt (aus dem Planned- oder Manned-Zustand).

**Hinweis:**
- Die Aktionen Manned und Canceled sind nur im ersten Zugabschnitt der Zugreise verfügbar
- Ein Zug, der an einem Ort ohne Fahrdienstleiter nach einem früheren Zug desselben Triebfahrzeugführerdienstes am selben Tag beginnt, wird nicht für sich besetzt, sondern gilt als besetzt (Manned), sobald der Dienst besetzt ist; an einem Bahnhof mit Fahrdienstleiter wird die Besetzung erneut geprüft, falls der Triebfahrzeugführer vergessen hat, im Dienst umzublättern
- Wird ein Zug zu einem Ort ohne Fahrdienstleiter storniert, wird auch der Rückzug des Dienstes von dort storniert, nur für diese Sitzung; wird die Stornierung rückgängig gemacht, kommt der Rückzug zurück, und er kann auch für sich zurückgeholt werden
- In nachfolgenden Abschnitten ist nur die Aborted-Aktion verfügbar (wenn Running), für den Fahrdienstleiter, von dem der Zug im Abschnitt abfährt ("Zug ab hier ausfallen lassen"), also nie an seinem Zielbahnhof
- **Der Running-Zustand wird implizit gesetzt**, wenn ein Zug abfährt - es gibt keine explizite "Running"-Aktion

#### Zugzustand rückgängig machen

Fahrdienstleiter können bestimmte Zugzustandsänderungen rückgängig machen, um Fehler zu korrigieren. Das Rückgängigmachen kehrt zu dem Zustand zurück, in dem sich der Zug vor der Änderung befand:

| Aktueller Zustand | Vorheriger Zustand | Rückgängig macht | Anzeigename |
|-------------------|-------------------|------------------|-------------|
| Manned | Planned | Planned | "Undo Manned" |
| Canceled | Planned | Planned | "Undo Canceled" |
| Canceled | Manned | Manned | "Undo Canceled" |
| Aborted | Running | Running | "Undo Aborted" |

Die Rückgängig-Aktion ist nur unmittelbar nach der Zustandsänderung verfügbar (eine Ebene des Rückgängigmachens). Nach dem Rückgängigmachen kehrt der Zug in seinen vorherigen Zustand zurück, und Rückgängig ist nicht mehr verfügbar, bis eine weitere Zustandsänderung eintritt.

### Dispositionszustände
```
None → Requested → Accepted → Departed → Arrived
                        ↓
                   Rejected/Revoked
```

Jeder Zugabschnitt verfolgt seinen Dispositionsfortschritt unabhängig, von der ersten Anfrage über Abfahrt bis zur Ankunft.

### Zugabschnittssequenzierung

Die Reise eines Zuges besteht aus mehreren Zugabschnitten, die über die Eigenschaft `Previous` verknüpft sind:

- **Erster Abschnitt** (`Previous` ist null): Hier sind Zugzustandsaktionen (Manned, Canceled) verfügbar. Ein Zug muss Manned sein, bevor seine erste Abfahrt angefordert werden kann.
- **Nachfolgende Abschnitte**: Dispositionsaktionen sind erst verfügbar, nachdem der vorherige Abschnitt abgefahren ist. Nur die Aborted-Aktion ist für Zugzustandsänderungen verfügbar.

Dies stellt sicher, dass Züge ihre Reise in Reihenfolge durchlaufen - Sie können keine Abfahrt von Bahnhof B anfordern, bevor der Zug Bahnhof A verlassen hat.

## Aktionsbasierte Disposition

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

## Wer die Strecke hat

Jedes Streckengleis hat immer nur ein Zug, vom Anbieten bis er es verlassen hat. So lange kann kein anderer Zug für dieses
Gleis angeboten werden: Die Seite des Bahnhofs sagt, welcher Zug es hat. Auf zweigleisiger Strecke haben die Züge jeder
Richtung ihr eigenes Gleis. Ist das eigene Gleis belegt und das andere frei, kann der Zug auf dem anderen angeboten werden
("Linkes Gleis anbieten"), und der Nachbar sieht beim Annehmen, um welches Gleis es geht.

Wo ein Fahrdienstleiter unterwegs ein Signal bedient, gilt die Regel für die Strecke bis zum Signal: Dort kann ein Zug
warten, hinter einem anderen oder an einer Abzweigung.

## Bahnhöfe mit Abfertigung per Telefon

Ein Bahnhof, dessen Fahrdienstleiter kein Tablet und keinen Computer hat, wird als **per Telefon abgefertigt**
markiert (auf der Startseite oder mit `IBroker.SetDispatchedByPhoneAsync`; bleibt bei einem Neustart erhalten). Der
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
Zeige auf einen Zug oder tippe ihn an, um sein Unternehmen, seine ganze Bezeichnung und seinen Zielbahnhof zu sehen.
Die Flaggen wählen die Sprache der Übersicht und der Startseite; sonst ist es die des Browsers.

Eine oder mehrere der Fahrplanstrecken können gewählt werden, dann werden nur sie und die Züge auf ihnen gezeigt; die Auswahl
steht in der Adresse der Seite. In der Bibliothek liefert `broker.TrainPositionsAt` die Positionen und `broker.TrackUsesAt`
die benutzten Gleise.

## Simulator

Mit `"Clock": { "Source": "Simulator" }` lässt der Server die Züge selbst abfertigen, um die Bahnhofsseiten und die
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

## Kapazitätsmanagement

Die Bibliothek erzwingt Kapazitätsbeschränkungen auf Streckenabschnittsebene:

- **Gleisverfügbarkeit** – Jedes physische Gleis kann nur von einem Zug gleichzeitig belegt werden
- **Richtungskonflikte** – Auf eingleisigen Strecken werden Gegenfahrten blockiert
- **Blockabschnitte** – Signalgesteuerte Stellen unterteilen Strecken in Blöcke, was mehrere Züge mit sicherem Abstand ermöglicht

Wenn ein Zug abfährt, belegt er den ersten Streckenabschnitt. Wenn er jeden Kontrollpunkt passiert, rückt er zum nächsten Abschnitt vor und gibt den vorherigen für nachfolgende Züge frei.

## Integration

Implementieren Sie diese Schnittstellen zur Integration der Bibliothek:

### IBrokerDataProvider
Liefert Initialdaten in einer bestimmten Reihenfolge:
1. Betriebsstellen (Bahnhöfe, Signale, Haltepunkte)
2. Streckenabschnitte (physische Infrastruktur)
3. Dispositionsstrecken (logische Routen)
4. Züge
5. Zugfahrplaneinträge (der Fahrplan)

### ITrainRegisterProvider
Führt das Zugmeldebuch: jede ausgeführte Handlung und jeden Bahnhof, der auf Abfertigung per Telefon umgestellt wird,
mit der Modellzeit, zu der es geschah. Jeder Eintrag wird aufgezeichnet, bevor der Broker ihn ausführt, und beim
erneuten Start des Servers wird das Zugmeldebuch der Reihe nach wiederholt, sodass der Zustand jedes Zuges und jedes
Abschnitts zurückkehrt und ein Neustart oder Absturz dort weitermacht, wo er aufgehört hat. Der Server speichert es in
einer CSV-Datei (`CsvTrainRegisterProvider`, `train-register.csv` im Ordner `State` des Setup-Ordners, oder
`DispatchState:Folder`). Die Seite jedes Bahnhofs verweist auf sein Zugmeldebuch, den neuesten Eintrag zuerst. Ein für
einen anderen Fahrplan aufgezeichnetes Zugmeldebuch wird nicht wiederholt; mit einem neu geladenen Plan beginnt alles
von vorn. Die Zeiten der Abfahrten und Ankünfte darin zeigen auch, wie viele Minuten jeder Zug verspätet ist, unter
seiner Zeit auf der Seite des Bahnhofs.

`ICompositeStateProvider`, das den Zustand selbst statt der Handlungen aufzeichnet, kann dem Broker weiterhin
stattdessen übergeben werden.

### ITime
Die Zeit als Eingabe, unabhängig von einer bestimmten Uhr: Die Uhr meldet jede neue Modellzeit als `ClockTime`, die Tageszeit und ihren Tag: eine Sitzungsnummer, einen Wochentag oder keinen, wenn die Uhr keine Tage verwendet. `DispatchTime` hält die letzte (`IClock.Reading`), und `broker.OperatingTimeFrom(clock.Reading.Time)` entscheidet, welche Züge verspätet sind und welche kommen; ein Wochentag zählt als die Sitzung ab dem Starttag des Fahrplans.

## Erste Schritte

```csharp
// Erstellen Sie den Broker mit Ihren Implementierungen
var broker = new Broker(dataProvider, registerProvider, logger);
await broker.InitAsync();

// Holen Sie einen Bahnhofs-Fahrdienstleiter (Station Dispatcher)
var dispatcher = broker.GetDispatchers()
    .First(d => d.Station.Name == "München");

// Verfügbare Aktionen abfragen
var departureActions = dispatcher.DepartureActions;
var arrivalActions = dispatcher.ArrivalActions;
```

Der Broker ist der zentrale Koordinator. Jeder Bahnhofs-Fahrdienstleiter präsentiert die für diesen Bahnhof relevanten Ankünfte und Abfahrten, mit Aktionen gefiltert auf das, was der Fahrdienstleiter ausführen kann.

`dispatcher.GetArrivals()` und `GetDepartures()` liefern die Zugabschnitte selbst in zeitlicher Reihenfolge, auch solche, für die der Fahrdienstleiter noch keine Aktion hat. `StationDirections` gruppiert die Züge eines Bahnhofs nach Richtung: der Strecke aus dem Bahnhof hinaus, sodass Züge zu verschiedenen Fahrdienstleitern über einen gemeinsamen Abschnitt in derselben Richtung fahren. `section.NeighbourOf(station)` liefert das andere Ende.

## Anforderungen

- .NET 11.0 oder höher
- Microsoft.Extensions.DependencyInjection (optional, für DI-Integration)

## Lizenz

GPL-3.0
