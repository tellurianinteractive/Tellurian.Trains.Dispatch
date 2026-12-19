# Tellurian.Trains.Dispatch

Et moderne .NET-bibliotek for togledning mellom stasjoner på en modelljernbane.

> **Vil du skrive din egen klient?** Alt du trenger, er i mappen [Clients](Clients) (på engelsk): en veiledning, beskrivelsen av webtjenesten (OpenAPI) og et eksempel som virker.

## Hvorfor dette biblioteket?

Å kjøre en realistisk trafikkøkt på en modelljernbane krever koordinering mellom flere togledere. Dette biblioteket tilbyr:

- **Realistisk togledningsflyt** modellert etter virkelig jernbanedrift
- **Kapasitetshåndtering** for enkeltsporede og dobbeltsporede strekninger
- **Mellomliggende kontrollpunkter** for blokksignaler, kryssingsspor og kryss
- **Regelstyrte handlinger** som sikrer at kun gyldige operasjoner er tilgjengelige
- **Fleksibel integrasjon** med valgfritt brukergrensesnitt, datalagring og tidsstyring

Biblioteket håndterer den komplekse logikken for togledning, slik at du kan fokusere på brukeropplevelsen.

## Grunnleggende arkitektur

### Fysisk infrastruktur

**Driftssted** (Operation Place) er basen for alle steder der tog kjører:
- **Stasjon** – Bemannede steder der tog stopper for passasjerer eller gods
- **Signalstyrt sted** (Signal Controlled Place) – Blokksignaler, kryssingsspor eller kryss som styres av en togleder
- **Annet sted** (Other Place) – Enkle holdeplasser eller usignaliserte kryss

Hvert driftssted har ett eller flere **spor** (Station Track) som representerer tilgjengelige spor/plattformer, med egenskaper for visningsrekkefølge og plattformlengde (som indikerer mulighet for passasjerutveksling).

**Sporstrekning** (Track Stretch) representerer den fysiske banen mellom to tilstøtende steder, med ett eller flere spor (enkeltspor, dobbeltspor osv.). Valgfrie egenskaper inkluderer lengde (for grafisk visning og kjøretidsberegninger) og CSS-klasse (for UI-styling).

### Logiske togruter

**Togledningsstrekning** (Dispatch Stretch) definerer den logiske ruten mellom to stasjoner. Den kan strekke seg over flere sporstrekninger og inkludere mellomliggende signalstyrte steder. Hver togledningsstrekning støtter toveis drift gjennom **togledningsstrekningsretning** (Dispatch Stretch Direction). En valgfri CSS-klasseegenskap muliggjør UI-styling for å skille mellom ulike ruter.

### Tog

- **Tog** (Train) – Identifiseres av trafikkselskap og tognummer (f.eks. "NSB IC 123")
- **Togopphold** (Train Station Call) – En planlagt ankomst eller avgang ved et spesifikt sted og spor
- **Togseksjon** (Train Section) – Et togs bevegelse over en togledningsstrekning, fra avgangsanrop til ankomstanrop

## Tilstandsmaskiner

### Togtilstander
```
Planned → Manned → Running → Completed
   ↓        ↓         ↓
Canceled Canceled  Aborted
```

Et tog går fra planlagt (Planned) når toget er bemannet (Manned), og etter avgang i drift (Running), og deretter enten fullføres normalt eller avbrytes. Et tog kan innstilles før det begynner å kjøre (fra Planned eller Manned-tilstand).

**Merk:**
- Handlingene Manned og Canceled er kun tilgjengelige på den første togseksjonen av et togs reise
- Et tog som starter et sted uten togekspeditør etter et tidligere tog i samme lokførertjeneste samme dag, bemannes ikke for seg, men regnes som bemannet (Manned) når tjenesten er bemannet; på en stasjon med togekspeditør kontrolleres bemanningen igjen, i tilfelle føreren har glemt å bla om i tjenesten
- Innstilles et tog til et sted uten togekspeditør, innstilles også tjenestens returtog derfra, bare for den økten; angres innstillingen, kommer returtoget tilbake, og returtoget kan også gjenopprettes for seg
- På etterfølgende seksjoner er kun Aborted-handlingen tilgjengelig (når Running), for togekspeditøren der toget avgår i seksjonen ("innstill toget herfra"), altså aldri på endestasjonen
- Et tog blir automatisk **Running** når et tog avgår fra første stasjon - det finnes ingen eksplisitt "Running"-handling

#### Angre togtilstand

