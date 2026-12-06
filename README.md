# Elpriskollen ⚡

![CI](https://github.com/DITT-GITHUB-NAMN/Elpriskollen/actions/workflows/ci.yml/badge.svg)

**När är det billigast att använda el?** Elpriskollen är ett REST-API i ASP.NET Core som hämtar
svenska elpriser (per kvart, elområde SE1–SE4) och väderprognoser, sparar dem och räknar ut
när det lönar sig att ladda bilen, köra tvättmaskinen eller diska.

```http
GET /prices/cheapest?area=SE3&hours=3
```

```json
{
  "area": "SE3",
  "hours": 3,
  "cheapest":    { "start": "2026-12-07T21:00:00+01:00", "end": "2026-12-08T00:00:00+01:00", "averageSekPerKwh": 1.1463 },
  "ifStartedNow": { "start": "2026-12-06T23:00:00+01:00", "end": "2026-12-07T02:00:00+01:00", "averageSekPerKwh": 1.6258 },
  "savingsPercent": 29.5
}
```

*Att vänta till i morgon kväll är alltså nästan 30 % billigare än att starta direkt.*

## Funktioner

- **Elpriser per kvart** för alla fyra elområden från [elprisetjustnu.se](https://www.elprisetjustnu.se)
- **Billigaste tidsfönstret** framåt i tiden, med besparing jämfört med att starta nu
- **Dygnsstatistik**: snitt, högsta/lägsta pris, billigaste och dyraste timmen samt förändring mot samma veckodag förra veckan
- **Pris + väder timme för timme**: temperatur och vind från [Open-Meteo](https://open-meteo.com) bredvid elpriset
- **Automatisk hämtning**: ett bakgrundsjobb hämtar dagens priser och, efter kl. 13, morgondagens
- **Lokal databas**: priserna sparas i SQLite så att externa API:er bara anropas när data saknas

## Endpoints

| Metod | Sökväg | Beskrivning |
|---|---|---|
| `GET` | `/prices/today?area=SE3` | Dagens priser per kvart |
| `GET` | `/prices/{datum}?area=SE3` | Priser för ett visst datum, t.ex. `/prices/2026-12-01` |
| `GET` | `/prices/cheapest?area=SE3&hours=3` | Billigaste sammanhängande perioden (1–24 timmar) från och med nu |
| `GET` | `/prices/stats?area=SE3&date=2026-12-06` | Dygnsstatistik och jämförelse med förra veckan |
| `GET` | `/overview?area=SE3&date=2026-12-06` | Snittpris, temperatur och vind per timme |
| `GET` | `/weather?area=SE3` | Väderprognos per timme |

`area` är elområdet: `SE1` (Luleå), `SE2` (Sundsvall), `SE3` (Stockholm) eller `SE4` (Malmö).
`date` är valfritt och är dagens datum som standard.

## Teknik

- **.NET 10 / C#**, ASP.NET Core Minimal API
- **Entity Framework Core** med **SQLite** och migrationer
- **BackgroundService** med `PeriodicTimer` för schemalagd hämtning
- **Typed HttpClient** mot två externa API:er
- **IMemoryCache** för väderprognoser
- **OpenAPI** + **Scalar** för interaktiv API-dokumentation
- **xUnit** med fejkad HTTP och klocka (`FakeTimeProvider`) samt SQLite i minnet
- **GitHub Actions** bygger och testar vid varje push

## Kom igång

Kräver [.NET 10 SDK](https://dotnet.microsoft.com/download). Ingen databasserver behövs: SQLite-filen skapas automatiskt.

```bash
git clone https://github.com/DITT-GITHUB-NAMN/Elpriskollen.git
cd Elpriskollen
dotnet run --project src/Elpriskollen.Api
```

Öppna sedan **http://localhost:5245**. Du hamnar på API-dokumentationen, där alla endpoints kan testas direkt i webbläsaren.

### Tester

```bash
dotnet test
```

Testerna går aldrig ut på internet: HTTP-anrop besvaras av en fejkad server och databasen är SQLite i minnet.

## Arkitektur

```
src/Elpriskollen.Api
├── Prices/       Elpriser: klient, tjänst, bakgrundsjobb, analys och endpoints
├── Weather/      Väder: Open-Meteo-klient och cache
├── Overview/     Kombinerar pris och väder per timme
├── Data/         EF Core: DbContext, entitet och migrationer
└── Program.cs    Konfiguration och dependency injection
tests/Elpriskollen.Tests
```

```mermaid
flowchart LR
    Client([Klient]) --> Endpoints
    Endpoints --> PriceService
    Endpoints --> WeatherService
    PriceFetcher[[PriceFetcher<br/>bakgrundsjobb]] --> PriceService
    PriceService -->|1. finns i databasen?| DB[(SQLite)]
    PriceService -->|2. annars hämta och spara| Elpris[elprisetjustnu.se]
    WeatherService -->|cache 30 min| OpenMeteo[Open-Meteo]
    Endpoints --> PriceAnalysis[PriceAnalysis<br/>ren logik]
```

Koden är organiserad **per funktion** (priser, väder, översikt) snarare än per teknisk typ, så att allt
som hör ihop ligger nära varandra.

## Designbeslut

**Cache-aside för elpriser.** Ett dygns priser ändras aldrig när de väl är publicerade. `PriceService`
läser därför först från databasen och anropar elprisetjustnu.se bara om dygnet saknas. Det gör API:t
snabbt (ca 6 ms mot ca 60 ms) och mindre beroende av en tredjepartstjänst. Ett unikt index på
(elområde, tidpunkt) stoppar dubbletter om två anrop sparar samtidigt.

**Väder cachas bara i minnet.** Prognoser uppdateras hela tiden och sparas därför inte, men Open-Meteo
anropas högst en gång per halvtimme och elområde. Om väder-API:t ligger nere visar `/overview` ändå priserna.

**Självläkande bakgrundsjobb.** Jobbet kör inte "exakt kl. 13". Det vaknar var 30:e minut och hämtar det
som saknas. Försenade priser eller en omstart av appen tas därför igen automatiskt. Fel loggas i stället för
att krascha appen.

**Glidande fönster, O(n).** Billigaste perioden hittas med en enda genomgång: nästa pris läggs till och
det som faller ur fönstret dras bort. Ett test jämför algoritmen med en "prova alla"-lösning på slumpade
data för att bevisa att den räknar rätt.

**Svensk tid överallt.** Elpriser gäller svenska dygn. All tidslogik går via `TimeProvider` och tidszonen
`Europe/Stockholm`, så att sommartid och midnatt blir rätt oavsett var servern står. Det gör också
tidsberoende kod testbar.

**SQLite i stället för en databasserver.** Den som klonar repot kan köra direkt. Tack vare EF Core är ett
byte till PostgreSQL eller SQL Server i princip ett annat NuGet-paket och en rad i `Program.cs`.

## Möjliga förbättringar

- Enkel webbsida med graf över dygnets priser
- Notiser (t.ex. e-post eller push) när priset är ovanligt lågt
- Docker-image och driftsättning i molnet
- Integrationstester av hela HTTP-flödet med `WebApplicationFactory`

## Datakällor

- Elpriser: [Elpriset just nu.se](https://www.elprisetjustnu.se)
- Väder: [Open-Meteo](https://open-meteo.com) ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/))

## Licens

[MIT](LICENSE)
