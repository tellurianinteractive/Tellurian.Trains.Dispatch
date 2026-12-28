# Train Dispatch

Train Dispatch är en app för tågklarering på en modelljärnväg, som på den riktiga. Varje tågklarerare har en surfplatta eller dator
som visar stationens tåg, och tågklarerarna begär, godkänner och anmäler tåg till varandra med ett tryck i stället för per
telefon. Appen är gjord för trafikspel med tidtabell och snabbklocka, till exempel på modulträffar.
En linje med obemannade driftplatser, till exempel en sidobana, kan skötas av en **tågledare**, som klarerar alla dess tåg medan förarna ringer in.

Servern körs på en dator i anläggningens nätverk. Tågklarerarna behöver bara en webbläsare.

> **På andra språk:** [English](README.md) | [Dansk](README.da.md) | [Deutsch](README.de.md) | [Norsk](README.nb.md)

## Det viktigaste

- **En sida för varje station**, med ankommande och avgående tåg och knappar bara för det som tågklareraren kan göra just nu.
  Den uppdateras av sig själv när en annan tågklarerare gör något, och markerar försenade tåg.
- **Säker trafik på linjen:** ett tåg i taget på varje spår, på enkelspår och dubbelspår, med signaler och förgreningar på vägen.
- **En tågöversikt** som visar var varje tåg är, på en spårplan i stil med en riktig driftledningscentral.
- **Din tidtabell**, inläst från en planfil som sparats i Timetable Planner.
- **Din klocka:** appen följer Tellurian Fastclock, så varje station ser vad som är försenat och vad som kommer härnäst.
- **Tågledare:** en person sköter en hel linje med obemannade driftplatser, och ger förarna klartecken när de ringer. [Mer](#linjer-som-sköts-av-en-tågledare)
- **Stationer utan surfplatta** klareras per telefon, tillsammans med dem som har en.
- **En tågjournal** över allt som görs. Efter en omstart fortsätter servern där den slutade.
- **En simulator** som klarerar stationerna själv, så att du kan prova appen ensam.
- **Fem språk:** danska, engelska, norska, svenska och tyska. Varje stations sida är på stationens eget språk.
- **Öppen för andra klienter:** en webbtjänst för egna paneler, appar och andra system.

## Kom igång

1. Ladda ner servern för din dator från [utgåvorna](https://github.com/tellurianinteractive/Tellurian.Trains.Dispatch/releases).
   Det finns nedladdningar för Windows, Linux och Raspberry Pi. Du behöver inte installera .NET.
2. Packa upp den i en egen mapp, och starta `Tellurian.Trains.Dispatch.Server` från en terminal **i den mappen**.
3. Öppna `http://localhost` i en webbläsare. Första gången frågar sidan efter planfilen och klockans adress och namn.
4. Öppna `http://<serverdatorns adress>` på varje tågklarerares surfplatta, och välj stationen.

Servern använder port 80. Om porten är upptagen, eller kräver en särskild rättighet som på Linux, se
[Running the server](Tellurian.Trains.Dispatch.Server/README.md#running-the-server) (på engelska).

**För att prova utan anläggning eller klocka** startar du servern med [simulatorn](#simulator).
[Klientguiden](Clients/README.md#install-and-start-the-server) (på engelska) visar hur, steg för steg, med en testplan att ladda ner.

## Mer dokumentation

| Dokument | Om |
|---|---|
| [Servern](Tellurian.Trains.Dispatch.Server/README.md) (på engelska) | Alla inställningar, klockor, källor för tidtabellen, stationssidorna i detalj och webbtjänsten |
| [Klienter](Clients/README.md) (på engelska) | Att skriva en egen klient: en vägledning, OpenAPI-beskrivningen och ett fungerande exempel |
| [Versionsnyheter](RELEASENOTES.md) (på engelska) | Vad som är nytt i varje version |
| [Biblioteket](#biblioteket) | Att använda reglerna för tågklarering i ett eget .NET-program |

## Så klareras ett tåg

Två tågklarerare samarbetar för att köra ett tåg från station A till station B:

| Steg | Vem | Knapp | Betydelse |
|---|---|---|---|
| 1 | A | **Begär** | Får jag sända tåget? |
| 2 | B | **Godkänn** eller **Avslå** | Ja, eller inte nu |
| 3 | A | **Avgått** | Tåget har avgått |
| 4 | B | **Ankommit** | Tåget är här |

- På tågets första station markerar tågklareraren först tåget som **Bemannat**, när det har sin förare.
- Tills tåget har avgått kan en godkänd begäran tas tillbaka med **Återkalla**.
- Där det finns en signal på vägen markerar den tågklarerare som styr den när tåget har **Passerat** den.
- Tågets nästa delsträcka kan klareras när tåget har avgått på den föregående.
- Spåret som ett tåg använder på en station kan ändras på stationens sida tills tåget har ankommit eller avgått.

### Bemanna och ställa in tåg

- Ett tåg som börjar på en plats utan tågklarerare, efter ett tidigare tåg i samma förartjänst samma dag, räknas som bemannat när
  tjänsten är bemannad. På en station med tågklarerare kontrolleras bemanningen igen, ifall föraren glömt att vända blad i tjänsten.
- Ett tåg kan ställas in på sin första station innan det kör. När det kör kan tågklareraren där det avgår ställa in det därifrån.
- Om ett tåg till en plats utan tågklarerare ställs in, ställs också tjänstens returtåg därifrån in, bara för det passet.
- Den senaste bemanningen eller inställelsen kan ångras. Ångras en inställelse kommer också returtåget tillbaka, och det kan även återställas för sig.

## Vem som har linjen

Ett tåg i taget har varje spår på linjen, från det att det begärs tills det har lämnat det. Under tiden kan inget annat tåg
begäras för det spåret: stationens sida talar om vilket tåg som har det. På dubbelspår har tågen i varje riktning sitt eget
spår. När tågets eget spår är upptaget och det andra är ledigt kan tåget begäras på det andra ("Begär vänster spår"), och
grannstationen ser vilket spår det gäller när den godkänner.

Där en tågklarerare styr en signal på vägen gäller regeln linjen fram till signalen: där kan ett tåg vänta, bakom ett annat
eller vid en förgrening.

## Avgång utan begäran

På en linje med dubbelspår hela vägen kan tågklarerarna i båda ändar komma överens om att tåg avgår utan att begäras och godkännas.
Det är avstängt om inte träffen slår på det, i serverns `appsettings.json`:

```json
"Dispatching": { "AllowDepartureWithoutRequest": true }
```

- **Båda stationerna kan föreslå det** på sin sida, och den andra godkänner eller avslår. Det gäller tåg i båda riktningarna.
- **När det är överenskommet** markerar tågklareraren tåget som **Avgått** direkt, när det är på stationen och dess spår är ledigt, och
  den andra markerar det som **Ankommit**. Fortfarande har ett tåg i taget varje spår.
- **På det andra spåret** begärs och godkänns ett tåg som vanligt. Det gäller även ett tåg som börjar på en plats längs linjen.
- **Båda stationerna kan återkalla det** när som helst, till exempel när spåren är fulla. Tåg på linjen ankommer som vanligt, och nästa tåg begärs.

Överenskommelsen finns i tågjournalen och finns kvar vid en omstart. Den upphör när någon av stationerna ställs in på att klareras per telefon.

## Stationer som klareras per telefon

En station vars tågklarerare saknar surfplatta eller dator markeras som **klareras per telefon** på startsidan,
med kryssrutan **Per telefon**. Valet behålls vid omstart. Tågklareraren i andra änden av varje linje dit gör dess
del i appen, efter ett telefonsamtal:

- **Sända ett tåg dit:** ett tåg som börjar här måste fortfarande vara bemannat. Inget begärs: efter samtalet tar
  tågklareraren emot tåget å telefonstationens vägnar, markerar det som avgått, och som ankommet när telefonstationen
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
När planen är gjord från en banritning där stationens alla schemalagda spår är kopplade ritas stationen med sina verkliga spår och växlar,
och även vägen till linjen är grön för ett tåg som är klarerat. Ett spår som inte leder till tågets linje är då märkt med ⚠ där spåret byts.
Flaggorna väljer språk för översikten och startsidan; annars är det webbläsarens.

En eller flera av tidtabellssträckorna kan väljas, och då visas bara de och tågen på dem; valet finns i sidans adress.

## Tågjournalen

Allt som tågklarerarna gör förs in i tågjournalen, med snabbklockans tid då det gjordes. Varje stations sida länkar till dess journal,
med den senaste posten först. Journalen visar också hur försenat varje tåg är, under dess tid på stationens sida.

Journalen sparas innan något visas, så efter en omstart eller krasch fortsätter servern där den slutade.
Den är en CSV-fil, `train-register.csv`, i mappen `State` i inställningsmappen, eller i `DispatchState:Folder`.
Den hör till sin tidtabell: med en annan tidtabell börjar journalen om från början.

## Simulator

Med `"Clock": { "Source": "Simulator" }` i `appsettings.json` klarerar servern själv, så att stationssidorna och tågöversikten kan provas utan
folk på varje station. Klockan går `Simulator:Speed` gånger fortare än verklig tid, normalt 10 (en minut är då 6 sekunder),
och mellanslag i serverns konsol pausar och återupptar den. På varje station gör en simulerad
tågklarerare det som är dags enligt tidtabellen: bemannar tåg, begär, godkänner, avsänder, passerar signaler och anmäler
ankomster, allt infört i tågjournalen. Den avslår, återkallar, ställer in och avbryter aldrig, och sänder aldrig ett tåg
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

## Biblioteket

Reglerna för tågklarering finns i egna .NET-bibliotek, som servern bygger på. Du kan använda dem i ett program med eget
användargränssnitt, egna data och egen klocka. Vill du bara göra ett annat användargränssnitt till servern, skriv en [klient](Clients/README.md) i stället.

| NuGet-paket | Innehåll |
|---|---|
| [Tellurian.Trains.Dispatch](https://www.nuget.org/packages/Tellurian.Trains.Dispatch) | Reglerna för tågklarering och varje tågs tillstånd |
| [Tellurian.Trains.Dispatch.Data](https://www.nuget.org/packages/Tellurian.Trains.Dispatch.Data) | Tidtabeller från Timetable Planner och XPLN, och tågjournalen i en fil. [Mer](Tellurian.Trains.Dispatch.Data/README.md) |
| [Tellurian.Trains.Dispatch.Diagrams](https://www.nuget.org/packages/Tellurian.Trains.Dispatch.Diagrams) | Spårplanens stil, EBICOS 900. [Mer](Tellurian.Trains.Dispatch.Diagrams/README.md) |

De kräver .NET 11.0 eller senare.

### Använda brokern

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

`broker.TrainPositionsAt` talar om var varje aktivt tåg är, och `broker.TrackUsesAt` vilket spår varje tåg använder.

### Integration

Implementera dessa gränssnitt för att integrera biblioteket:

#### IBrokerDataProvider
Tillhandahåller initialdata i en specifik ordning:
1. Driftplatser (stationer, signaler, hållplatser)
2. Spårsträckor (fysisk infrastruktur)
3. Tågledningssträckor (logiska vägar)
4. Tåg
5. Tågstationsanrop (tidtabellen)

#### ITrainRegisterProvider
Håller [tågjournalen](#tågjournalen): varje åtgärd som görs, varje ändrat spår, och varje station som ställs om till klarering per
telefon (`IBroker.SetDispatchedByPhoneAsync`). Varje post registreras innan brokern utför den, och brokern spelar upp dem i ordning när den
startar igen. `CsvTrainRegisterProvider` sparar journalen i en CSV-fil.

`ICompositeStateProvider`, som registrerar själva tillståndet i stället för åtgärderna, kan ges till brokern i stället.

#### ITime
Tiden som indata, oberoende av en viss klocka: klockan rapporterar varje ny snabbtid som en `ClockTime`, tiden på dygnet och dess dag: ett passnummer, en veckodag eller ingen när klockan inte använder dagar. `DispatchTime` håller den senaste (`IClock.Reading`), och `broker.OperatingTimeFrom(clock.Reading.Time)` avgör vilka tåg som är försenade och vilka som kommer; en veckodag räknas som passet från tidtabellens startdag.

### Modellen

#### Fysisk infrastruktur

**Driftplats** (Operation Place) är basen för alla platser där tåg trafikerar:
- **Station** – Bemannade platser där tåg stannar för passagerare eller gods
- **Signalkontrollerad plats** (Signal Controlled Place) – Blocksignaler, mötesspår eller korsningar som styrs av en tågklarerare
- **Annan plats** (Other Place) – Enkla hållplatser eller osignalerade korsningar

Varje driftplats har ett eller flera **spår** (Station Track) som representerar tillgängliga spår/plattformar, med egenskaper för visningsordning och plattformslängd (som indikerar möjlighet till passagerarutbyte).

**Spårsträcka** (Track Stretch) representerar den fysiska banan mellan två angränsande platser, med ett eller flera spår (enkelspår, dubbelspår etc.). Valfria egenskaper inkluderar längd (för grafisk visning och körtidsberäkningar) och CSS-klass (för UI-styling).

#### Logiska tågvägar

**Tågledningssträcka** (Dispatch Stretch) definierar den logiska vägen mellan två stationer. Den kan sträcka sig över flera spårsträckor och inkludera mellanliggande signalkontrollerade platser. Varje tågledningssträcka stöder dubbelriktad drift genom **tågledningssträckriktning** (Dispatch Stretch Direction). En valfri CSS-klassegenskap möjliggör UI-styling för att särskilja olika vägar.

#### Tåg

- **Tåg** (Train) – Identifieras av trafikföretag och tågnummer (t.ex. "SJ IC 123")
- **Tåguppehåll** (Train Station Call) – En planerad ankomst eller avgång vid en specifik plats och spår
- **Tågsektion** (Train Section) – Ett tågs förflyttning över en tågledningssträcka, från avgångsanrop till ankomstanrop

### Tillstånd

#### Tågtillstånd
```
Planned → Manned → Running → Completed
   ↓        ↓         ↓
Canceled Canceled  Aborted
```

Ett tåg går från planerat (Planned) till bemannat (Manned) och sedan i drift (Running). Det är Running från sin första avgång: det finns
ingen egen åtgärd för det. Reglerna beskrivs i [Bemanna och ställa in tåg](#bemanna-och-ställa-in-tåg).

##### Ångra tågtillstånd

Tågklarerare kan ångra vissa tågtillståndsändringar för att korrigera misstag. Ångringen återställer till det tillstånd tåget var i innan ändringen:

| Nuvarande tillstånd | Föregående tillstånd | Ångrar till | Visningsnamn |
|---------------------|---------------------|-------------|--------------|
| Manned | Planned | Planned | "Ångra bemannat" |
| Canceled | Planned | Planned | "Ångra inställt" |
| Canceled | Manned | Manned | "Ångra inställt" |
| Aborted | Running | Running | "Ångra avbrutet" |

Ångraåtgärden är endast tillgänglig omedelbart efter tillståndsändringen (en nivå av ångra). När det är ångrat återgår tåget till sitt tidigare tillstånd och ångra är inte längre tillgängligt förrän en ny tillståndsändring sker.

#### Tågledningstillstånd
```
None → Requested → Accepted → Departed → Arrived
                        ↓
                   Rejected/Revoked
```

Varje tågsektion spårar sin tågledningsframsteg oberoende, från första begäran genom avgång och ankomst.

#### Tågsektionssekvensering

Ett tågs resa består av flera tågsektioner länkade via egenskapen `Previous`:

- **Första sektionen** har ingen föregende sektion: Det är här tågtillståndsåtgärder (Manned, Canceled) är tillgängliga. Ett tåg måste vara Manned innan dess första avgång kan begäras.
- **Efterföljande sektioner**: Tågledningsåtgärder är endast tillgängliga efter att föregående sektion har avgått. Endast Aborted-åtgärden är tillgänglig för tågtillståndsändringar.

Detta säkerställer att tåg rör sig genom sin resa i sekvens - du kan inte begära avgång från station B innan tåget har lämnat station A.

### Åtgärder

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

### Kapacitet

Biblioteket upprätthåller kapacitetsbegränsningar på spårsträckenivå:

- **Spårtillgänglighet** – Varje fysiskt spår kan endast upptas av ett tåg åt gången
- **Riktningskonflikter** – På enkelspår blockeras motgående rörelser
- **Blocksektioner** – Signalkontrollerade platser delar upp sträckor i block, vilket möjliggör flera tåg med säkra avstånd

När ett tåg avgår upptar det den första spårsektionen. När det passerar varje kontrollpunkt avancerar det till nästa sektion och frigör den föregående för efterföljande tåg.

## Licens

GPL-3.0
