# Tellurian.Trains.Dispatch

Ett modernt .NET-bibliotek för tågledning mellan stationer på en modelljärnväg.

> **Vill du skriva en egen klient?** Allt du behöver finns i mappen [Clients](Clients) (på engelska): en vägledning, beskrivningen av webbtjänsten (OpenAPI) och ett fungerande exempel.

## Varför detta bibliotek?

Att köra en realistisk trafiksession på en modelljärnväg kräver samordning mellan flera tågklarerare. Detta bibliotek erbjuder:

- **Realistiskt tågledningsflöde** modellerat efter verklig järnvägsdrift
- **Kapacitetshantering** för enkelspåriga och dubbelspåriga sträckor
- **Mellanliggande kontrollpunkter** för blocksignaler, mötesspår och korsningar
- **Regelstyrda åtgärder** som säkerställer att endast giltiga operationer är tillgängliga
- **Flexibel integration** med valfritt användargränssnitt, datalagring och tidshantering

Biblioteket hanterar den komplexa logiken för tågledning, så att du kan fokusera på användarupplevelsen.

## Grundläggande arkitektur

### Fysisk infrastruktur

**Driftplats** (Operation Place) är basen för alla platser där tåg trafikerar:
- **Station** – Bemannade platser där tåg stannar för passagerare eller gods
- **Signalkontrollerad plats** (Signal Controlled Place) – Blocksignaler, mötesspår eller korsningar som styrs av en tågklarerare
- **Annan plats** (Other Place) – Enkla hållplatser eller osignalerade korsningar

Varje driftplats har ett eller flera **spår** (Station Track) som representerar tillgängliga spår/plattformar, med egenskaper för visningsordning och plattformslängd (som indikerar möjlighet till passagerarutbyte).

**Spårsträcka** (Track Stretch) representerar den fysiska banan mellan två angränsande platser, med ett eller flera spår (enkelspår, dubbelspår etc.). Valfria egenskaper inkluderar längd (för grafisk visning och körtidsberäkningar) och CSS-klass (för UI-styling).

### Logiska tågvägar

**Tågledningssträcka** (Dispatch Stretch) definierar den logiska vägen mellan två stationer. Den kan sträcka sig över flera spårsträckor och inkludera mellanliggande signalkontrollerade platser. Varje tågledningssträcka stöder dubbelriktad drift genom **tågledningssträckriktning** (Dispatch Stretch Direction). En valfri CSS-klassegenskap möjliggör UI-styling för att särskilja olika vägar.

### Tåg

- **Tåg** (Train) – Identifieras av trafikföretag och tågnummer (t.ex. "SJ IC 123")
- **Tåguppehåll** (Train Station Call) – En planerad ankomst eller avgång vid en specifik plats och spår
- **Tågsektion** (Train Section) – Ett tågs förflyttning över en tågledningssträcka, från avgångsanrop till ankomstanrop

## Tillståndsmaskiner

### Tågtillstånd
```
Planned → Manned → Running → Completed
   ↓        ↓         ↓
Canceled Canceled  Aborted
```

Ett tåg går från planerat (Planned) när tåget bemannats (Manned), och efter avgång i drift (Running), och sedan antingen slutförs normalt eller avbryts. Ett tåg kan ställas in innan det börjar köra (från Planned eller Manned-tillstånd).

**Notera:**
- Åtgärderna Manned och Canceled är endast tillgängliga på den första tågsektionen av ett tågs resa
- Ett tåg som börjar på en plats utan tågklarerare, efter ett tidigare tåg i samma förartjänst samma dag, bemannas inte för sig utan räknas som bemannat (Manned) när tjänsten är bemannad; på en station med tågklarerare kontrolleras bemanningen igen, ifall föraren glömt att vända blad i tjänsten
- Om ett tåg till en plats utan tågklarerare ställs in, ställs också tjänstens returtåg därifrån in, bara för det passet; ångras inställelsen kommer returtåget tillbaka, och returtåget kan också återställas för sig
- På efterföljande sektioner är endast Aborted-åtgärden tillgänglig (när Running), för tågklareraren där tåget avgår i sektionen ("ställ in tåget härifrån"), alltså aldrig på dess slutstation
- Ett tåg blir automatisk **Running** när ett tåg avgår från första stationen - det finns ingen explicit "Running"-åtgärd

#### Ångra tågtillstånd

Tågklarerare kan ångra vissa tågtillståndsändringar för att korrigera misstag. Ångringen återställer till det tillstånd tåget var i innan ändringen:

