# 06 – Teknisk plan

## Domänmodell

Bygger på kundsvaren i [02 – Kundfrågor](02-kundfragor.md). Inloggningens tabeller (Identity och refresh tokens) är
utelämnade, eftersom de är desamma som i vecka 4.

```mermaid
erDiagram
    CUSTOMER ||--o{ APP_USER : "har användare"
    CUSTOMER ||--o{ RETURN_ORDER : "skickar in"
    APP_USER ||--o{ RETURN_ORDER : "skapar"
    RETURN_ORDER ||--|{ BEARING : "innehåller"
    BEARING_TYPE ||--o{ BEARING : "är av typ"
    BEARING ||--o{ STATUS_CHANGE : "har historik"
    BEARING ||--o{ ASSIGNMENT_CHANGE : "har flyttats"
    BEARING ||--o{ DECISION : "har beslut"
    APP_USER ||--o{ DECISION : "fattar"
    APP_USER |o--o{ BEARING : "äger"
    RETURN_ORDER ||--o{ ORDER_VIEW : "har öppnats"
    APP_USER ||--o{ ORDER_VIEW : "öppnar"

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
        string ContactPerson
        string CustomerReference "frivillig"
        datetime CreatedAt
        datetime ReceivedAt "när paketet togs emot"
        string ReceivedById FK "teknikern"
    }
    BEARING_TYPE {
        int Id PK
        string Name "till exempel 6205, 6310"
        decimal WeightKg
    }
    BEARING {
        int Id PK
        int ReturnOrderId FK
        int BearingTypeId FK
        string Size
        string SerialNumber "unik inom ordern"
        string Status
        string OwnerId FK "sätts vid Starta, chefen kan flytta"
        datetime StartedAt "när inspektionen startades"
        string ReceiptComment "lager som inte stod på ordern"
        bool Unannounced "stod inte på ordern, kunden ser markeringen"
        datetime ReceivedAt
    }
    STATUS_CHANGE {
        int Id PK
        int BearingId FK
        string FromStatus "tom för lagrets första status"
        string ToStatus
        string ChangedById FK
        datetime ChangedAt
    }
    ORDER_VIEW {
        int Id PK
        int ReturnOrderId FK
        string UserId FK "kunden"
        datetime ViewedAt "mätvärde 2"
    }
    ASSIGNMENT_CHANGE {
        int Id PK
        int BearingId FK
        string FromOwnerId FK
        string ToOwnerId FK
        string ChangedById FK "centrumchefen"
        datetime ChangedAt
    }
    DECISION {
        int Id PK
        int BearingId FK
        int DamageClass "1–4"
        string Outcome "Renovera, Reparera, Skrota"
        list DamageTypes "Sprickbildning, Korrosion, Slitage, Överhettning, Annat"
        string DeviationReason "krävs om beslutet avviker från klassens förslag"
        string CustomerComment
        string InternalComment
        string ChangeReason "krävs om beslutet ändras"
        string DecidedById FK
        datetime DecidedAt
        bool IsCurrent
    }
```

**Varför så här:**
- **Kunden hör till ett företag (`Customer`)**, inte tvärtom. Filtret på `CustomerId` ger att kollegor ser samma ordrar (svar 1).
- **Beslut sparas som rader, inte som ett fält på lagret.** Ett ändrat beslut blir en ny rad med `IsCurrent`, och den gamla finns kvar (svar 2, MB-4). Ingen endpoint tar bort ett beslut.
- **Skadeklass 1–4 på varje beslut** (svar 5). Klassen föreslår beslutet, och en avvikelse sparas med `DeviationReason` (Martins fråga 6).
- **Lagertyp är en egen tabell med vikt** (svar 8). Besparingen räknas från vikten och behöver inte sparas separat.
- **Statusändringar och flyttar sparas med tidpunkt.** Tidslinjen för kunden och ledtiden för chefen räknas från `STATUS_CHANGE` (svar 9). Chefens flytt av ett lager syns i `ASSIGNMENT_CHANGE` (svar 4).
- **Två kommentarer** på beslutet: en till kunden och en intern (svar 6). Kundens DTO har inte det interna fältet, och inte heller ägaren.
- **Skadetyper är en fast lista** (enum), så att de går att räkna på (svar 5). De sparas som en lista på beslutet (en `text[]`-kolumn i Postgres), eftersom de bara läses tillsammans med beslutet.
- **Lagret och ordern har en version** (Postgres `xmin`). Två tekniker som sparar samma lager samtidigt ger 409 för den som sparar sist, i stället för att den ena skriver över den andra.

