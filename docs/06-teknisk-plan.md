# 06 – Teknisk plan

## Domänmodell

_Väntar på kundsvaren (fråga 1–7 i [02 – Kundfrågor](02-kundfragor.md)): steg i flödet, fält i ordern och vad teknikern dokumenterar._

```mermaid
erDiagram
```

## Arkitektur

```mermaid
flowchart LR
    subgraph Klient["Webbläsare (dator och surfplatta)"]
        UI["React + TypeScript (Vite)<br/>TanStack Query<br/>access token i minnet"]
    end

    subgraph Api["Returspår API: .NET 10 Web API"]
        direction TB
        C["Api<br/>controllers, auth, rate limiting,<br/>ProblemDetails"]
        A["Application<br/>services, DTO:er, FluentValidation,<br/>interfaces"]
        D["Domain<br/>entiteter och domänregler<br/>(inga beroenden)"]
        I["Infrastructure<br/>EF Core, migrations, repositories,<br/>Identity, tokens"]
        C --> A --> D
        I --> A
        I --> D
    end

    DB[("SQL Server<br/>lokalt: docker compose<br/>drift: Azure SQL")]

    UI -- "HTTPS, JSON<br/>Authorization: Bearer" --> C
    I --> DB

    GH["GitHub Actions<br/>bygg, test, Docker-image"] -. "CD vid merge till main" .-> Api
```

Pilarna i API:t visar vilka projekt som refererar vilka. `Domain` refererar ingenting, så entiteterna kan inte råka bero på EF Core eller HTTP. `Infrastructure` implementerar interfacen som `Application` definierar, och `Api` kopplar ihop allt i `Program.cs`.

### Tekniska beslut

| Område | Beslut | Bortvalt och varför |
|---|---|---|
| Arkitektur | Clean Architecture med fyra projekt: `Domain`, `Application`, `Infrastructure`, `Api`. | Lager som mappar i ett projekt: lagren blir bara en överenskommelse, medan projektreferenser låter kompilatorn hålla dem isär. CQRS med MediatR: ett lager till som inte behövs för tre roller, och paketet har gått över till betallicens. |
| Databas | SQL Server med EF Core-migrations från dag ett. Lokalt i docker compose (eller LocalDB), i drift Azure SQL. | SQLite: migrations är skrivna för en viss databastyp, så SQLite lokalt och SQL Server i drift fungerar inte ihop. I en container töms SQLite dessutom vid varje driftsättning. |
| Inloggning | ASP.NET Core Identity, JWT (15 min), refresh tokens som roteras och tak för inloggningsförsök, som i vecka 4. | Cookies: säkrare mot XSS, men kräver CSRF-skydd när frontend och API ligger på olika origins. Extern inloggning (Entra ID, Auth0): onödigt beroende för påhittade testkonton. |
| Kundisolering | Kundens id som claim i token och ett global query filter i EF Core på `CustomerId`. | Filter för hand i varje fråga: ett glömt filter läcker en annan kunds ordrar. Med global query filter blir glömska stängd, inte öppen. |
| Validering | FluentValidation för DTO:er (obligatoriska fält, längd, format). Domänregler i entiteterna, till exempel att ett beslut inte får ändras när det redan är låst. | Bara DataAnnotations: fungerar för format, men reglerna blir svårare att testa och samla. Validatorn anropas uttryckligen, eftersom paketets automatiska validering i ASP.NET är avvecklad. |
| Felhantering | `AddProblemDetails` och en egen `IExceptionHandler` som översätter domänfel: saknas → 404, otillåten statusändring → 409. Inga stacktraces i drift. | Result-mönstret (`Result<T>`): mer kod i varje service och controller för liten vinst i en app av den här storleken. Undantag räcker för fel som inte ska hända. |
| Frontend | React, TypeScript och Vite. TanStack Query för hämtning, cache, laddnings- och feltillstånd. Responsiva vyer, eftersom teknikern använder surfplatta. | Blazor: hela stacken i C#, men kursen och de flesta jobbannonser är React. Egen `useEffect`-hämtning: mer kod för laddning och fel i varje vy. |
| Tester | Integrationstester med `WebApplicationFactory` mot SQL Server i Testcontainers. Enhetstester för domänregler och validatorer. Vitest för formulären. | SQLite eller EF Core InMemory i testerna: annan databas än i drift, migrations testas inte, och InMemory saknar relationer och constraints. Playwright: inte ett krav, kan läggas till om tid finns. |
| Drift | Docker och docker compose. GitHub Actions bygger och testar varje PR och driftsätter vid merge till `main`. Mål: Azure (Container Apps eller App Service) med Azure SQL. | Reserv om Azure krånglar: API-containern på Render, databasen kvar i Azure SQL. Då ändras bara var containern körs, inte databasen eller migrations. |