Togledere kan angre visse togtilstandsendringer for å korrigere feil. Angringen gjenoppretter tilstanden toget var i før endringen:

| Nåværende tilstand | Forrige tilstand | Angrer til | Visningsnavn |
|--------------------|------------------|------------|--------------|
| Manned | Planned | Planned | "Angre bemannet" |
| Canceled | Planned | Planned | "Angre innstilt" |
| Canceled | Manned | Manned | "Angre innstilt" |
| Aborted | Running | Running | "Angre avbrutt" |

Angre-handlingen er kun tilgjengelig umiddelbart etter tilstandsendringen (ett nivå av angre). Når det er angret, går toget tilbake til sin forrige tilstand, og angre er ikke lenger tilgjengelig før en ny tilstandsendring skjer.

### Togledningstilstander
```
None → Requested → Accepted → Departed → Arrived
                        ↓
                   Rejected/Revoked
```

Hver togseksjon sporer sin togledningsfremdrift uavhengig, fra første forespørsel gjennom avgang og ankomst.

### Togseksjonssekvensering

Et togs reise består av flere togseksjoner koblet via egenskapen `Previous`:

- **Første seksjon** har ingen foregående seksjon: Det er her togtilstandshandlinger (Manned, Canceled) er tilgjengelige. Et tog må være Manned før dets første avgang kan forespørres.
- **Etterfølgende seksjoner**: Togledningshandlinger er kun tilgjengelige etter at foregående seksjon har avgått. Kun Aborted-handlingen er tilgjengelig for togtilstandsendringer.

Dette sikrer at tog beveger seg gjennom sin reise i sekvens - du kan ikke forespørre avgang fra stasjon B før toget har forlatt stasjon A.

## Handlingsbasert togledning

Togledere samhandler gjennom eksplisitte handlinger. **Handlingstilstandsmaskinen** (Action State Machine) avgjør hvilke handlinger som er gyldige basert på nåværende tilstand og toglederens rolle:

| Handling | Utføres av | Beskrivelse |
|----------|------------|-------------|
| Request | Avgangstogleder | Forespør tillatelse til togavgang |
| Accept/Reject | Ankomsttogleder | Svarer på togledningsforespørsel |
| Revoke | Begge togledere | Kansellerer en akseptert forespørsel (før avgang) |
| Depart | Avgangstogleder | Toget forlater stasjonen |
| Pass | Kontrollpunktstogleder | Bekrefter at toget har passert et signal |
| Arrive | Ankomsttogleder | Toget har ankommet til neste stasjon |

Hver togleder ser kun de handlingene de er autorisert til å utføre.

## Hvem som har linjen

Ett tog om gangen har hvert spor på linjen, fra det bes om til det har forlatt det. Imens kan ingen andre tog bes om for det
sporet: stasjonens side forteller hvilket tog som har det. På dobbeltspor har togene i hver retning sitt eget spor. Når
togets eget spor er opptatt og det andre er ledig, kan det bes om på det andre ("Be om venstre spor"), og nabostasjonen ser
hvilket spor det gjelder når den godtar.

Der en togekspeditør styrer et signal underveis, gjelder regelen linjen fram til signalet: der kan et tog vente, bak et annet
eller ved en forgrening.

## Stasjoner som klareres per telefon

En stasjon der toglederen ikke har nettbrett eller datamaskin, markeres som **klareres per telefon** (på startsiden,
eller med `IBroker.SetDispatchedByPhoneAsync`; beholdes ved omstart). Toglederen i den andre enden av hver strekning
dit gjør dens del i appen, etter en telefonsamtale:

- **Sende et tog dit:** et tog som starter her, må fortsatt være bemannet. Det bes ikke om noe: etter samtalen tar
  toglederen imot toget på vegne av telefonstasjonen, markerer det som avgått, og som ankommet når telefonstasjonen har
  bekreftet ankomsten.
- **Ta imot et tog derfra:** telefonstasjonen ringer, og å ta imot toget er klarsignalet: det er på vei, siden ingen
  avgang markeres fra telefonstasjonen. Toglederen markerer det som ankommet og bekrefter det per telefon.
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
Flaggene velger språk for oversikten og startsiden; ellers er det nettleserens.

Én eller flere av rutestrekningene kan velges, og da vises bare de og togene på dem; valget står i sidens adresse. I
biblioteket gir `broker.TrainPositionsAt` posisjonene og `broker.TrackUsesAt` sporene som brukes.

## Simulator

