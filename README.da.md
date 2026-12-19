# Tellurian.Trains.Dispatch

Et moderne .NET-bibliotek til togledning mellem stationer på en modeljernbane.

> **Vil du skrive din egen klient?** Alt, hvad du behøver, er i mappen [Clients](Clients) (på engelsk): en vejledning, beskrivelsen af webtjenesten (OpenAPI) og et eksempel, der virker.

## Hvorfor dette bibliotek?

At køre en realistisk trafiksession på en modeljernbane kræver koordinering mellem flere togledere. Dette bibliotek tilbyder:

- **Realistisk togledningsflow** modelleret efter virkelig jernbanedrift
- **Kapacitetshåndtering** for enkeltsporede og dobbeltsporede strækninger
- **Mellemliggende kontrolpunkter** for bloksignaler, krydsningsspor og kryds
- **Regelstyrede handlinger** som sikrer, at kun gyldige operationer er tilgængelige
- **Fleksibel integration** med valgfrit brugergrænseflade, datalagring og tidsstyring

Biblioteket håndterer den komplekse logik for togledning, så du kan fokusere på brugeroplevelsen.

## Grundlæggende arkitektur

### Fysisk infrastruktur

**Driftssted** (Operation Place) er basen for alle steder, hvor tog kører:
- **Station** – Bemandede steder, hvor tog standser for passagerer eller gods
- **Signalstyret sted** (Signal Controlled Place) – Bloksignaler, krydsningsspor eller kryds, der styres af en togleder
- **Andet sted** (Other Place) – Enkle holdepladser eller usignalerede kryds

Hvert driftssted har et eller flere **spor** (Station Track), der repræsenterer tilgængelige spor/perroner, med egenskaber for visningsrækkefølge og perronlængde (som indikerer mulighed for passagerudveksling).

**Sporstrækning** (Track Stretch) repræsenterer den fysiske bane mellem to tilstødende steder, med et eller flere spor (enkeltspor, dobbeltspor osv.). Valgfrie egenskaber inkluderer længde (til grafisk visning og køretidsberegninger) og CSS-klasse (til UI-styling).

### Logiske togruter

**Togledningsstrækning** (Dispatch Stretch) definerer den logiske rute mellem to stationer. Den kan strække sig over flere sporstrækninger og inkludere mellemliggende signalstyrede steder. Hver togledningsstrækning understøtter tovejsdrift gennem **togledningsstrækningsretning** (Dispatch Stretch Direction). En valgfri CSS-klasseegenskab muliggør UI-styling for at skelne mellem forskellige ruter.

### Tog

- **Tog** (Train) – Identificeres af trafikselskab og tognummer (f.eks. "DSB IC 123")
- **Togophold** (Train Station Call) – En planlagt ankomst eller afgang ved et specifikt sted og spor
- **Togsektion** (Train Section) – Et togs bevægelse over en togledningsstrækning, fra afgangsopkald til ankomstopkald

## Tilstandsmaskiner

### Togtilstande
```
Planned → Manned → Running → Completed
   ↓        ↓         ↓
Canceled Canceled  Aborted
```

Et tog går fra planlagt (Planned) når toget er bemandet (Manned), og efter afgang i drift (Running), og derefter enten afsluttes normalt eller afbrydes. Et tog kan aflyses, inden det begynder at køre (fra Planned eller Manned-tilstand).

**Bemærk:**
- Handlingerne Manned og Canceled er kun tilgængelige på den første togsektion af et togs rejse
- Et tog, der starter et sted uden togekspedient efter et tidligere tog i samme lokomotivførertur samme dag, bemandes ikke for sig, men regnes som bemandet (Manned), når turen er bemandet; på en station med togekspedient kontrolleres bemandingen igen, hvis føreren har glemt at vende blad i turen
- Aflyses et tog til et sted uden togekspedient, aflyses også turens returtog derfra, kun for den session; fortrydes aflysningen, kommer returtoget tilbage, og returtoget kan også genoprettes for sig
- På efterfølgende sektioner er kun Aborted-handlingen tilgængelig (når Running), for togekspedienten hvor toget afgår i sektionen ("aflys toget her fra"), altså aldrig på dets endestation
- Et tog bliver automatisk **Running**, når et tog afgår fra første station - der er ingen eksplicit "Running"-handling

#### Fortryd togtilstand

Togledere kan fortryde visse togtilstandsændringer for at rette fejl. Fortrydelsen gendanner den tilstand, toget var i før ændringen:

| Nuværende tilstand | Tidligere tilstand | Fortryder til | Visningsnavn |
|--------------------|--------------------|---------------|--------------|
| Manned | Planned | Planned | "Fortryd bemandet" |
| Canceled | Planned | Planned | "Fortryd aflyst" |
| Canceled | Manned | Manned | "Fortryd aflyst" |
| Aborted | Running | Running | "Fortryd afbrudt" |