## Säkerhet

Samma grund som i vecka 4, Övning 1–13:

- **Allt kräver inloggning** om det inte står `[AllowAnonymous]` (fallback-policy). En ny endpoint som någon glömmer att skydda är stängd från början.
- **Lösenord** hashas med Identitys `PasswordHasher` (PBKDF2). Minst 12 tecken, inga krav på teckentyper. Lockout efter 5 fel.
- **Access token** (JWT, HS256) lever 15 minuter och innehåller `sub`, `role` och kundens id. Signeringsnyckeln finns bara i user-secrets lokalt och i miljövariabler i drift, aldrig i repot.
- **Refresh token**: 32 slumpade byte, bara hashen sparas. Varje användning byter ut den mot en ny. En redan använd token som dyker upp igen återkallar hela kedjan. Kedjan lever högst 7 dagar.
- **Tak för inloggningsförsök**: 5 per minut och IP-adress på login, register och refresh, med `Retry-After`. I drift bakom en proxy krävs `ForwardedHeaders`, annars får alla samma IP.
- **Statuskoder**: 401 när vi inte vet vem du är, 403 när rollen inte räcker, 404 för en annan kunds data (så att det inte läcker att den finns).
- **CORS** bara för frontendens origin. Säkerhetsheaders (`nosniff`, `X-Frame-Options: DENY` med flera) på alla svar.
- **Rollen sätts aldrig från requesten.** Nya kundanvändare blir alltid kund i det företag inbjudan gäller.

Hur detta prövas mot den driftsatta appen dokumenteras i `docs/sakerhet` i Del B.

## Teststrategi

- **Behörighetsmatrisen är testplanen.** Varje rad i matrisen nedan blir ett integrationstest, både det som ska fungera och det som ska nekas.
- **Varje acceptanskriterium och missbruksberättelse** i [04 – User stories](04-user-stories.md) har minst ett test. Testnamnet säger vilket.
- **Statuskoden kontrolleras först** i varje test, sedan innehållet.
- **Mutationskontroll** av de viktigaste skydden: ta bort kundfiltret eller en policy, se att testerna blir röda, återställ.
- **Gränsfall** för tider, till exempel att en refresh token fungerar efter 6 dagar men inte efter 8 (med `FakeTimeProvider`).
- CI kör alla tester på varje PR. En röd PR mergas inte.

## API-endpoints

_Väntar på kundsvaren._

| Metod | URL | Roll | Svar |
|---|---|---|---|
| POST | `/api/auth/login` | Alla (anonym) | 200 med tokens, 401, 429 |
| POST | `/api/auth/refresh` | Alla (anonym) | 200 med nya tokens, 401, 429 |
| POST | `/api/auth/logout` | Alla (anonym) | 204 |
| GET | `/api/auth/me` | Inloggad | 200 med id, roll och kund |
| | | | |

## Behörighetsmatris

_Väntar på kundsvaren (fråga 4 och 6)._

### Vad får varje roll göra?

| Handling | Kund | Tekniker | Centrumchef |
|---|---|---|---|
| | | | |

### Vilken data ser varje roll?

| Data | Kund | Tekniker | Centrumchef |
|---|---|---|---|
| | | | |

## Mätvärden

_Väntar på kundsvaren (fråga 8 och 9)._

| Mätvärde | Hur det mäts | Nuläge | Mål |
|---|---|---|---|
| | | | |
