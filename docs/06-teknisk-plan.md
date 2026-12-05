# 06 – Teknisk plan

## Domänmodell

Bygger på antagandena i [02 – Kundfrågor](02-kundfragor.md). Inloggningens tabeller (Identity och refresh tokens) är
utelämnade, eftersom de är desamma som i vecka 4.

```mermaid
erDiagram
    CUSTOMER ||--o{ APP_USER : "har användare"
    CUSTOMER ||--o{ RETURN_ORDER : "skickar in"
    APP_USER ||--o{ RETURN_ORDER : "skapar"
    RETURN_ORDER ||--|{ BEARING : "innehåller"
    BEARING ||--o{ STATUS_CHANGE : "har historik"
    BEARING ||--o{ DECISION : "har beslut"
    APP_USER ||--o{ DECISION : "fattar"
    APP_USER |o--o{ BEARING : "äger inspektionen"
    DECISION ||--|{ DECISION_DAMAGE : "anger"

    CUSTOMER {
        int Id PK
        string Name
    }
    APP_USER {
        string Id PK
        string Email
        string Role "Kund, Tekniker, Centrumchef"
        int CustomerId FK "bara för kunder"
    }
    RETURN_ORDER {
        int Id PK
        string OrderNumber UK "RO-1042"
        int CustomerId FK
        string CreatedById FK
        string CustomerReference
        date RequestedDeliveryDate
        datetime CreatedAt
    }
    BEARING {
        int Id PK
        int ReturnOrderId FK
        string BearingType
        string SerialNumber "unik inom ordern"
        string Status
        string InspectorId FK "sätts vid Starta"
        datetime ReceivedAt
    }
    STATUS_CHANGE {
        int Id PK
        int BearingId FK
        string FromStatus
        string ToStatus
        string ChangedById FK
        datetime ChangedAt
    }
    DECISION {
        int Id PK
        int BearingId FK
        string Outcome "Renovera, Reparera, Skrota"
        string CustomerComment
        string InternalComment
        string ChangeReason "krävs om beslutet ändras"
        string DecidedById FK
        datetime DecidedAt
        bool IsCurrent
    }
    DECISION_DAMAGE {
        int DecisionId FK
        string DamageType "Sprickbildning, Korrosion, Slitage, Överhettning, Annat"
    }
```

**Varför så här:**
- **Kunden hör till ett företag (`Customer`)**, inte tvärtom. Filtret på `CustomerId` ger att kollegor ser samma ordrar (antagande 1).
- **Beslut sparas som rader, inte som ett fält på lagret.** Ett ändrat beslut blir en ny rad med `IsCurrent`, och den gamla finns kvar (antagande 2, MB-4). Ingen endpoint tar bort ett beslut.
- **Statusändringar sparas med tidpunkt.** Tidslinjen för kunden och ledtiden för chefen räknas från samma tabell (antagande 9).
- **Två kommentarer** på beslutet: en till kunden och en intern (antagande 6). Kundens DTO har inte det interna fältet.
- **Skadetyper är en fast lista** (enum), så att de går att räkna på (antagande 5).

### Statusflöde

```mermaid
stateDiagram-v2
    [*] --> Registrerad: kunden skickar ordern
    Registrerad --> Mottagen: tekniker bockar av
    Registrerad --> Saknas: fanns inte i paketet
    Mottagen --> Inspekteras: Starta
    Inspekteras --> Beslutad: beslut sparat
    Beslutad --> IArbete: Renovera eller Reparera
    Beslutad --> Klar: Skrota
    IArbete --> Klar
    Klar --> Skickad: Renovera eller Reparera
    Saknas --> [*]
    Klar --> [*]: Skrota
    Skickad --> [*]
```

Domänregler i entiteten `Bearing`, med enhetstester:
- Bara övergångarna i diagrammet är tillåtna. Allt annat ger `InvalidStatusTransitionException`, som blir 409.
- Beslutet kan ändras i *Beslutad* och *I arbete*, men inte i *Klar* eller *Skickad* (409).
- *Skrota* och *Reparera* kräver minst en skadetyp. En ändring av beslutet kräver `ChangeReason`.
- Bara den tekniker som äger inspektionen (`InspectorId`) får fatta eller ändra beslutet (403).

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

Alla svar på fel följer ProblemDetails. 401 = inte inloggad, 403 = fel roll, 404 = finns inte *eller* hör till en
annan kund, 409 = otillåten statusändring, 429 = för många försök.