Fortryd-handlingen er kun tilgængelig umiddelbart efter tilstandsændringen (ét niveau af fortryd). Når det er fortrudt, vender toget tilbage til sin tidligere tilstand, og fortryd er ikke længere tilgængelig, indtil en ny tilstandsændring sker.

### Togledningstilstande
```
None → Requested → Accepted → Departed → Arrived
                        ↓
                   Rejected/Revoked
```

Hver togsektion sporer sin togledningsfremdrift uafhængigt, fra første anmodning gennem afgang og ankomst.

### Togsektionssekvensering

Et togs rejse består af flere togsektioner forbundet via egenskaben `Previous`:

- **Første sektion** har ingen foregående sektion: Det er her togtilstandshandlinger (Manned, Canceled) er tilgængelige. Et tog skal være Manned, før dets første afgang kan anmodes.
- **Efterfølgende sektioner**: Togledningshandlinger er kun tilgængelige, efter at foregående sektion er afgået. Kun Aborted-handlingen er tilgængelig for togtilstandsændringer.

Dette sikrer, at tog bevæger sig gennem deres rejse i sekvens - du kan ikke anmode om afgang fra station B, før toget har forladt station A.

## Handlingsbaseret togledning

Togledere interagerer gennem eksplicitte handlinger. **Handlingstilstandsmaskinen** (Action State Machine) afgør, hvilke handlinger der er gyldige baseret på aktuel tilstand og toglederens rolle:

| Handling | Udføres af | Beskrivelse |
|----------|------------|-------------|
| Request | Afgangstogleder | Anmoder om tilladelse til togafgang |
| Accept/Reject | Ankomsttogleder | Svarer på togledningsanmodning |
| Revoke | Begge togledere | Annullerer en accepteret anmodning (før afgang) |
| Depart | Afgangstogleder | Toget forlader stationen |
| Pass | Kontrolpunktstogleder | Bekræfter, at toget har passeret et signal |
| Arrive | Ankomsttogleder | Toget er ankommet til næste station |

Hver togleder ser kun de handlinger, de er autoriseret til at udføre.

## Hvem der har strækningen

Ét tog ad gangen har hvert spor på strækningen, fra det anmodes, til det har forladt det. Imens kan intet andet tog anmodes
for det spor: stationens side fortæller, hvilket tog der har det. På dobbeltspor har togene i hver retning deres eget spor.
Når togets eget spor er optaget, og det andet er frit, kan det anmodes på det andet ("Anmod om venstre spor"), og
nabostationen ser, hvilket spor det gælder, når den godkender.

Hvor en stationsbestyrer styrer et signal undervejs, gælder reglen strækningen frem til signalet: der kan et tog vente, bag et
andet eller ved en forgrening.

## Stationer der ekspederes pr. telefon

En station, hvis togleder ikke har en tablet eller computer, markeres som **ekspederes pr. telefon** (på startsiden,
eller med `IBroker.SetDispatchedByPhoneAsync`; bevares ved genstart). Toglederen i den anden ende af hver strækning
dertil gør dens del i appen efter en telefonsamtale:

- **Sende et tog dertil:** et tog, der starter her, skal stadig være bemandet. Der anmodes ikke: efter samtalen
  modtager toglederen toget på telefonstationens vegne, markerer det som afgået, og som ankommet når telefonstationen
  har bekræftet ankomsten.
- **Modtage et tog derfra:** telefonstationen ringer, og at modtage toget er klarsignalet: det er på vej, da der ikke
  markeres nogen afgang fra telefonstationen. Toglederen markerer det som ankommet og bekræfter det pr. telefon.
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
normalt 10). Det er enten på et sted eller på strækningen mellem to steder, hvor stationsbestyrere markerer det: et tog fra
Gårdsjö til Rotebro er først mellem Gårdsjö og Tjärby, og når det har passeret forgreningen Tjärby, mellem Tjärby og Rotebro.

En station er en boks med sine planlagte spor, placeret som i Timetable Planner, men med plads til tognumre. Spor er grønne, når de er
klareret til et tog, røde, hvor et tog er, og grå, når de er frie. Et togs nummer vises i grønt på alle
spor og strækninger, det er klareret til, og i rødt, hvor det er.
Ved sporet står togets nummer, en pil i den retning, det kører, og hvor mange minutter
det er foran køreplanen (`+2`, rødt), efter den (`−5`, gult) eller til tiden (`±0`, grønt). Fra en time vises timer og minutter (`−1:05`). Planen er så stor, som
vinduet tillader, og kan forstørres med zoomknapperne.
Peg på et tog, eller tryk på det, for at se dets operatør, hele identitet og endestation.
Flagene vælger sprog til oversigten og startsiden; ellers er det browserens.