| Nuvarande tillstånd | Föregående tillstånd | Ångrar till | Visningsnamn |
|---------------------|---------------------|-------------|--------------|
| Manned | Planned | Planned | "Återta bemannat" |
| Canceled | Planned | Planned | "Återta inställd" |
| Canceled | Manned | Manned | "Återta inställd" |
| Aborted | Running | Running | "Återta avnrotet" |

Ångraåtgärden är endast tillgänglig omedelbart efter tillståndsändringen (en nivå av ångra). När det är ångrat återgår tåget till sitt tidigare tillstånd och ångra är inte längre tillgängligt förrän en ny tillståndsändring sker.

### Tågledningstillstånd
```
None → Requested → Accepted → Departed → Arrived
                        ↓
                   Rejected/Revoked
```

Varje tågsektion spårar sin tågledningsframsteg oberoende, från första begäran genom avgång och ankomst.

### Tågsektionssekvensering

Ett tågs resa består av flera tågsektioner länkade via egenskapen `Previous`:

- **Första sektionen** har ingen föregende sektion: Det är här tågtillståndsåtgärder (Manned, Canceled) är tillgängliga. Ett tåg måste vara Manned innan dess första avgång kan begäras.
- **Efterföljande sektioner**: Tågledningsåtgärder är endast tillgängliga efter att föregående sektion har avgått. Endast Aborted-åtgärden är tillgänglig för tågtillståndsändringar.

Detta säkerställer att tåg rör sig genom sin resa i sekvens - du kan inte begära avgång från station B innan tåget har lämnat station A.

## Åtgärdsbaserad tågledning

Tågklarerare interagerar genom explicita åtgärder. **Åtgärdstillståndsmaskinen** (Action State Machine) avgör vilka åtgärder som är giltiga baserat på aktuellt tillstånd och tågklarerarens roll:

| Åtgärd | Utförs av | Beskrivning |
|--------|-----------|-------------|
| Request | Avgångstågklarerare | Begär tillstånd för tåg att avgå |
| Accept/Reject | Ankomsttågklarerare | Svarar på tågledningsbegäran |
| Revoke | Endera tågklareraren | Avbryter en accepterad begäran (före avgång) |
| Depart | Avgångstågklarerare | Tåget lämnar stationen |
| Pass | Kontrollpunktstågklarerare | Bekräftar att tåget passerat en signal |
| Arrive | Ankomsttågklarerare | Tåget har ankommit till nästa station |

Varje tågklarerare ser endast de åtgärder de är behöriga att utföra.

## Vem som har linjen

Ett tåg i taget har varje spår på linjen, från det att det begärs tills det har lämnat det. Under tiden kan inget annat tåg
begäras för det spåret: stationens sida talar om vilket tåg som har det. På dubbelspår har tågen i varje riktning sitt eget
spår. När tågets eget spår är upptaget och det andra är ledigt kan tåget begäras på det andra ("Begär vänster spår"), och
grannstationen ser vilket spår det gäller när den godkänner.

Där en tågklarerare styr en signal på vägen gäller regeln linjen fram till signalen: där kan ett tåg vänta, bakom ett annat
eller vid en förgrening.

## Stationer som klareras per telefon

En station vars tågklarerare saknar surfplatta eller dator markeras som **klareras per telefon** (på startsidan, eller
med `IBroker.SetDispatchedByPhoneAsync`; behålls vid omstart). Tågklareraren i andra änden av varje linje dit gör dess
del i appen, efter ett telefonsamtal:

- **Sända ett tåg dit:** ett tåg som börjar här måste fortfarande vara bemannat. Inget begärs: efter samtalet tar
  tågklareraren emot tåget å telefonstationens vägnar, markerar det som avgånget, och som ankommet när telefonstationen
  bekräftat ankomsten.
- **Ta emot ett tåg därifrån:** telefonstationen ringer, och att ta emot tåget är klartecknet: det är på väg, eftersom
  ingen avgång markeras från telefonstationen. Tågklareraren markerar det som ankommet och bekräftar det per telefon.
- **Ett tåg i taget:** på en linje till en telefonstation kan inget tåg tas emot medan ett annat är mottaget eller på
  väg mellan de två stationerna (på dubbelspår ett i varje riktning), tills det markerats som ankommet.
- Ett tåg som börjar vid en telefonstation räknas som bemannat; andra änden kan ställa in det.
- Flera telefonstationer kan ligga i rad, eller på båda sidor om en station: ingen markerar tågen mellan två
  telefonstationer, och tågets nästa delsträcka väntar inte på dem.

