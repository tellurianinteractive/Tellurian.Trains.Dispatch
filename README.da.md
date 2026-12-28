# Train Dispatch

Train Dispatch er en app til togekspedition på en modeljernbane, som på den rigtige. Hver togekspeditør har en tablet eller computer,
der viser stationens tog, og togekspeditørerne anmoder om, godkender og melder tog til hinanden med et tryk i stedet for pr.
telefon. Appen er lavet til trafikspil med køreplan og hurtigur, for eksempel på modultræf.
En strækning med ubemandede driftssteder, for eksempel en sidebane, kan betjenes af en **togleder**, som ekspederer alle dens tog, mens førerne ringer ind.

Serveren kører på én computer på anlæggets netværk. Togekspeditørerne behøver kun en browser.

> **På andre sprog:** [English](README.md) | [Deutsch](README.de.md) | [Norsk](README.nb.md) | [Svenska](README.sv.md)

## Det vigtigste

- **En side for hver station**, med ankommende og afgående tog og knapper kun til det, togekspeditøren kan gøre lige nu.
  Den opdateres af sig selv, når en anden togekspeditør gør noget, og markerer forsinkede tog.
- **Sikker trafik på strækningen:** ét tog ad gangen på hvert spor, på enkeltspor og dobbeltspor, med signaler og forgreninger undervejs.
- **En togoversigt**, der viser, hvor hvert tog er, på en sporplan i stil med en rigtig fjernstyringscentral.
- **Din køreplan**, indlæst fra en planfil gemt i Timetable Planner.
- **Dit ur:** appen følger Tellurian Fastclock, så hver station ser, hvad der er forsinket, og hvad der kommer som det næste.
- **Togleder:** én person betjener en hel strækning med ubemandede driftssteder og giver førerne tilladelse, når de ringer. [Mere](#strækninger-der-betjenes-af-en-togleder)
- **Stationer uden tablet** ekspederes pr. telefon, sammen med dem, der har en.
- **En togjournal** over alt, der gøres. Efter en genstart fortsætter serveren, hvor den slap.
- **En simulator**, der selv ekspederer stationerne, så du kan prøve appen alene.
- **Fem sprog:** dansk, engelsk, norsk, svensk og tysk. Hver stations side er på stationens eget sprog.
- **Åben for andre klienter:** en webtjeneste til dine egne paneler, apps og andre systemer.

## Kom i gang

1. Hent serveren til din computer fra [udgivelserne](https://github.com/tellurianinteractive/Tellurian.Trains.Dispatch/releases).
   Der er udgaver til Windows, Linux og Raspberry Pi. Du behøver ikke installere .NET.
2. Pak den ud i en mappe for sig, og start `Tellurian.Trains.Dispatch.Server` fra en terminal **i den mappe**.
3. Åbn `http://localhost` i en browser. Første gang beder siden om planfilen og urets adresse og navn.
4. Åbn `http://<servercomputerens adresse>` på hver togekspeditørs tablet, og vælg stationen.

Serveren bruger port 80. Hvis porten er optaget eller kræver en særlig rettighed som på Linux, se
[Running the server](Tellurian.Trains.Dispatch.Server/README.md#running-the-server) (på engelsk).

**For at prøve uden anlæg eller ur** starter du serveren med [simulatoren](#simulator).
[Klientvejledningen](Clients/README.md#install-and-start-the-server) (på engelsk) viser hvordan, trin for trin, med en testplan, du kan hente.

## Mere dokumentation

| Dokument | Om |
|---|---|
| [Serveren](Tellurian.Trains.Dispatch.Server/README.md) (på engelsk) | Alle indstillinger, ure, kilder til køreplanen, stationssiderne i detaljer og webtjenesten |
| [Klienter](Clients/README.md) (på engelsk) | At skrive din egen klient: en vejledning, OpenAPI-beskrivelsen og et eksempel, der virker |
| [Versionsnyheder](RELEASENOTES.md) (på engelsk) | Hvad der er nyt i hver version |
| [Biblioteket](#biblioteket) | At bruge reglerne for togekspedition i dit eget .NET-program |

## Sådan ekspederes et tog

To togekspeditører samarbejder om at køre et tog fra station A til station B:

| Trin | Hvem | Knap | Betydning |
|---|---|---|---|
| 1 | A | **Anmod** | Må jeg sende toget? |
| 2 | B | **Godkend** eller **Afvis** | Ja, eller ikke nu |
| 3 | A | **Afgået** | Toget er afgået |
| 4 | B | **Ankommet** | Toget er her |

- På togets første station markerer togekspeditøren først toget som **Bemandet**, når det har sin fører.
- Indtil toget er afgået, kan en godkendt anmodning tages tilbage med **Tilbagekald**.
- Hvor der er et signal undervejs, markerer den togekspeditør, der styrer det, når toget har **Passeret** det.
- Togets næste delstrækning kan ekspederes, når toget er afgået på den foregående.
- Det spor, et tog bruger på en station, kan ændres på stationens side, indtil toget er ankommet eller afgået.

### Bemande og aflyse tog

- Et tog, der starter et sted uden togekspeditør efter et tidligere tog i samme førertur samme dag, regnes som bemandet, når
  turen er bemandet. På en station med togekspeditør kontrolleres bemandingen igen, hvis føreren har glemt at vende blad i turen.
- Et tog kan aflyses på sin første station, før det kører. Når det kører, kan togekspeditøren, hvor det afgår, aflyse det derfra.
- Aflyses et tog til et sted uden togekspeditør, aflyses også turens returtog derfra, kun for den session.
- Den seneste bemanding eller aflysning kan fortrydes. Fortrydes en aflysning, kommer returtoget også tilbage, og det kan også genoprettes for sig.

## Hvem der har strækningen

Ét tog ad gangen har hvert spor på strækningen, fra det anmodes, til det har forladt det. Imens kan intet andet tog anmodes
for det spor: stationens side fortæller, hvilket tog der har det. På dobbeltspor har togene i hver retning deres eget spor.
Når togets eget spor er optaget, og det andet er frit, kan det anmodes på det andet ("Anmod om venstre spor"), og
nabostationen ser, hvilket spor det gælder, når den godkender.

Hvor en togekspeditør styrer et signal undervejs, gælder reglen strækningen frem til signalet: der kan et tog vente, bag et
andet eller ved en forgrening.

## Afgang uden anmodning

På en strækning med dobbeltspor hele vejen kan togekspeditørerne i begge ender aftale, at tog afgår uden at blive anmodet og godkendt.
Det er slået fra, medmindre træffet slår det til i serverens `appsettings.json`:

```json
"Dispatching": { "AllowDepartureWithoutRequest": true }
```

- **Begge stationer kan foreslå det** på deres side, og den anden godkender eller afviser. Det gælder tog i begge retninger.
- **Når det er aftalt,** markerer togekspeditøren toget som **Afgået** direkte, når det er på stationen, og dets spor er frit, og den anden
  markerer det som **Ankommet**. Der er stadig kun ét tog ad gangen på hvert spor.
- **På det andet spor** anmodes og godkendes et tog som ellers. Det gælder også et tog, der starter på et sted langs strækningen.
- **Begge stationer kan tilbagekalde det** når som helst, for eksempel når sporene er fulde. Tog på strækningen ankommer som ellers, og de næste anmodes.

Aftalen står i togjournalen og bevares ved en genstart. Den ophører, når en af stationerne indstilles til at blive ekspederet pr. telefon.

## Stationer der ekspederes pr. telefon

En station, hvis togekspeditør ikke har en tablet eller computer, markeres som **ekspederes pr. telefon** på startsiden
med afkrydsningsfeltet **Pr. telefon**. Valget bevares ved genstart. Togekspeditøren i den anden ende af hver strækning
dertil gør dens del i appen efter en telefonsamtale:

- **Sende et tog dertil:** et tog, der starter her, skal stadig være bemandet. Der anmodes ikke: efter samtalen
  modtager togekspeditøren toget på telefonstationens vegne, markerer det som afgået, og som ankommet når telefonstationen
  har bekræftet ankomsten.
- **Modtage et tog derfra:** telefonstationen ringer, og at modtage toget er klarsignalet: det er på vej, da der ikke
  markeres nogen afgang fra telefonstationen. Togekspeditøren markerer det som ankommet og bekræfter det pr. telefon.
- **Ét tog ad gangen:** på en strækning til en telefonstation kan intet tog modtages, mens et andet er modtaget eller
  på vej mellem de to stationer (på dobbeltspor ét i hver retning), før det er markeret som ankommet.
- Et tog, der starter ved en telefonstation, regnes som bemandet; den anden ende kan aflyse det.
- Flere telefonstationer kan ligge i træk eller på begge sider af en station: ingen markerer togene mellem to
  telefonstationer, og togets næste delstrækning venter ikke på dem.

## Strækninger der betjenes af en togleder

I Timetable Planner kan en strækning med ubemandede driftssteder, oftest en sidebane, betjenes af en **togleder**
(Zugleitbetrieb): føreren ringer til toglederen ved hvert driftssted, toglederen betjener.

- **Mellem to af toglederens driftssteder** giver toglederen kun tilladelse (**Må afgå**, når føreren spørger) og
  markerer toget som **ankommet**, når føreren melder det. Et tog, der kører lige igennem et driftssted, meldes i én
  samtale: tilladelsen videre markerer også ankomsten dér.
- **Ved forbindelsesstationen**, mellem stationen hvor strækningen begynder og toglederens første driftssted, aftaler
  stationens togekspeditør og toglederen som to togekspeditører: den ene anmoder, den anden godkender.
- **Bemanding:** hvor en førertur begynder ved et af toglederens driftssteder, markerer toglederen toget som bemandet;
  senere tog i samme tur regnes som bemandede med det.
- En togleder **ved sit eget bord** har sin egen side blandt togekspeditørerne; en der sidder på en bemandet station,
  arbejder fra stationens side.

## Togoversigt

**Togoversigten** viser, hvor hvert aktivt tog er, på en sporplan i stil med EBICOS 900. Et tog er aktivt, fra det bemandes,
til nogle minutter (hurtigurstid) efter at det er ankommet til sin endestation (`TrainOverview:MinutesShownAfterArrival`,
normalt 10). Det er enten på et sted eller på strækningen mellem to steder, hvor togekspeditører markerer det: et tog fra
Gårdsjö til Rotebro er først mellem Gårdsjö og Tjärby, og når det har passeret forgreningen Tjärby, mellem Tjärby og Rotebro.

En station er en boks med sine planlagte spor, placeret som i Timetable Planner, men med plads til tognumre. Spor er grønne, når de er
klareret til et tog, røde, hvor et tog er, og grå, når de er frie. Et togs nummer vises i grønt på alle
spor og strækninger, det er klareret til, og i rødt, hvor det er.
Ved sporet står togets nummer, en pil i den retning, det kører, og hvor mange minutter
det er foran køreplanen (`+2`, rødt), efter den (`−5`, gult) eller til tiden (`±0`, grønt). Fra en time vises timer og minutter (`−1:05`). Planen er så stor, som
vinduet tillader, og kan forstørres med zoomknapperne.
Peg på et tog, eller tryk på det, for at se dets operatør, hele identitet og endestation.
Når planen er lavet fra en anlægstegning, hvor alle stationens planlagte spor er knyttet, tegnes stationen med sine virkelige spor og sporskifter,
og også vejen til strækningen er grøn for et tog, der er klareret. Et spor, der ikke fører til togets strækning, er så mærket med ⚠, hvor sporet skiftes.
Flagene vælger sprog til oversigten og startsiden; ellers er det browserens.

En eller flere af køreplansstrækningerne kan vælges, og så vises kun de og togene på dem; valget står i sidens adresse.

## Togjournalen

Alt, hvad togekspeditørerne gør, føres ind i togjournalen med hurtigurets tid, da det blev gjort. Hver stations side linker til dens journal
med den seneste post først. Journalen viser også, hvor forsinket hvert tog er, under dets tid på stationens side.

Journalen gemmes, før noget vises, så efter en genstart eller et nedbrud fortsætter serveren, hvor den slap.
Den er en CSV-fil, `train-register.csv`, i mappen `State` i opsætningsmappen eller i `DispatchState:Folder`.
Den hører til sin køreplan: med en anden køreplan begynder journalen forfra.

## Simulator

Med `"Clock": { "Source": "Simulator" }` i `appsettings.json` ekspederer serveren selv, så stationssiderne og togoversigten kan prøves uden folk
på hver station. Uret går `Simulator:Speed` gange hurtigere end virkelig tid, normalt 10 (et minut er da 6 sekunder),
og mellemrum i serverens konsol pauser og genoptager det. På hver station gør en simuleret togekspeditør det, der er
tid til efter køreplanen: bemander tog, anmoder, godkender, afsender, passerer signaler og melder ankomster, alt indført i
togjournalen. Den afviser, tilbagekalder, aflyser og afbryder aldrig, og sender aldrig et tog mod et andet på enkeltspor
eller ind i en blokstrækning, som et tog foran ikke har forladt.

| Indstilling | Normalt | |
|---|---|---|
| `Simulator:Speed` | 10 | Hvor mange gange hurtigere end virkelig tid uret går. |
| `Simulator:StationsLeftToPeople` | ingen | Stationer, med signatur eller navn, som folk ekspederer; simulatoren venter på dem. |
| `Simulator:DelayChance` | 0,2 | Chancen for at et tog starter forsinket; det halve for at det taber tid på en strækning. |
| `Simulator:MaxDelayMinutes` | 10 | Højst så mange minutter starter et tog forsinket; på strækningen det halve. |
| `Simulator:FreightEarlyChance` | 0,3 | Chancen for at et godstog starter før tiden; persontog er aldrig før tiden. |
| `Simulator:FreightMaxEarlyMinutes` | 10 | Højst så mange minutter starter et godstog før tiden; det forbliver så tidligt og holder sin planlagte tid på stationerne. |
| `Simulator:Seed` | ingen | Samme værdi giver de samme forsinkelser. |
| `Simulator:MinutesManningBeforeDeparture` | 15 | Hvornår et tog bemandes før afgang. |
| `Simulator:MinutesRequestingBeforeDeparture` | 5 | Hvornår der anmodes om et tog, før det er klar til afgang. |
| `Simulator:MinimumMinutesAtStation` | 1 | Det mindste et tog bruger på en station, også når det kun kører igennem. |
| `Simulator:MinimumMinutesForPassengers` | 2 | Det samme for et persontog, der standser for passagerer. |
| `Simulator:MetresForTwoTrains` | 5 | Hvor mange meter et stationsspor skal være til to tog; ellers skifter det andet til et frit spor eller venter. |

## Biblioteket

Reglerne for togekspedition er i .NET-biblioteker for sig, som serveren bygger på. Du kan bruge dem i et program med din egen
brugergrænseflade, dine egne data og dit eget ur. Vil du kun lave en anden brugergrænseflade til serveren, så skriv en [klient](Clients/README.md) i stedet.

| NuGet-pakke | Indhold |
|---|---|
| [Tellurian.Trains.Dispatch](https://www.nuget.org/packages/Tellurian.Trains.Dispatch) | Reglerne for togekspedition og hvert togs tilstand |
| [Tellurian.Trains.Dispatch.Data](https://www.nuget.org/packages/Tellurian.Trains.Dispatch.Data) | Køreplaner fra Timetable Planner og XPLN, og togjournalen i en fil. [Mere](Tellurian.Trains.Dispatch.Data/README.md) |
| [Tellurian.Trains.Dispatch.Diagrams](https://www.nuget.org/packages/Tellurian.Trains.Dispatch.Diagrams) | Sporplanens stil, EBICOS 900. [Mere](Tellurian.Trains.Dispatch.Diagrams/README.md) |

De kræver .NET 11.0 eller nyere.

### Brug af brokeren

```csharp
// Opret broker med dine implementeringer
var broker = new Broker(dataProvider, registerProvider, logger);
await broker.InitAsync();

// Hent en stationstogekspeditør (Station Dispatcher)
var dispatcher = broker.GetDispatchers()
    .First(d => d.Station.Name == "København");

// Forespørg tilgængelige handlinger
var departureActions = dispatcher.DepartureActions;
var arrivalActions = dispatcher.ArrivalActions;
```

Broker er den centrale koordinator. Hver stationstogekspeditør præsenterer ankomster og afgange relevante for den station, med handlinger filtreret til, hvad togekspeditøren kan udføre.

`dispatcher.GetArrivals()` og `GetDepartures()` giver selve togsektionerne i tidsorden, også dem togekspeditøren endnu ikke har nogen handling for. `StationDirections` grupperer en stations tog efter retning: strækningen ud fra stationen, så tog til forskellige togekspeditører over en fælles strækning kører i samme retning. `section.NeighbourOf(station)` giver den anden ende.

`broker.TrainPositionsAt` fortæller, hvor hvert aktivt tog er, og `broker.TrackUsesAt`, hvilket spor hvert tog bruger.

### Integration

Implementer disse grænseflader for at integrere biblioteket:

#### IBrokerDataProvider
Leverer initialdata i en specifik rækkefølge:
1. Driftssteder (stationer, signaler, holdepladser)
2. Sporstrækninger (fysisk infrastruktur)
3. Togledningsstrækninger (logiske ruter)
4. Tog
5. Togstationsopkald (køreplanen)

#### ITrainRegisterProvider
Holder [togjournalen](#togjournalen): hver handling, der udføres, hvert ændret spor, og hver station, der sættes til ekspedition pr.
telefon (`IBroker.SetDispatchedByPhoneAsync`). Hver post registreres, før brokeren udfører den, og brokeren afspiller dem i rækkefølge, når den
starter igen. `CsvTrainRegisterProvider` gemmer journalen i en CSV-fil.

`ICompositeStateProvider`, som registrerer selve tilstanden i stedet for handlingerne, kan gives til brokeren i stedet.

#### ITime
Tiden som input, uafhængigt af et bestemt ur: uret rapporterer hver ny hurtigtid som en `ClockTime`, tiden på døgnet og dens dag: et sessionsnummer, en ugedag eller ingen, når uret ikke bruger dage. `DispatchTime` holder den seneste (`IClock.Reading`), og `broker.OperatingTimeFrom(clock.Reading.Time)` afgør, hvilke tog der er forsinkede, og hvilke der kommer; en ugedag regnes som sessionen fra køreplanens startdag.

### Modellen

#### Fysisk infrastruktur

**Driftssted** (Operation Place) er basen for alle steder, hvor tog kører:
- **Station** – Bemandede steder, hvor tog standser for passagerer eller gods
- **Signalstyret sted** (Signal Controlled Place) – Bloksignaler, krydsningsspor eller kryds, der styres af en togekspeditør
- **Andet sted** (Other Place) – Enkle holdepladser eller usignalerede kryds

Hvert driftssted har et eller flere **spor** (Station Track), der repræsenterer tilgængelige spor/perroner, med egenskaber for visningsrækkefølge og perronlængde (som indikerer mulighed for passagerudveksling).

**Sporstrækning** (Track Stretch) repræsenterer den fysiske bane mellem to tilstødende steder, med et eller flere spor (enkeltspor, dobbeltspor osv.). Valgfrie egenskaber inkluderer længde (til grafisk visning og køretidsberegninger) og CSS-klasse (til UI-styling).

#### Logiske togruter

**Togledningsstrækning** (Dispatch Stretch) definerer den logiske rute mellem to stationer. Den kan strække sig over flere sporstrækninger og inkludere mellemliggende signalstyrede steder. Hver togledningsstrækning understøtter tovejsdrift gennem **togledningsstrækningsretning** (Dispatch Stretch Direction). En valgfri CSS-klasseegenskab muliggør UI-styling for at skelne mellem forskellige ruter.

#### Tog

- **Tog** (Train) – Identificeres af trafikselskab og tognummer (f.eks. "DSB IC 123")
- **Togophold** (Train Station Call) – En planlagt ankomst eller afgang ved et specifikt sted og spor
- **Togsektion** (Train Section) – Et togs bevægelse over en togledningsstrækning, fra afgangsopkald til ankomstopkald

### Tilstande

#### Togtilstande
```
Planned → Manned → Running → Completed
   ↓        ↓         ↓
Canceled Canceled  Aborted
```

Et tog går fra planlagt (Planned) til bemandet (Manned) og derefter i drift (Running). Det er Running fra sin første afgang: der er
ingen særskilt handling for det. Reglerne er beskrevet i [Bemande og aflyse tog](#bemande-og-aflyse-tog).

##### Fortryd togtilstand

Togekspeditører kan fortryde visse togtilstandsændringer for at rette fejl. Fortrydelsen gendanner den tilstand, toget var i før ændringen:

| Nuværende tilstand | Tidligere tilstand | Fortryder til | Visningsnavn |
|--------------------|--------------------|---------------|--------------|
| Manned | Planned | Planned | "Fortryd bemandet" |
| Canceled | Planned | Planned | "Fortryd aflyst" |
| Canceled | Manned | Manned | "Fortryd aflyst" |
| Aborted | Running | Running | "Fortryd afbrudt" |

Fortryd-handlingen er kun tilgængelig umiddelbart efter tilstandsændringen (ét niveau af fortryd). Når det er fortrudt, vender toget tilbage til sin tidligere tilstand, og fortryd er ikke længere tilgængelig, indtil en ny tilstandsændring sker.

#### Togledningstilstande
```
None → Requested → Accepted → Departed → Arrived
                        ↓
                   Rejected/Revoked
```

Hver togsektion sporer sin togledningsfremdrift uafhængigt, fra første anmodning gennem afgang og ankomst.

#### Togsektionssekvensering

Et togs rejse består af flere togsektioner forbundet via egenskaben `Previous`:

- **Første sektion** har ingen foregående sektion: Det er her togtilstandshandlinger (Manned, Canceled) er tilgængelige. Et tog skal være Manned, før dets første afgang kan anmodes.
- **Efterfølgende sektioner**: Togledningshandlinger er kun tilgængelige, efter at foregående sektion er afgået. Kun Aborted-handlingen er tilgængelig for togtilstandsændringer.

Dette sikrer, at tog bevæger sig gennem deres rejse i sekvens - du kan ikke anmode om afgang fra station B, før toget har forladt station A.

### Handlinger

Togekspeditører interagerer gennem eksplicitte handlinger. **Handlingstilstandsmaskinen** (Action State Machine) afgør, hvilke handlinger der er gyldige baseret på aktuel tilstand og togekspeditørens rolle:

| Handling | Udføres af | Beskrivelse |
|----------|------------|-------------|
| Request | Afgangstogekspeditør | Anmoder om tilladelse til togafgang |
| Accept/Reject | Ankomsttogekspeditør | Svarer på togledningsanmodning |
| Revoke | Begge togekspeditører | Annullerer en accepteret anmodning (før afgang) |
| Depart | Afgangstogekspeditør | Toget forlader stationen |
| Pass | Kontrolpunktstogekspeditør | Bekræfter, at toget har passeret et signal |
| Arrive | Ankomsttogekspeditør | Toget er ankommet til næste station |

Hver togekspeditør ser kun de handlinger, de er autoriseret til at udføre.

### Kapacitet

Biblioteket håndhæver kapacitetsbegrænsninger på sporstrækningsniveau:

- **Sportilgængelighed** – Hvert fysisk spor kan kun optages af ét tog ad gangen
- **Retningskonflikter** – På enkeltspor blokeres modgående bevægelser
- **Bloksektioner** – Signalstyrede steder opdeler strækninger i blokke, hvilket muliggør flere tog med sikre afstande

Når et tog afgår, optager det den første sporsektion. Når det passerer hvert kontrolpunkt, avancerer det til næste sektion og frigør den foregående for efterfølgende tog.

## Licens

GPL-3.0