### Statusflöde

```mermaid
stateDiagram-v2
    [*] --> Registrerad: kunden skickar ordern
    [*] --> Mottagen: lager som inte stod på ordern
    Registrerad --> Mottagen: tekniker bockar av
    Registrerad --> Saknas: fanns inte i paketet
    Mottagen --> Inspekterad: beslut sparat
    Inspekterad --> UnderArbete: Renovera eller Reparera
    Inspekterad --> Skrotad: Skrota
    UnderArbete --> SkickadTillbaka
    UnderArbete --> Skrotad: beslutet ändrat till Skrota (US-2.3, ger 409 tills dess)
    Saknas --> [*]
    Skrotad --> [*]
    SkickadTillbaka --> [*]
```

Domänregler i domänen (`Bearing` och `SavedSteelRule`), med enhetstester:
- Bara övergångarna i diagrammet är tillåtna. Allt annat ger `InvalidStatusTransitionException`, som blir 409.
- Skadeklass 1–4 krävs. Klass 1–2 föreslår *Renovera*, 3 *Reparera* och 4 *Skrota*. Ett annat beslut kräver `DeviationReason`, annars 400.
- *Skrota* och *Reparera* kräver minst en skadetyp (400).
- Beslutet kan ändras i *Inspekterad* och *Under arbete*, men inte i *Skickad tillbaka* eller *Skrotad* (409). En ändring kräver `ChangeReason`.
- Bara den tekniker som äger lagret (`OwnerId`) får fatta eller ändra beslutet (403). Ett lager som ingen har startat ger också 403.
- Bara centrumchefen får byta ägare (403), bara till en tekniker (400) och inte när lagret är avslutat (409).
- Besparing för ett lager = 0,7 × lagertypens `WeightKg`, om det gällande beslutet är *Renovera* och lagret är *Skickat tillbaka*. Månaden räknas från när det skickades tillbaka, i svensk tid.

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
        I["Infrastructure<br/>EF Core, migrations, services,<br/>Identity, tokens"]
        C --> A --> D
        I --> A
        I --> D
    end

    DB[("Postgres<br/>lokalt: docker compose<br/>drift: Neon")]

    UI -- "HTTPS, JSON<br/>Authorization: Bearer" --> C
    I --> DB

    GH["GitHub Actions<br/>bygg och test"] -. "deploy hooks till Render<br/>vid merge till main" .-> Api