En eller flere af køreplansstrækningerne kan vælges, og så vises kun de og togene på dem; valget står i sidens adresse. I
biblioteket giver `broker.TrainPositionsAt` positionerne og `broker.TrackUsesAt` de spor, der bruges.

## Simulator

Med `"Clock": { "Source": "Simulator" }` ekspederer serveren selv, så stationssiderne og togoversigten kan prøves uden folk
på hver station. Uret går `Simulator:Speed` gange hurtigere end virkelig tid, normalt 10 (et minut er da 6 sekunder),
og mellemrum i serverens konsol pauser og genoptager det. På hver station gør en simuleret stationsbestyrer det, der er
tid til efter køreplanen: bemander tog, anmoder, accepterer, afsender, passerer signaler og melder ankomster, alt indført i
togregistret. Den afviser, tilbagekalder, aflyser og afbryder aldrig, og sender aldrig et tog mod et andet på enkeltspor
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

## Kapacitetshåndtering

Biblioteket håndhæver kapacitetsbegrænsninger på sporstrækningsniveau:

- **Sportilgængelighed** – Hvert fysisk spor kan kun optages af ét tog ad gangen
- **Retningskonflikter** – På enkeltspor blokeres modgående bevægelser
- **Bloksektioner** – Signalstyrede steder opdeler strækninger i blokke, hvilket muliggør flere tog med sikre afstande

Når et tog afgår, optager det den første sporsektion. Når det passerer hvert kontrolpunkt, avancerer det til næste sektion og frigør den foregående for efterfølgende tog.

## Integration

Implementer disse grænseflader for at integrere biblioteket:

### IBrokerDataProvider
Leverer initialdata i en specifik rækkefølge:
1. Driftssteder (stationer, signaler, holdepladser)
2. Sporstrækninger (fysisk infrastruktur)
3. Togledningsstrækninger (logiske ruter)
4. Tog
5. Togstationsopkald (køreplanen)

### ITrainRegisterProvider
Holder togjournalen: hver handling, der udføres, og hver station, der sættes til ekspedition pr. telefon, med
hurtigtiden, da det skete. Hver post registreres, før brokeren udfører den, og når serveren startes igen, afspilles
journalen i rækkefølge, så hvert togs og hver strækningsdels tilstand kommer tilbage, og en genstart eller et nedbrud
fortsætter, hvor det slap. Serveren gemmer den i en CSV-fil (`CsvTrainRegisterProvider`, `train-register.csv` i
mappen `State` i opsætningsmappen, eller `DispatchState:Folder`). Hver stations side linker til dens journal, den
seneste post først. En journal registreret for en anden køreplan afspilles ikke; indlæses en ny plan, begynder man
forfra. Tiderne for afgange og ankomster i den viser også, hvor mange minutter forsinket hvert tog er, under dets tid på
stationens side.

`ICompositeStateProvider`, som registrerer selve tilstanden i stedet for handlingerne, kan stadig gives til brokeren i
stedet.

### ITime
Tiden som input, uafhængigt af et bestemt ur: uret rapporterer hver ny hurtigtid som en `ClockTime`, tiden på døgnet og dens dag: et sessionsnummer, en ugedag eller ingen, når uret ikke bruger dage. `DispatchTime` holder den seneste (`IClock.Reading`), og `broker.OperatingTimeFrom(clock.Reading.Time)` afgør, hvilke tog der er forsinkede, og hvilke der kommer; en ugedag regnes som sessionen fra køreplanens startdag.

## Kom i gang

```csharp
// Opret broker med dine implementeringer
var broker = new Broker(dataProvider, registerProvider, logger);
await broker.InitAsync();

// Hent en stationstogleder (Station Dispatcher)
var dispatcher = broker.GetDispatchers()
    .First(d => d.Station.Name == "København");

// Forespørg tilgængelige handlinger
var departureActions = dispatcher.DepartureActions;
var arrivalActions = dispatcher.ArrivalActions;
```

Broker er den centrale koordinator. Hver stationstogleder præsenterer ankomster og afgange relevante for den station, med handlinger filtreret til, hvad toglederen kan udføre.

`dispatcher.GetArrivals()` og `GetDepartures()` giver selve togsektionerne i tidsorden, også dem toglederen endnu ikke har nogen handling for. `StationDirections` grupperer en stations tog efter retning: strækningen ud fra stationen, så tog til forskellige togledere over en fælles strækning kører i samme retning. `section.NeighbourOf(station)` giver den anden ende.

## Krav

- .NET 11.0 eller nyere
- Microsoft.Extensions.DependencyInjection (valgfrit, til DI-integration)

## Licens

GPL-3.0