## Linjer som sköts av en tågledare

I Timetable Planner kan en linje med obemannade driftplatser, oftast en bana som grenar av, skötas av en
**tågledare** (Zugleitbetrieb): föraren ringer tågledaren vid varje driftplats som tågledaren sköter.

- **Mellan två av tågledarens driftplatser** ger tågledaren bara klartecken (**Får avgå**, när föraren frågar) och
  markerar tåget som **ankommet** när föraren anmäler det. Ett tåg som kör rakt igenom en driftplats anmäls i ett
  samtal: klartecknet vidare markerar också ankomsten där.
- **Vid anslutningsstationen**, mellan stationen där linjen börjar och tågledarens första driftplats, kommer stationens
  tågklarerare och tågledaren överens som två tågklarerare: den ena begär, den andra godkänner.
- **Bemanning:** där en förartur börjar vid någon av tågledarens driftplatser markerar tågledaren tåget som bemannat;
  senare tåg i samma tur räknas som bemannade med det.
- En tågledare **vid ett eget bord** har en egen sida bland tågklarerarna; en som sitter på en bemannad station
  arbetar från den stationens sida.

## Tågöversikt

**Tågöversikten** visar var varje aktivt tåg är, på en spårplan i stil med EBICOS 900. Ett tåg är aktivt från det att
det bemannas tills några minuter (snabbklocktid) efter att det ankommit till sin slutstation (`TrainOverview:MinutesShownAfterArrival`,
normalt 10). Det är antingen på en plats eller på linjen mellan två platser där tågklarerare markerar det: ett tåg från
Gårdsjö till Rotebro är först mellan Gårdsjö och Tjärby, och när det passerat förgreningen Tjärby, mellan Tjärby och Rotebro.

En station är en ruta med sina schemalagda spår, placerad som i Timetable Planner men med plats för tågnummer. Spår är gröna när de är
klarerade för ett tåg, röda där ett tåg är, och grå när de är lediga. Ett tågs nummer visas i grönt på alla
spår och linjer som det är klarerat för, och i rött där det är. Vid spåret står tågets nummer, en pil åt det håll det kör, och hur många minuter det
är före tidtabellen (`+2`, rött), efter den (`−5`, gult) eller i tid (`±0`, grönt). Från en timme visas timmar och minuter (`−1:05`). Planen är så stor som
fönstret tillåter och kan förstoras med zoomknapparna.
Peka på ett tåg, eller tryck på det, för att se dess operatör, hela identitet och slutstation.
Flaggorna väljer språk för översikten och startsidan; annars är det webbläsarens.

En eller flera av tidtabellssträckorna kan väljas, och då visas bara de och tågen på dem; valet finns i sidans adress. I
biblioteket ger `broker.TrainPositionsAt` positionerna och `broker.TrackUsesAt` de spår som används.

## Simulator

Med `"Clock": { "Source": "Simulator" }` klarerar servern själv, så att stationssidorna och tågöversikten kan provas utan
folk på varje station. Klockan går `Simulator:Speed` gånger fortare än verklig tid, normalt 10 (en minut är då 6 sekunder),
och mellanslag i serverns konsol pausar och återupptar den. På varje station gör en simulerad
tågklarerare det som är dags enligt tidtabellen: bemannar tåg, begär, accepterar, avsänder, passerar signaler och anmäler
ankomster, allt infört i tågregistret. Den avvisar, återkallar, ställer in och avbryter aldrig, och sänder aldrig ett tåg
mot ett annat på enkelspår eller in i en blocksträcka som ett tåg före inte har lämnat.

| Inställning | Normalt | |
|---|---|---|
| `Simulator:Speed` | 10 | Hur många gånger fortare än verklig tid klockan går. |
| `Simulator:StationsLeftToPeople` | inga | Stationer, med signatur eller namn, som folk klarerar; simulatorn väntar på dem. |
| `Simulator:DelayChance` | 0,2 | Chansen att ett tåg startar försenat; hälften att det tappar tid på en sträcka. |
| `Simulator:MaxDelayMinutes` | 10 | Högst så många minuter startar ett tåg försenat; på linjen hälften. |
| `Simulator:FreightEarlyChance` | 0,3 | Chansen att ett godståg startar före tiden; persontåg är aldrig före tiden. |
| `Simulator:FreightMaxEarlyMinutes` | 10 | Högst så många minuter startar ett godståg före tiden; det förblir så tidigt och står sin planerade tid vid stationerna. |
| `Simulator:Seed` | inget | Samma värde ger samma förseningar. |
| `Simulator:MinutesManningBeforeDeparture` | 15 | När ett tåg bemannas före avgång. |
| `Simulator:MinutesRequestingBeforeDeparture` | 5 | När ett tåg begärs innan det är klart att avgå. |
| `Simulator:MinimumMinutesAtStation` | 1 | Det minsta ett tåg behöver vid en station, även när det bara passerar. |
| `Simulator:MinimumMinutesForPassengers` | 2 | Detsamma för ett persontåg som stannar för resandeutbyte. |
| `Simulator:MetresForTwoTrains` | 5 | Hur många meter ett stationsspår måste vara för två tåg; annars byter det andra till ett ledigt spår eller väntar. |