```

Pilarna i API:t visar vilka projekt som refererar vilka. Servicarna i `Infrastructure` använder EF Cores `DbContext` direkt, utan repositories: `DbContext` är redan ett repository, och ett lager till skulle bara skicka vidare anropen. `Domain` refererar ingenting, så entiteterna kan inte råka bero på EF Core eller HTTP. `Infrastructure` implementerar interfacen som `Application` definierar, och `Api` kopplar ihop allt i `Program.cs`.

### Tekniska beslut

| Område | Beslut | Bortvalt och varför |
|---|---|---|
| Arkitektur | Clean Architecture med fyra projekt: `Domain`, `Application`, `Infrastructure`, `Api`. | Lager som mappar i ett projekt: lagren blir bara en överenskommelse, medan projektreferenser låter kompilatorn hålla dem isär. CQRS med MediatR: ett lager till som inte behövs för tre roller, och paketet har gått över till betallicens. |
| Databas | Postgres med EF Core-migrations från dag ett. Lokalt i docker compose, i drift Neon. API:t kör migrations när det startar. | SQL Server och Azure SQL (planen i Del A): SQL Server kräver 2 GB minne och Renders gratisnivå har 512 MB. Läraren godkände Postgres. SQLite: migrations är skrivna för en viss databastyp, och i en container töms SQLite vid varje driftsättning. |
| Inloggning | ASP.NET Core Identity, JWT (15 min), refresh tokens som roteras och tak för inloggningsförsök, som i vecka 4. | Cookies: säkrare mot XSS, men kräver CSRF-skydd när frontend och API ligger på olika origins. Extern inloggning (Entra ID, Auth0): onödigt beroende för påhittade testkonton. |
| Kundisolering | Kundens id som claim i token och ett global query filter i EF Core på `CustomerId`. | Filter för hand i varje fråga: ett glömt filter läcker en annan kunds ordrar. Med global query filter blir glömska stängd, inte öppen. `OrderViews` (mätvärde 2) har inget eget filter: en rad sparas bara efter att filtret hittat kundens order, och tabellen läses bara av centrumchefens översikt. |
| Validering | FluentValidation för DTO:er (obligatoriska fält, längd, format). Domänregler i entiteterna, till exempel att ett beslut inte får ändras när det redan är låst. | Bara DataAnnotations: fungerar för format, men reglerna blir svårare att testa och samla. Validatorn anropas uttryckligen, eftersom paketets automatiska validering i ASP.NET är avvecklad. |
| Felhantering | `AddProblemDetails` och två små `IExceptionHandler`: `ValidationExceptionHandler` gör valideringsfel och brutna domänregler till 400 med fel per fält, och `DomainExceptionHandler` gör ett lager som ägs av en annan tekniker till 403 och en otillåten statusändring till 409. Något som saknas blir 404 direkt i controllern (servicen svarar null). Inga stacktraces i drift. | Result-mönstret (`Result<T>`): mer kod i varje service och controller för liten vinst i en app av den här storleken. Undantag räcker för fel som inte ska hända. |
| Frontend | React, TypeScript och Vite. TanStack Query för hämtning, cache, laddnings- och feltillstånd. Responsiva vyer, eftersom teknikern använder surfplatta. | Blazor: hela stacken i C#, men kursen och de flesta jobbannonser är React. Egen `useEffect`-hämtning: mer kod för laddning och fel i varje vy. |
| Tester | Integrationstester med `WebApplicationFactory` mot Postgres i Testcontainers. Enhetstester för domänregler och validatorer. Vitest för formulären. | SQLite eller EF Core InMemory i testerna: annan databas än i drift, migrations testas inte, och InMemory saknar relationer och constraints. Playwright: inte ett krav, kan läggas till om tid finns. |
| Drift | Docker och docker compose lokalt. GitHub Actions bygger och testar varje PR. Vid merge till `main` anropar CI Renders deploy hooks när alla jobb är gröna: API:t som Docker-container på Render, frontenden som Render Static Site och databasen i Neon. | Azure (Container Apps eller App Service med Azure SQL), som var målet i Del A: gick inte att använda med skolans konto. Renders automatiska driftsättning: den väntar inte på CI, så en röd commit kunde gå ut. |

## Säkerhet

Samma grund som i vecka 4, Övning 1–13:

- **Allt kräver inloggning** om det inte står `[AllowAnonymous]` (fallback-policy). En ny endpoint som någon glömmer att skydda är stängd från början.
- **Lösenord** hashas med Identitys `PasswordHasher` (PBKDF2). Minst 12 tecken, inga krav på teckentyper. Lockout efter 5 fel i rad, i 15 minuter, med samma svar som fel lösenord.
- **Access token** (JWT, HS256) lever 15 minuter och innehåller `sub`, `role` och kundens id. Signeringsnyckeln finns bara i user-secrets lokalt och i miljövariabler i drift, aldrig i repot.
- **Refresh token**: 32 slumpade byte, bara hashen sparas. Varje användning byter ut den mot en ny. En redan använd token som dyker upp igen återkallar hela kedjan. Kedjan lever högst 7 dagar.
- **Tak för inloggningsförsök**: 5 per minut och IP-adress, separat för login och refresh, med `Retry-After` (appen har ingen registrering, kontona skapas av seedern). I drift bakom Cloudflare och Renders proxy krävs `ForwardedHeaders` (`ForwardedHeaders__Enabled=true`), och adressen läses från `CF-Connecting-IP`, som Cloudflare sätter och skriver över om klienten skickar en egen. `X-Forwarded-For` och `True-Client-IP` går att förfalska, och anslutningen kommer från en av Renders interna lastbalanserare, så taket räknades annars per lastbalanserare ([#51](https://github.com/Burra17/returspar/issues/51), F4). Det förutsätter att API:t bara nås genom Cloudflare, vilket gäller för `onrender.com`. Saknas rubriken delar sådana anrop ett tak och en varning loggas. IPv6-adresser räknas per /64-nät, eftersom en användare normalt har ett helt sådant nät.
- **Statuskoder**: 401 när vi inte vet vem du är, 403 när rollen inte räcker, 404 för en annan kunds data (så att det inte läcker att den finns).
- **CORS** bara för frontendens origin. Säkerhetsheaders på alla svar: API:t sätter `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer` och `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`, och skickar ingen `Server`-header. Frontenden får `X-Frame-Options: DENY`, `Content-Security-Policy: frame-ancestors 'none'` och `Referrer-Policy: strict-origin-when-cross-origin` från `render.yaml`, där Render själv lägger till `nosniff` och HSTS. I compose sätter `nginx.conf` samma headers plus `nosniff` och döljer nginx-versionen. Frontenden skickar adressen till samma sajt, men aldrig till andra (`Referrer-Policy`), medan API:t aldrig skickar den.
- **Tokens i webbläsaren**: access token bara i minnet, refresh token i `sessionStorage` så att en omladdning av sidan inte loggar ut. Ingen av dem i `localStorage`, så de försvinner när fliken stängs.
- **Rollen sätts aldrig från requesten.** Appen har ingen registrering: kontona och deras roller skapas av seedern.
- **Demodata** (#49): med `Seed:DemoData=true` (compose och Render) skapar en andra seeder fyra påhittade ordrar med lager i alla statusar, genom domänens egna metoder så att historiken och besluten följer reglerna. Den känner igen sina ordrar på kundreferensen `DEMO-` och körs bara en gång. Av som standard, så att integrationstesterna börjar med en tom databas. Ett fel i den loggas och stoppar inte API:t.

Hur detta prövas mot den driftsatta appen dokumenteras i `docs/sakerhet` i Del B.

## Teststrategi

- **Behörighetsmatrisen är testplanen.** Varje rad i matrisen nedan blir ett integrationstest, både det som ska fungera och det som ska nekas.
- **Varje acceptanskriterium och missbruksberättelse** i [04 – User stories](04-user-stories.md) har minst ett test. Testnamnet säger vilket.
- **Statuskoden kontrolleras först** i varje test, sedan innehållet.
- **Mutationskontroll** av de viktigaste skydden: ta bort kundfiltret eller en policy, se att testerna blir röda, återställ.
- **Gränsfall** för tider, till exempel att en refresh token fungerar efter 6 dagar men inte efter 8 (med `FakeTimeProvider`).
- CI kör alla tester på varje PR. En röd PR mergas inte.

### Missbruksberättelser och deras tester

Integrationstesterna som bevisar att det som ska nekas nekas. Varje rad läggs till i PR:en som stänger berättelsen. Samma berättelser prövades också med curl mot den driftsatta appen, se [sakerhet.md](sakerhet.md).

| Berättelse | Det som nekas | Tester |
|---|---|---|
| [MB-1](https://github.com/Burra17/returspar/issues/37) | Ett annat företags order eller lager ger 404. Teknikerns adress för lagret ger kunden 403 | `OrderDetailTests.MB1_ett_annat_foretags_order_ger_404`, `CustomerBearingTests.MB1_ett_annat_foretags_lager_ger_404`, `CustomerBearingTests.MB1_kunden_far_403_pa_teknikerns_adress_for_lagret` |
| [MB-2](https://github.com/Burra17/returspar/issues/38) | Kundens svar saknar interna fält. Översikten ger kunden 403 | `OrderDetailTests.MB2_svaret_har_inga_interna_falt`, `CustomerBearingTests.MB2_svaret_saknar_intern_kommentar_motivering_och_tekniker`, `DashboardTests.MB2_kund_och_tekniker_far_403` |
| [MB-3](https://github.com/Burra17/returspar/issues/39) | En kollegas lager ger 403, och beslutet och statusen är oförändrade | `RecordDecisionTests.MB3_en_kollegas_lager_ger_403_och_beslutet_ar_oforandrat`, `RecordDecisionTests.MB3_en_kollegas_lager_med_beslut_ger_403_och_beslutet_ar_oforandrat`, `MoveBearingTests.MB3_en_kollegas_lager_ger_403_och_ar_oforandrat`, `MoveBearingTests.MB3_en_kollegas_lager_ger_403_aven_utan_steg` |
| [MB-4](https://github.com/Burra17/returspar/issues/40) | Ett nytt beslut på ett lager som är *Skrotad* eller *Skickad tillbaka* ger 409. `DELETE` på beslut eller status ger 405. Beslutet och statusen är oförändrade | `HistoryTests.MB4_ett_avslutat_lager_ger_409_vid_nytt_beslut_och_ar_oforandrat`, `HistoryTests.MB4_det_finns_ingen_adress_for_att_ta_bort_historiken` |
| [MB-5](https://github.com/Burra17/returspar/issues/41) | En order med ett annat företag och en egen status sparas ändå på kundens företag med lagren *Registrerad*. Kund och centrumchef får 403 på teknikerns adress för beslut | `CreateOrderTests.MB5_ordern_hor_till_mitt_foretag_och_lagren_ar_registrerade_oavsett_anropet`, `RecordDecisionTests.MB5_bara_tekniker_far_fatta_beslut` |
| [MB-6](https://github.com/Burra17/returspar/issues/42) | Det sjätte inloggningsförsöket inom en minut ger 429, även när anropen går genom olika lastbalanserare hos Render, och utan att andra användare stängs ute. Fem fel lösenord låser kontot | `RateLimitTests.Sjatte_inloggningen_inom_en_minut_svarar_429_med_Retry_After`, `RateLimitTests.Taket_galler_aven_nar_anropen_gar_genom_olika_lastbalanserare`, `RateLimitTests.Taket_galler_per_anvandarens_adress_och_inte_per_lastbalanserare`, `RateLimitTests.Adresser_som_klienten_sjalv_skickar_raknas_inte`, `RateLimitTests.IPv6_raknas_per_64_nat`, `LockoutTests.Efter_fem_fel_losenord_ar_kontot_last_och_svaret_detsamma` |
| [MB-7](https://github.com/Burra17/returspar/issues/44) | En tekniker som startar en kollegas lager får 403, och ägaren är oförändrad. Kund och centrumchef får 403 på start. Flytten via `assignee` testas med US-3.5 | `WorkQueueTests.MB7_en_kollegas_lager_ger_403_med_vem_som_ager_det_och_agaren_ar_oforandrad`, `WorkQueueTests.MB7_bara_tekniker_ser_kon_och_far_starta` |

## API-endpoints

Alla svar på fel följer ProblemDetails. 401 = inte inloggad, 403 = fel roll eller ett lager som en annan tekniker äger, 404 = finns inte *eller* hör till en
annan kund, 409 = otillåten statusändring, 429 = för många försök.

| Metod | URL | Roll | Svar | Story |
|---|---|---|---|---|
| POST | `/api/auth/login` | Anonym | 200 med tokens, 401, 429 | US-4.1, MB-6 |
| POST | `/api/auth/refresh` | Anonym | 200 med nya tokens, 401, 429 | US-4.2 |
| POST | `/api/auth/logout` | Anonym | 204 | US-4.3 |
| GET | `/api/auth/me` | Inloggad | 200 med id, roll, kundens id och företagets namn (null för tekniker och centrumchef) | US-4.1, [#87](https://github.com/Burra17/returspar/issues/87) |
| GET | `/api/orders` | Kund | 200 med företagets ordrar och sammanfattning | US-1.2 |
| GET | `/api/saved-steel` | Kund (eget företag) och centrumchef (alla). Tekniker får 403 | 200 med en rad per företag och månad (`customerName`, `month` som `yyyy-MM`, `kg`) för de senaste tolv månaderna, nyast först. Månader utan besparing saknas | US-3.3, MB-1 |
| GET | `/api/bearing-types` | Inloggad | 200 med lagertyper | US-1.1 |
| POST | `/api/orders` | Kund | 201 med ordernummer, 400 | US-1.1, MB-5 |
| GET | `/api/orders/{id}` | Kund (eget företag). Tekniker och centrumchef får 403 | 200 med ordern, antal per status och lagren (serienummer, typ, storlek, status, beslut, om lagret inte var anmält), 404 (finns inte eller annat företag). En hittad order sparas som öppnad (mätvärde 2) | US-1.3, MB-1, MB-2 |
| GET | `/api/orders/by-number/{orderNumber}` | Tekniker | 200, 404 | US-2.1 |
| POST | `/api/orders/{id}/receive` | Tekniker | 200, 400, 404, 409 (även lager som inte stod på ordern) | US-2.1 |
| GET | `/api/bearings/{id}` | Tekniker | 200 med ägaren, den interna kommentaren och motiveringen, 404 | US-2.2, US-2.6 |
| GET | `/api/orders/{orderId}/bearings/{id}` | Kund (eget företag). Tekniker och centrumchef får 403 | 200 med beslut, skadeklass, skadetyper, kommentaren till kunden, om beslutet ändrats och tidslinjen (status och tid). Ingen tekniker, intern kommentar eller motivering. 404 (finns inte, annan order eller annat företag). Ett hittat lager sparar ordern som öppnad (mätvärde 2) | US-1.4, MB-1, MB-2 |
| GET | `/api/bearings/queue` | Tekniker | 200 med *Mina påbörjade*, mottagna lager äldst först och *Mina i arbete* (`inProgress`: mina lager som är *Inspekterade* eller *Under arbete*, med dagar i steget) | US-2.4, US-2.6 |
| POST | `/api/bearings/{id}/start` | Tekniker | 200, 403 (ägs av annan), 409 (fel status eller samtidig start) | US-2.4 |
| POST | `/api/bearings/{id}/decisions` | Tekniker (ägaren) | 201, 400 (skadeklass saknas, avvikelse utan motivering, Skrota eller Reparera utan skadetyp), 403 (ägs av annan eller inte startat), 409 (redan beslutat) | US-2.2, US-2.3, MB-3, MB-4, MB-5 |
| POST | `/api/bearings/{id}/status` | Tekniker (ägaren) | 200 med lagret och `statusChangedAt`, 400 (steg saknas eller är okänt), 403 (ägs av annan eller inte startat), 404, 409 (steget följer inte statusflödet eller beslutet, eller samtidig flytt) | US-2.6, MB-3 |
| PUT | `/api/bearings/{id}/assignee` | Centrumchef (kommer med US-3.5, inte byggd) | 200, 400, 403, 404, 409 | US-3.5, MB-7 |
| GET | `/api/dashboard` | Centrumchef. Kund och tekniker får 403 | 200 med `leadTime`: medianen i dagar från *Mottagen* till beslut och till *Skickad tillbaka* för de senaste 30 dagarna, med antal lager. `medianDays` är null under tre lager. `followedInApp` (mätvärde 2): `followed` av `orders` ordrar med ett lager mottaget under perioden har kunden öppnat, `percent` är null under tre ordrar. US-3.2 och US-3.4 lägger till andel renoverade och lager som legat länge. Sparat stål har en egen adress, eftersom kunden också ser det. `?days=` kommer när en story behöver en annan period (UC-5 2a) | US-3.1, US-3.2, US-3.4, MB-2 |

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
| Öppna en order | ✅ eget företag, annars 404 | ❌ 403 (öppnar ordern med ordernumret vid mottagningen) | ❌ 403 (tills en vy i Epic 3 behöver det) | ❌ 401 |
| Öppna ett lager | ✅ eget företag, annars 404 (egen adress under ordern, utan interna fält) | ✅ alla (teknikerns vy) | ❌ 403 (tills en vy i Epic 3 behöver det) | ❌ 401 |
| Ta emot en order, även lager som inte stod på den | ❌ 403 | ✅ | ❌ 403 | ❌ 401 |
| Se arbetskön | ❌ 403 | ✅ | ❌ 403 | ❌ 401 |
| Starta inspektion | ❌ 403 | ✅ om ingen annan äger lagret | ❌ 403 | ❌ 401 |
| Fatta eller ändra beslut | ❌ 403 | ✅ bara lager man äger, annars 403 | ❌ 403 | ❌ 401 |
| Flytta lagret till nästa steg | ❌ 403 | ✅ bara lager man äger | ❌ 403 | ❌ 401 |
| Flytta lagret till en annan tekniker | ❌ 403 | ❌ 403 (MB-7) | ✅ bara till en tekniker, inte avslutade lager | ❌ 401 |
| Ta bort beslut eller historik | ❌ | ❌ | ❌ | ❌ (ingen endpoint) |
| Se översikten | ❌ 403 | ❌ 403 | ✅ | ❌ 401 |

### Vilken data ser varje roll?

| Data | Kund | Tekniker | Centrumchef |
|---|---|---|---|
| Ordrar och lager | Bara eget företags | Alla | Alla (via översikten) |
| Status och tidslinje | ✅ | ✅ | ✅ |
| Beslut, skadeklass och skadetyp | ✅ | ✅ | ✅ |
| Kommentar till kunden | ✅ | ✅ | ✅ |
| Intern kommentar | ❌ saknas i svaret | ✅ | ✅ |
| Vilken tekniker som inspekterade och äger lagret | ❌ saknas i svaret | ✅ | ✅ |
| Tidigare beslut och motivering | Bara att beslutet ändrats | ✅ | ✅ |
| Andra kunders namn och ordrar | ❌ | ✅ | ✅ |
| Sparat stål | ✅ bara eget företags | ❌ | ✅ per kund och månad |
| Statistik för centret | ❌ | ❌ | ✅ |

## Mätvärden

Tre mätvärden som visar om lösningen hjälper kunden. De två första gäller problemet i [01](01-foretaget.md): kunderna
ringer för att de inte ser status, och ingen följer ledtiden. Det tredje bad kunden om (svar 8 i
[02](02-kundfragor.md)). Alla mäts på riktigt i Del B, med testdata, och redovisas i README.

| Mätvärde | Hur det mäts | Nuläge | Mål |
|---|---|---|---|
| **Ledtid från mottaget till beslut** | Median av tiden mellan lagrets första *Mottagen* och första *Inspekterad* (`STATUS_CHANGE`), för lager som fått beslut de senaste 30 dagarna. Lager som inte stod på ordern räknas med. Under tre lager visas "För lite data". Medianen till *Skickad tillbaka* visas bredvid som andrahandsmått (svar 9). | Okänt: följs inte i dag | Median under 5 arbetsdagar, och synlig varje vecka |
| **Statusfrågor som kunden löser själv** | Andel av kundernas frågor om status som besvaras i appen i stället för via telefon. I Del B mäts det som andelen ordrar som kunden har öppnat i appen (ordern eller ett av dess lager minst en gång efter att ett lager togs emot), av ordrar med ett lager mottaget de senaste 30 dagarna. Under tre ordrar visas "För lite data". Andelen avrundas nedåt till hela procent, så att den inte ser ut att nå målet för tidigt. Nuläget antas vara 1 samtal per order. | Antaget: ungefär 1 samtal per order | Minst 80 % av ordrarna följs i appen utan samtal |
| **Sparat stål** | Summan av 0,7 × lagertypens vikt för renoverade lager som skickats tillbaka, per kund och månad (se domänreglerna). Kunden ser sin egen siffra, centrumchefen alla kunders. | Följs inte i dag | Siffran finns per kund och månad utan handräkning, och stämmer med testdatan i integrationstesterna |

Det andra mätvärdet är en approximation: appen kan inte se telefonsamtal. I reflektionen redovisar jag hur det
skulle mätas hos en riktig kund (räkna samtal till kundtjänst före och efter).