Med `"Clock": { "Source": "Simulator" }` ekspederer serveren selv, så stasjonssidene og togoversikten kan prøves uten folk
på hver stasjon. Klokken går `Simulator:Speed` ganger raskere enn virkelig tid, normalt 10 (ett minutt er da 6 sekunder),
og mellomrom i serverens konsoll pauser og gjenopptar den. På hver stasjon gjør en simulert togekspeditør det som er
tid for etter ruteplanen: bemanner tog, ber om, aksepterer, avsender, passerer signaler og melder ankomster, alt ført inn
i togregisteret. Den avviser, tilbakekaller, innstiller og avbryter aldri, og sender aldri et tog mot et annet på enkeltspor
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

## Kapasitetshåndtering

Biblioteket håndhever kapasitetsbegrensninger på sporstrekningsnivå:

- **Sportilgjengelighet** – Hvert fysisk spor kan kun oppta ett tog om gangen
- **Retningskonflikter** – På enkeltspor blokkeres motgående bevegelser
- **Blokkseksjoner** – Signalstyrte steder deler opp strekninger i blokker, noe som muliggjør flere tog med sikre avstander

Når et tog avgår, opptar det den første sporseksjonen. Når det passerer hvert kontrollpunkt, avanserer det til neste seksjon og frigjør den forrige for etterfølgende tog.

## Integrasjon

Implementer disse grensesnittene for å integrere biblioteket:

### IBrokerDataProvider
Leverer initialdata i en spesifikk rekkefølge:
1. Driftssteder (stasjoner, signaler, holdeplasser)
2. Sporstrekninger (fysisk infrastruktur)
3. Togledningsstrekninger (logiske ruter)
4. Tog
5. Togstasjonsanrop (rutetabellen)

### ITrainRegisterProvider
Holder togjournalen: hver handling som gjøres, og hver stasjon som settes til klarering per telefon, med hurtigtiden
da det skjedde. Hver post registreres før brokeren utfører den, og når serveren startes igjen, spilles journalen av i
rekkefølge, slik at hvert togs og hver strekningsdels tilstand kommer tilbake, og en omstart eller et krasj fortsetter
der det slapp. Serveren lagrer den i en CSV-fil (`CsvTrainRegisterProvider`, `train-register.csv` i mappen `State` i
oppsettmappen, eller `DispatchState:Folder`). Hver stasjons side lenker til dens journal, den siste posten først. En
journal registrert for en annen ruteplan spilles ikke av; lastes en ny plan inn, begynner man på nytt. Tidene for
avganger og ankomster i den viser også hvor mange minutter forsinket hvert tog er, under dets tid på stasjonens side.

`ICompositeStateProvider`, som registrerer selve tilstanden i stedet for handlingene, kan fortsatt gis til brokeren i
stedet.

### ITime
Tiden som inndata, uavhengig av en bestemt klokke: klokken rapporterer hver ny hurtigtid som en `ClockTime`, tiden på døgnet og dens dag: et øktnummer, en ukedag eller ingen når klokken ikke bruker dager. `DispatchTime` holder den siste (`IClock.Reading`), og `broker.OperatingTimeFrom(clock.Reading.Time)` avgjør hvilke tog som er forsinket og hvilke som kommer; en ukedag regnes som økten fra ruteplanens startdag.

## Kom i gang

```csharp
// Opprett broker med dine implementasjoner
var broker = new Broker(dataProvider, registerProvider, logger);
await broker.InitAsync();

// Hent en stasjonstogleder (Station Dispatcher)
var dispatcher = broker.GetDispatchers()
    .First(d => d.Station.Name == "Oslo");

// Forespør tilgjengelige handlinger
var departureActions = dispatcher.DepartureActions;
var arrivalActions = dispatcher.ArrivalActions;
```

Broker er den sentrale koordinatoren. Hver stasjonstogleder presenterer ankomster og avganger relevante for den stasjonen, med handlinger filtrert til hva toglederen kan utføre.

`dispatcher.GetArrivals()` og `GetDepartures()` gir selve togseksjonene i tidsrekkefølge, også dem toglederen ennå ikke har noen handling for. `StationDirections` grupperer en stasjons tog etter retning: strekningen ut fra stasjonen, slik at tog til ulike togledere over en felles strekning går i samme retning. `section.NeighbourOf(station)` gir den andre enden.

## Krav

- .NET 11.0 eller nyere
- Microsoft.Extensions.DependencyInjection (valgfritt, for DI-integrasjon)

## Lisens

GPL-3.0