| Metod | URL | Roll | Svar | Story |
|---|---|---|---|---|
| POST | `/api/auth/login` | Anonym | 200 med tokens, 401, 429 | US-4.1, MB-6 |
| POST | `/api/auth/refresh` | Anonym | 200 med nya tokens, 401, 429 | US-4.2 |
| POST | `/api/auth/logout` | Anonym | 204 | US-4.3 |
| GET | `/api/auth/me` | Inloggad | 200 med id, roll och kund | US-4.1 |
| GET | `/api/orders` | Kund | 200 med företagets ordrar och sammanfattning | US-1.2 |
| POST | `/api/orders` | Kund | 201 med ordernummer, 400 | US-1.1, MB-5 |
| GET | `/api/orders/{id}` | Kund (eget företag), tekniker | 200 med lager, 404 | US-1.3, MB-1 |
| GET | `/api/orders/by-number/{orderNumber}` | Tekniker | 200, 404 | US-2.1 |
| POST | `/api/orders/{id}/receive` | Tekniker | 200, 404, 409 | US-2.1 |
| GET | `/api/bearings/{id}` | Kund (eget företag), tekniker, centrumchef | 200 (kundens DTO utan interna fält), 404 | US-1.4, MB-1, MB-2 |
| GET | `/api/bearings/queue` | Tekniker | 200 med *Mina påbörjade* och mottagna lager, äldst först | US-2.4 |
| POST | `/api/bearings/{id}/start` | Tekniker | 200, 409 | US-2.2 |
| POST | `/api/bearings/{id}/decisions` | Tekniker (ägaren) | 201, 400, 403, 409 | US-2.2, US-2.3, MB-3, MB-4 |
| POST | `/api/bearings/{id}/status` | Tekniker (ägaren) | 200, 403, 409 | US-2.6 |
| GET | `/api/dashboard?days=30` | Centrumchef | 200 med medianledtid, andel renoverade och lager som legat länge | US-3.1, US-3.2, US-3.4, MB-2 |

Ingen endpoint tar bort ett beslut eller en statusändring (MB-4). `CustomerId`, `Status` och `Decision` tas aldrig
från anropet när en order skapas (MB-5).

## Behörighetsmatris

Varje rad blir minst ett integrationstest. Tekniker och centrumchef hör inte till någon kund och ser alla kunders
ordrar i centret.

### Vad får varje roll göra?

| Handling | Kund | Tekniker | Centrumchef | Anonym |
|---|---|---|---|---|
| Logga in, förnya och logga ut | ✅ | ✅ | ✅ | ✅ |
| Skicka in returorder | ✅ till eget företag | ❌ 403 | ❌ 403 | ❌ 401 |
| Lista ordrar | ✅ eget företag | ❌ 403 (använder kön) | ❌ 403 | ❌ 401 |
| Öppna en order | ✅ eget företag, annars 404 | ✅ alla | ❌ 403 | ❌ 401 |
| Öppna ett lager | ✅ eget företag, annars 404 | ✅ alla | ✅ alla | ❌ 401 |
| Ta emot en order | ❌ 403 | ✅ | ❌ 403 | ❌ 401 |
| Se arbetskön | ❌ 403 | ✅ | ❌ 403 | ❌ 401 |
| Starta inspektion | ❌ 403 | ✅ om ingen annan har startat | ❌ 403 | ❌ 401 |
| Fatta eller ändra beslut | ❌ 403 | ✅ bara egen inspektion, annars 403 | ❌ 403 | ❌ 401 |
| Flytta lagret till nästa steg | ❌ 403 | ✅ bara egen inspektion | ❌ 403 | ❌ 401 |
| Ta bort beslut eller historik | ❌ | ❌ | ❌ | ❌ (ingen endpoint) |
| Se översikten | ❌ 403 | ❌ 403 | ✅ | ❌ 401 |

### Vilken data ser varje roll?

| Data | Kund | Tekniker | Centrumchef |
|---|---|---|---|
| Ordrar och lager | Bara eget företags | Alla | Alla (via översikten) |
| Status och tidslinje | ✅ | ✅ | ✅ |
| Beslut och skadetyp | ✅ | ✅ | ✅ |
| Kommentar till kunden | ✅ | ✅ | ✅ |
| Intern kommentar | ❌ saknas i svaret | ✅ | ✅ |
| Vilken tekniker som inspekterade | ❌ saknas i svaret | ✅ | ✅ |
| Tidigare beslut och motivering | Bara att beslutet ändrats | ✅ | ✅ |
| Andra kunders namn och ordrar | ❌ | ✅ | ✅ |
| Statistik för centret | ❌ | ❌ | ✅ |

## Mätvärden

Två mätvärden som visar om lösningen löser problemet i [01](01-foretaget.md): kunderna ringer för att de inte ser
status, och ingen följer ledtiden. Båda mäts på riktigt i Del B, med testdata, och redovisas i README.

| Mätvärde | Hur det mäts | Nuläge | Mål |
|---|---|---|---|
| **Ledtid från mottaget till beslut** | Median av tiden mellan statusändringarna *Mottagen* och *Beslutad* (`STATUS_CHANGE`), senaste 30 dagarna. Visas i översikten. | Okänt: följs inte i dag (antagande 9) | Median under 5 arbetsdagar, och synlig varje vecka |
| **Statusfrågor som kunden löser själv** | Andel av kundernas frågor om status som besvaras i appen i stället för via telefon. I Del B mäts det som antal öppningar av lagrets detaljvy per order, jämfört med ett antaget nuläge på 1 samtal per order. | Antaget: ungefär 1 samtal per order | Minst 80 % av ordrarna följs i appen utan samtal |

Det andra mätvärdet är en approximation: appen kan inte se telefonsamtal. I reflektionen redovisar jag hur det
skulle mätas hos en riktig kund (räkna samtal till kundtjänst före och efter).
