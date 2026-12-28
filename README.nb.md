# Train Dispatch

Train Dispatch er en app for togekspedisjon på en modelljernbane, som på den virkelige. Hver togekspeditør har et nettbrett eller en
datamaskin som viser stasjonens tog, og togekspeditørene ber om, godtar og melder tog til hverandre med et trykk i stedet for per
telefon. Appen er laget for trafikkspill med ruteplan og hurtigklokke, for eksempel på modultreff.
En strekning med ubemannede driftssteder, for eksempel en sidebane, kan betjenes av en **togleder**, som klarerer alle togene der mens førerne ringer inn.

Serveren kjører på én datamaskin i anleggets nettverk. Togekspeditørene trenger bare en nettleser.

> **På andre språk:** [English](README.md) | [Dansk](README.da.md) | [Deutsch](README.de.md) | [Svenska](README.sv.md)

## Det viktigste

- **En side for hver stasjon**, med ankommende og avgående tog og knapper bare for det togekspeditøren kan gjøre akkurat nå.
  Den oppdateres av seg selv når en annen togekspeditør gjør noe, og markerer forsinkede tog.
- **Sikker trafikk på linjen:** ett tog om gangen på hvert spor, på enkeltspor og dobbeltspor, med signaler og forgreninger underveis.
- **En togoversikt** som viser hvor hvert tog er, på en sporplan i stil med en virkelig fjernstyringssentral.
- **Din ruteplan**, lest inn fra en planfil lagret i Timetable Planner.
- **Din klokke:** appen følger Tellurian Fastclock, så hver stasjon ser hva som er forsinket og hva som kommer som det neste.
- **Togleder:** én person betjener en hel strekning med ubemannede driftssteder, og gir førerne tillatelse når de ringer. [Mer](#strekninger-som-betjenes-av-en-togleder)
- **Stasjoner uten nettbrett** klareres per telefon, sammen med dem som har et.
- **En togjournal** over alt som gjøres. Etter en omstart fortsetter serveren der den slapp.
- **En simulator** som ekspederer stasjonene selv, så du kan prøve appen alene.
- **Fem språk:** dansk, engelsk, norsk, svensk og tysk. Hver stasjons side er på stasjonens eget språk.
- **Åpen for andre klienter:** en webtjeneste for egne paneler, apper og andre systemer.

## Kom i gang

1. Last ned serveren for din datamaskin fra [utgivelsene](https://github.com/tellurianinteractive/Tellurian.Trains.Dispatch/releases).
   Det finnes nedlastinger for Windows, Linux og Raspberry Pi. Du trenger ikke å installere .NET.
2. Pakk den ut i en egen mappe, og start `Tellurian.Trains.Dispatch.Server` fra en terminal **i den mappen**.
3. Åpne `http://localhost` i en nettleser. Første gang ber siden om planfilen og klokkens adresse og navn.
4. Åpne `http://<serverdatamaskinens adresse>` på nettbrettet til hver togekspeditør, og velg stasjonen.

Serveren bruker port 80. Hvis porten er opptatt, eller krever en egen rettighet som på Linux, se
[Running the server](Tellurian.Trains.Dispatch.Server/README.md#running-the-server) (på engelsk).

**For å prøve uten anlegg eller klokke** starter du serveren med [simulatoren](#simulator).
[Klientveiledningen](Clients/README.md#install-and-start-the-server) (på engelsk) viser hvordan, trinn for trinn, med en testplan du kan laste ned.

## Mer dokumentasjon

| Dokument | Om |
|---|---|
| [Serveren](Tellurian.Trains.Dispatch.Server/README.md) (på engelsk) | Alle innstillinger, klokker, kilder for ruteplanen, stasjonssidene i detalj og webtjenesten |
| [Klienter](Clients/README.md) (på engelsk) | Å skrive din egen klient: en veiledning, OpenAPI-beskrivelsen og et eksempel som virker |
| [Versjonsnyheter](RELEASENOTES.md) (på engelsk) | Hva som er nytt i hver versjon |
| [Biblioteket](#biblioteket) | Å bruke reglene for togekspedisjon i ditt eget .NET-program |

## Slik ekspederes et tog

To togekspeditører samarbeider om å kjøre et tog fra stasjon A til stasjon B:

| Trinn | Hvem | Knapp | Betydning |
|---|---|---|---|
| 1 | A | **Be om** | Får jeg sende toget? |
| 2 | B | **Godta** eller **Avvis** | Ja, eller ikke nå |
| 3 | A | **Avgått** | Toget har avgått |
| 4 | B | **Ankommet** | Toget er her |

- På togets første stasjon markerer togekspeditøren først toget som **Bemannet**, når det har føreren sin.
- Til toget har avgått, kan en godtatt forespørsel tas tilbake med **Tilbakekall**.
- Der det er et signal underveis, markerer togekspeditøren som styrer det, når toget har **Passert** det.
- Togets neste delstrekning kan ekspederes når toget har avgått på den forrige.
- Sporet et tog bruker på en stasjon, kan endres på stasjonens side til toget har ankommet eller avgått.

### Bemanne og innstille tog

- Et tog som starter et sted uten togekspeditør, etter et tidligere tog i samme lokførertjeneste samme dag, regnes som bemannet når
  tjenesten er bemannet. På en stasjon med togekspeditør kontrolleres bemanningen igjen, i tilfelle føreren har glemt å bla om i tjenesten.
- Et tog kan innstilles på sin første stasjon før det kjører. Når det kjører, kan togekspeditøren der det avgår, innstille det derfra.
- Innstilles et tog til et sted uten togekspeditør, innstilles også tjenestens returtog derfra, bare for den økten.
- Den siste bemanningen eller innstillingen kan angres. Angres en innstilling, kommer også returtoget tilbake, og det kan også gjenopprettes for seg.

## Hvem som har linjen

Ett tog om gangen har hvert spor på linjen, fra det bes om til det har forlatt det. Imens kan ingen andre tog bes om for det
sporet: stasjonens side forteller hvilket tog som har det. På dobbeltspor har togene i hver retning sitt eget spor. Når
togets eget spor er opptatt og det andre er ledig, kan det bes om på det andre ("Be om venstre spor"), og nabostasjonen ser
hvilket spor det gjelder når den godtar.

Der en togekspeditør styrer et signal underveis, gjelder regelen linjen fram til signalet: der kan et tog vente, bak et annet
eller ved en forgrening.

## Avgang uten forespørsel

På en linje med dobbeltspor hele veien kan togekspeditørene i begge ender bli enige om at tog går uten å bli bedt om og godtatt.
Det er slått av med mindre treffet slår det på, i serverens `appsettings.json`:

```json
"Dispatching": { "AllowDepartureWithoutRequest": true }
```

- **Begge stasjoner kan foreslå det** på siden sin, og den andre godtar eller avviser. Det gjelder tog i begge retninger.
- **Når de er enige,** markerer togekspeditøren toget som **Avgått** direkte, når det er på stasjonen og sporet er ledig, og den andre
  markerer det som **Ankommet**. Fortsatt har ett tog om gangen hvert spor.
- **På det andre sporet** bes det om toget, og det godtas, som ellers. Det gjelder også et tog som starter på et sted langs linjen.
- **Begge stasjoner kan tilbakekalle det** når som helst, for eksempel når sporene er fulle. Tog på linjen ankommer som ellers, og de neste bes om.

Avtalen står i togjournalen og beholdes ved en omstart. Den opphører når en av stasjonene settes til å klareres per telefon.

## Stasjoner som klareres per telefon

En stasjon der togekspeditøren ikke har nettbrett eller datamaskin, markeres som **klareres per telefon** på startsiden,
med avkrysningsboksen **Per telefon**. Valget beholdes ved omstart. Togekspeditøren i den andre enden av hver strekning
dit gjør dens del i appen, etter en telefonsamtale:

- **Sende et tog dit:** et tog som starter her, må fortsatt være bemannet. Det bes ikke om noe: etter samtalen tar
  togekspeditøren imot toget på vegne av telefonstasjonen, markerer det som avgått, og som ankommet når telefonstasjonen har
  bekreftet ankomsten.
- **Ta imot et tog derfra:** telefonstasjonen ringer, og å ta imot toget er klarsignalet: det er på vei, siden ingen
  avgang markeres fra telefonstasjonen. Togekspeditøren markerer det som ankommet og bekrefter det per telefon.
- **Ett tog om gangen:** på en strekning til en telefonstasjon kan ingen tog tas imot mens et annet er tatt imot eller
  på vei mellom de to stasjonene (på dobbeltspor ett i hver retning), før det er markert som ankommet.
- Et tog som starter ved en telefonstasjon, regnes som bemannet; den andre enden kan innstille det.
- Flere telefonstasjoner kan ligge etter hverandre, eller på begge sider av en stasjon: ingen markerer togene mellom to
  telefonstasjoner, og togets neste delstrekning venter ikke på dem.

## Strekninger som betjenes av en togleder

I Timetable Planner kan en strekning med ubemannede driftssteder, oftest en sidebane, betjenes av en **togleder**
(Zugleitbetrieb): føreren ringer toglederen ved hvert driftssted toglederen betjener.

- **Mellom to av toglederens driftssteder** gir toglederen bare tillatelse (**Får kjøre**, når føreren spør) og
  markerer toget som **ankommet** når føreren melder det. Et tog som kjører rett gjennom et driftssted meldes i én
  samtale: tillatelsen videre markerer også ankomsten der.
- **Ved forbindelsesstasjonen**, mellom stasjonen der strekningen begynner og toglederens første driftssted, avtaler
  stasjonens togekspeditør og toglederen som to togekspeditører: den ene ber om, den andre godtar.
- **Bemanning:** der en førertur begynner ved et av toglederens driftssteder, markerer toglederen toget som bemannet;
  senere tog i samme tur regnes som bemannet med det.
- En togleder **ved eget bord** har sin egen side blant togekspeditørene; en som sitter på en bemannet stasjon,
  arbeider fra stasjonens side.

## Togoversikt

**Togoversikten** viser hvor hvert aktive tog er, på en sporplan i stil med EBICOS 900. Et tog er aktivt fra det bemannes
til noen minutter (hurtigklokketid) etter at det har ankommet endestasjonen (`TrainOverview:MinutesShownAfterArrival`,
normalt 10). Det er enten på et sted eller på linjen mellom to steder der togekspeditører markerer det: et tog fra Gårdsjö
til Rotebro er først mellom Gårdsjö og Tjärby, og når det har passert forgreningen Tjärby, mellom Tjärby og Rotebro.

En stasjon er en boks med de planlagte sporene sine, plassert som i Timetable Planner, men med plass til tognumre. Spor er grønne når de er
klarert for et tog, røde der et tog er, og grå når de er ledige. Nummeret til et tog vises i grønt på
alle spor og linjer det er klarert for, og i rødt der det er. Ved
sporet står togets nummer, en pil i den retningen det kjører, og hvor mange minutter
det er foran ruteplanen (`+2`, rødt), etter den (`−5`, gult) eller i rute (`±0`, grønt). Fra en time vises timer og minutter (`−1:05`). Planen er så stor som
vinduet tillater, og kan forstørres med zoomknappene.
Pek på et tog, eller trykk på det, for å se operatøren, hele identiteten og endestasjonen.
Når planen er laget fra en anleggstegning der alle de planlagte sporene på stasjonen er knyttet, tegnes stasjonen med sine virkelige spor og sporveksler,
og også veien til linjen er grønn for et tog som er klarert. Et spor som ikke fører til togets linje, er da merket med ⚠ der sporet byttes.
Flaggene velger språk for oversikten og startsiden; ellers er det nettleserens.

Én eller flere av rutestrekningene kan velges, og da vises bare de og togene på dem; valget står i sidens adresse.

## Togjournalen

Alt togekspeditørene gjør, føres inn i togjournalen med hurtigklokkens tid da det ble gjort. Hver stasjons side lenker til dens journal,
med den siste posten først. Journalen viser også hvor forsinket hvert tog er, under dets tid på stasjonens side.

Journalen lagres før noe vises, så etter en omstart eller et krasj fortsetter serveren der den slapp.
Den er en CSV-fil, `train-register.csv`, i mappen `State` i oppsettmappen, eller i `DispatchState:Folder`.
Den hører til sin ruteplan: med en annen ruteplan begynner journalen på nytt.

## Simulator

Med `"Clock": { "Source": "Simulator" }` i `appsettings.json` ekspederer serveren selv, så stasjonssidene og togoversikten kan prøves uten folk
på hver stasjon. Klokken går `Simulator:Speed` ganger raskere enn virkelig tid, normalt 10 (ett minutt er da 6 sekunder),
og mellomrom i serverens konsoll pauser og gjenopptar den. På hver stasjon gjør en simulert togekspeditør det som er
tid for etter ruteplanen: bemanner tog, ber om, godtar, avsender, passerer signaler og melder ankomster, alt ført inn
i togjournalen. Den avviser, tilbakekaller, innstiller og avbryter aldri, og sender aldri et tog mot et annet på enkeltspor
eller inn i en blokkstrekning som et tog foran ikke har forlatt.

| Innstilling | Normalt | |
|---|---|---|
| `Simulator:Speed` | 10 | Hvor mange ganger raskere enn virkelig tid klokken går. |
| `Simulator:StationsLeftToPeople` | ingen | Stasjoner, med signatur eller navn, som folk ekspederer; simulatoren venter på dem. |
| `Simulator:DelayChance` | 0,2 | Sjansen for at et tog starter forsinket; halvparten for at det taper tid på en strekning. |
| `Simulator:MaxDelayMinutes` | 10 | Høyst så mange minutter starter et tog forsinket; på strekningen halvparten. |
| `Simulator:FreightEarlyChance` | 0,3 | Sjansen for at et godstog starter før tiden; persontog er aldri før tiden. |
| `Simulator:FreightMaxEarlyMinutes` | 10 | Høyst så mange minutter starter et godstog før tiden; det forblir så tidlig og står sin planlagte tid på stasjonene. |
| `Simulator:Seed` | ingen | Samme verdi gir de samme forsinkelsene. |
| `Simulator:MinutesManningBeforeDeparture` | 15 | Når et tog bemannes før avgang. |
| `Simulator:MinutesRequestingBeforeDeparture` | 5 | Når det bes om et tog før det er klart til avgang. |
| `Simulator:MinimumMinutesAtStation` | 1 | Det minste et tog bruker på en stasjon, også når det bare passerer. |
| `Simulator:MinimumMinutesForPassengers` | 2 | Det samme for et persontog som stopper for passasjerer. |
| `Simulator:MetresForTwoTrains` | 5 | Hvor mange meter et stasjonsspor må være for to tog; ellers bytter det andre til et ledig spor eller venter. |

## Biblioteket

Reglene for togekspedisjon er i egne .NET-biblioteker, som serveren bygger på. Du kan bruke dem i et program med eget
brukergrensesnitt, egne data og egen klokke. Vil du bare lage et annet brukergrensesnitt til serveren, skriv en [klient](Clients/README.md) i stedet.

| NuGet-pakke | Innhold |
|---|---|
| [Tellurian.Trains.Dispatch](https://www.nuget.org/packages/Tellurian.Trains.Dispatch) | Reglene for togekspedisjon og tilstanden til hvert tog |
| [Tellurian.Trains.Dispatch.Data](https://www.nuget.org/packages/Tellurian.Trains.Dispatch.Data) | Ruteplaner fra Timetable Planner og XPLN, og togjournalen i en fil. [Mer](Tellurian.Trains.Dispatch.Data/README.md) |
| [Tellurian.Trains.Dispatch.Diagrams](https://www.nuget.org/packages/Tellurian.Trains.Dispatch.Diagrams) | Sporplanens stil, EBICOS 900. [Mer](Tellurian.Trains.Dispatch.Diagrams/README.md) |

De krever .NET 11.0 eller nyere.

### Bruke brokeren

```csharp
// Opprett broker med dine implementasjoner
var broker = new Broker(dataProvider, registerProvider, logger);
await broker.InitAsync();

// Hent en stasjonstogekspeditør (Station Dispatcher)
var dispatcher = broker.GetDispatchers()
    .First(d => d.Station.Name == "Oslo");

// Forespør tilgjengelige handlinger
var departureActions = dispatcher.DepartureActions;
var arrivalActions = dispatcher.ArrivalActions;
```

Broker er den sentrale koordinatoren. Hver stasjonstogekspeditør presenterer ankomster og avganger relevante for den stasjonen, med handlinger filtrert til hva togekspeditøren kan utføre.

`dispatcher.GetArrivals()` og `GetDepartures()` gir selve togseksjonene i tidsrekkefølge, også dem togekspeditøren ennå ikke har noen handling for. `StationDirections` grupperer en stasjons tog etter retning: strekningen ut fra stasjonen, slik at tog til ulike togekspeditører over en felles strekning går i samme retning. `section.NeighbourOf(station)` gir den andre enden.

`broker.TrainPositionsAt` forteller hvor hvert aktive tog er, og `broker.TrackUsesAt` hvilket spor hvert tog bruker.

### Integrasjon

Implementer disse grensesnittene for å integrere biblioteket:

#### IBrokerDataProvider
Leverer initialdata i en spesifikk rekkefølge:
1. Driftssteder (stasjoner, signaler, holdeplasser)
2. Sporstrekninger (fysisk infrastruktur)
3. Togledningsstrekninger (logiske ruter)
4. Tog
5. Togstasjonsanrop (rutetabellen)

#### ITrainRegisterProvider
Holder [togjournalen](#togjournalen): hver handling som gjøres, hvert endret spor, og hver stasjon som settes til klarering per
telefon (`IBroker.SetDispatchedByPhoneAsync`). Hver post registreres før brokeren utfører den, og brokeren spiller dem av i rekkefølge når den
starter igjen. `CsvTrainRegisterProvider` lagrer journalen i en CSV-fil.

`ICompositeStateProvider`, som registrerer selve tilstanden i stedet for handlingene, kan gis til brokeren i stedet.

#### ITime
Tiden som inndata, uavhengig av en bestemt klokke: klokken rapporterer hver ny hurtigtid som en `ClockTime`, tiden på døgnet og dens dag: et øktnummer, en ukedag eller ingen når klokken ikke bruker dager. `DispatchTime` holder den siste (`IClock.Reading`), og `broker.OperatingTimeFrom(clock.Reading.Time)` avgjør hvilke tog som er forsinket og hvilke som kommer; en ukedag regnes som økten fra ruteplanens startdag.

### Modellen

#### Fysisk infrastruktur

**Driftssted** (Operation Place) er basen for alle steder der tog kjører:
- **Stasjon** – Bemannede steder der tog stopper for passasjerer eller gods
- **Signalstyrt sted** (Signal Controlled Place) – Blokksignaler, kryssingsspor eller kryss som styres av en togekspeditør
- **Annet sted** (Other Place) – Enkle holdeplasser eller usignaliserte kryss

Hvert driftssted har ett eller flere **spor** (Station Track) som representerer tilgjengelige spor/plattformer, med egenskaper for visningsrekkefølge og plattformlengde (som indikerer mulighet for passasjerutveksling).

**Sporstrekning** (Track Stretch) representerer den fysiske banen mellom to tilstøtende steder, med ett eller flere spor (enkeltspor, dobbeltspor osv.). Valgfrie egenskaper inkluderer lengde (for grafisk visning og kjøretidsberegninger) og CSS-klasse (for UI-styling).

#### Logiske togruter

**Togledningsstrekning** (Dispatch Stretch) definerer den logiske ruten mellom to stasjoner. Den kan strekke seg over flere sporstrekninger og inkludere mellomliggende signalstyrte steder. Hver togledningsstrekning støtter toveis drift gjennom **togledningsstrekningsretning** (Dispatch Stretch Direction). En valgfri CSS-klasseegenskap muliggjør UI-styling for å skille mellom ulike ruter.

#### Tog

- **Tog** (Train) – Identifiseres av trafikkselskap og tognummer (f.eks. "NSB IC 123")
- **Togopphold** (Train Station Call) – En planlagt ankomst eller avgang ved et spesifikt sted og spor
- **Togseksjon** (Train Section) – Et togs bevegelse over en togledningsstrekning, fra avgangsanrop til ankomstanrop

### Tilstander

#### Togtilstander
```
Planned → Manned → Running → Completed
   ↓        ↓         ↓
Canceled Canceled  Aborted
```

Et tog går fra planlagt (Planned) til bemannet (Manned) og deretter i drift (Running). Det er Running fra sin første avgang: det finnes
ingen egen handling for det. Reglene er beskrevet i [Bemanne og innstille tog](#bemanne-og-innstille-tog).

##### Angre togtilstand

Togekspeditører kan angre visse togtilstandsendringer for å korrigere feil. Angringen gjenoppretter tilstanden toget var i før endringen:

| Nåværende tilstand | Forrige tilstand | Angrer til | Visningsnavn |
|--------------------|------------------|------------|--------------|
| Manned | Planned | Planned | "Angre bemannet" |
| Canceled | Planned | Planned | "Angre innstilt" |
| Canceled | Manned | Manned | "Angre innstilt" |
| Aborted | Running | Running | "Angre avbrutt" |

Angre-handlingen er kun tilgjengelig umiddelbart etter tilstandsendringen (ett nivå av angre). Når det er angret, går toget tilbake til sin forrige tilstand, og angre er ikke lenger tilgjengelig før en ny tilstandsendring skjer.

#### Togledningstilstander
```
None → Requested → Accepted → Departed → Arrived
                        ↓
                   Rejected/Revoked
```

Hver togseksjon sporer sin togledningsfremdrift uavhengig, fra første forespørsel gjennom avgang og ankomst.

#### Togseksjonssekvensering

Et togs reise består av flere togseksjoner koblet via egenskapen `Previous`:

- **Første seksjon** har ingen foregående seksjon: Det er her togtilstandshandlinger (Manned, Canceled) er tilgjengelige. Et tog må være Manned før dets første avgang kan forespørres.
- **Etterfølgende seksjoner**: Togledningshandlinger er kun tilgjengelige etter at foregående seksjon har avgått. Kun Aborted-handlingen er tilgjengelig for togtilstandsendringer.

Dette sikrer at tog beveger seg gjennom sin reise i sekvens - du kan ikke forespørre avgang fra stasjon B før toget har forlatt stasjon A.

### Handlinger

Togekspeditører samhandler gjennom eksplisitte handlinger. **Handlingstilstandsmaskinen** (Action State Machine) avgjør hvilke handlinger som er gyldige basert på nåværende tilstand og togekspeditørens rolle:

| Handling | Utføres av | Beskrivelse |
|----------|------------|-------------|
| Request | Avgangstogekspeditør | Forespør tillatelse til togavgang |
| Accept/Reject | Ankomsttogekspeditør | Svarer på togledningsforespørsel |
| Revoke | Begge togekspeditører | Kansellerer en akseptert forespørsel (før avgang) |
| Depart | Avgangstogekspeditør | Toget forlater stasjonen |
| Pass | Kontrollpunktstogekspeditør | Bekrefter at toget har passert et signal |
| Arrive | Ankomsttogekspeditør | Toget har ankommet til neste stasjon |

Hver togekspeditør ser kun de handlingene de er autorisert til å utføre.

### Kapasitet

Biblioteket håndhever kapasitetsbegrensninger på sporstrekningsnivå:

- **Sportilgjengelighet** – Hvert fysiske spor kan kun opptas av ett tog om gangen
- **Retningskonflikter** – På enkeltspor blokkeres motgående bevegelser
- **Blokkseksjoner** – Signalstyrte steder deler opp strekninger i blokker, noe som muliggjør flere tog med sikre avstander

Når et tog avgår, opptar det den første sporseksjonen. Når det passerer hvert kontrollpunkt, avanserer det til neste seksjon og frigjør den forrige for etterfølgende tog.

## Lisens

GPL-3.0