## Kapacitetshantering

Biblioteket upprätthåller kapacitetsbegränsningar på spårsträckenivå:

- **Spårtillgänglighet** – Varje fysiskt spår kan endast upptas av ett tåg åt gången
- **Riktningskonflikter** – På enkelspår blockeras motgående rörelser
- **Blocksektioner** – Signalkontrollerade platser delar upp sträckor i block, vilket möjliggör flera tåg med säkra avstånd

När ett tåg avgår upptar det den första spårsektionen. När det passerar varje kontrollpunkt avancerar det till nästa sektion och frigör den föregående för efterföljande tåg.

## Integration

Implementera dessa gränssnitt för att integrera biblioteket:

### IBrokerDataProvider
Tillhandahåller initialdata i en specifik ordning:
1. Driftplatser (stationer, signaler, hållplatser)
2. Spårsträckor (fysisk infrastruktur)
3. Tågledningssträckor (logiska vägar)
4. Tåg
5. Tågstationsanrop (tidtabellen)

### ITrainRegisterProvider
Håller tågjournalen: varje åtgärd som görs, och varje station som ställs om till klarering per telefon, med snabbtiden
då den gjordes. Varje post registreras innan brokern utför den, och när servern startas igen spelas journalen upp i
ordning, så att varje tågs och sträckas tillstånd kommer tillbaka och en omstart eller krasch fortsätter där den
slutade. Servern sparar den i en CSV-fil (`CsvTrainRegisterProvider`, `train-register.csv` i mappen `State` i
inställningsmappen, eller `DispatchState:Folder`). Varje stations sida länkar till dess journal, den senaste posten
först. En journal registrerad för en annan tidtabell spelas inte upp; laddas en ny plan börjar man om från början.
Tiderna för avgångar och ankomster i den visar också hur många minuter försenat varje tåg är, under dess tid på
stationens sida.

`ICompositeStateProvider`, som registrerar själva tillståndet i stället för åtgärderna, kan fortfarande ges till
brokern i stället.

### ITime
Tiden som indata, oberoende av en viss klocka: klockan rapporterar varje ny snabbtid som en `ClockTime`, tiden på dygnet och dess dag: ett passnummer, en veckodag eller ingen när klockan inte använder dagar. `DispatchTime` håller den senaste (`IClock.Reading`), och `broker.OperatingTimeFrom(clock.Reading.Time)` avgör vilka tåg som är försenade och vilka som kommer; en veckodag räknas som passet från tidtabellens startdag.

## Kom igång

```csharp
// Skapa broker med dina implementationer
var broker = new Broker(dataProvider, registerProvider, logger);
await broker.InitAsync();

// Hämta en stationstågklarerare (Station Dispatcher)
var dispatcher = broker.GetDispatchers()
    .First(d => d.Station.Name == "Stockholm");

// Fråga tillgängliga åtgärder
var departureActions = dispatcher.DepartureActions;
var arrivalActions = dispatcher.ArrivalActions;
```

Broker är den centrala koordinatorn. Varje stationstågklarerare presenterar ankomster och avgångar relevanta för den stationen, med åtgärder filtrerade till vad tågklareraren kan utföra.

`dispatcher.GetArrivals()` och `GetDepartures()` ger själva tågsektionerna i tidsordning, även de som tågklareraren ännu inte har någon åtgärd för. `StationDirections` grupperar en stations tåg per riktning: linjen ut från stationen, så att tåg till olika tågklarerare över en gemensam sträcka går i samma riktning. `section.NeighbourOf(station)` ger den andra änden.

## Krav

- .NET 11.0 eller senare
- Microsoft.Extensions.DependencyInjection (valfritt, för DI-integration)

## Licens

GPL-3.0
