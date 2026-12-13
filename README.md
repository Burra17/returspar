# Returspår

Spårning av begagnade industrilager som skickas in för renovering. Kunden skickar en returorder och följer varje lager. Teknikern registrerar vad hen hittade och beslutar om lagret ska renoveras, repareras eller skrotas. Centrumchefen följer ledtider och hur stor andel som går att renovera.

> **Fiktivt skolcase.** Inlämningsuppgift 1 i kursen Objektorienterad programmering, avancerad (NBI/Handelsakademin). Caset är inspirerat av SKF och bygger på offentlig information. Företaget har inte beställt något, och all data är påhittad.

## Inlämning

- **Driftsatt app:** https://returspar-web.onrender.com (testkonton under [Testkonton](#testkonton))
- **Demovideo, huvudflödet för varje roll:** https://youtu.be/VLE2s1fuFf8
- **Demovideo, missbruksberättelse som nekas (MB-1):** https://youtu.be/GULf5cQ1MkU. En kund på Bergsbruket försöker öppna Nordverks order direkt via adressen och får *Ordern finns inte* (404).
- **GitHub Project:** [Returspår](https://github.com/users/Burra17/projects/8)
- **Version:** taggen [`v1.0`](https://github.com/Burra17/returspar/tree/v1.0)

## Del A: Förstå kunden

| Del | Innehåll |
|---|---|
| [01 – Företaget](docs/01-foretaget.md) | Företaget, intressenter, personas, problemet och scope |
| [02 – Kundfrågor](docs/02-kundfragor.md) | Frågor, antaganden när svaren uteblev och vad de ändrade |
| [03 – Use cases](docs/03-use-cases.md) | Use case-diagram och use cases |
| [04 – User stories](docs/04-user-stories.md) | User stories med MoSCoW och missbruksberättelser |
| [05 – Design](docs/05-design/README.md) | Skisser, wireframes och prototyp |
| [06 – Teknisk plan](docs/06-teknisk-plan.md) | Domänmodell, arkitektur, endpoints, behörighetsmatris och mätvärden |
| [Säkerhetsgranskning](docs/sakerhet.md) | Missbruksberättelserna och grundskyddet prövade med curl mot den driftsatta appen, och fynden som lagades |
| [Reflektion](docs/reflektion.md) | Designbeslut, vad kundsvaren ändrade, avvägningar och nästa version |
| [AI-logg](docs/ai-logg.md) | Vad AI användes till |
| [Board](docs/board/README.md) | Skärmdumpar av GitHub Project vid Del A och Del B |

- **Wireframes (Figma):** [Returspår – wireframes](https://www.figma.com/design/fhMsZzSpAcbzA4muO7dfGV/Retursp%C3%A5r-%E2%80%93-wireframes)
- **Klickbar prototyp:** [Returspår – prototyp](https://www.figma.com/proto/fhMsZzSpAcbzA4muO7dfGV/Retursp%C3%A5r-%E2%80%93-wireframes?node-id=20-208&scaling=min-zoom&content-scaling=fixed&page-id=0%3A1&starting-point-node-id=20%3A208&show-proto-sidebar=1)
- **GitHub Project:** [Returspår](https://github.com/users/Burra17/projects/8)

## Del B: Bygg och leverera

### Testkonton

Påhittade konton för att prova den driftsatta appen. Alla har lösenordet **`Returspar-demo-2026`**.

| E-post | Roll | Kundföretag | Startvy |
|---|---|---|---|
| `kund@nordverk.example` | Kund | Nordverk AB | Mina ordrar |
| `kund2@nordverk.example` | Kund (kollega på samma företag) | Nordverk AB | Mina ordrar |
| `kund@bergsbruk.example` | Kund | Bergsbruket AB | Mina ordrar |
| `tekniker1@returspar.example` | Tekniker | – | Arbetskö |
| `tekniker2@returspar.example` | Tekniker | – | Arbetskö |
| `chef@returspar.example` | Centrumchef | – | Översikt |

Kontona skapas när API:t startar, om de saknas. Lösenordet kommer från `Seed:Password` (miljövariabeln `Seed__Password` på Render, `SEED_PASSWORD` i `.env` lokalt). API:t sover efter 15 minuter, så första inloggningen kan ta upp till en minut.

### Testdata

När `Seed:DemoData` är `true` (satt i `compose.yaml` och på Render) skapar API:t fyra påhittade ordrar första gången det startar. Tiderna ligger bakåt från den dagen, så kön, översikten och tidslinjen har något att visa:

| Order (kundreferens) | Företag | Innehåll |
|---|---|---|
| `DEMO-1001` | Nordverk AB | Skickad dagen före första starten, två lager *Registrerad* |
| `DEMO-1002` | Nordverk AB | Ett lager i varje steg: *Mottagen* (i kön), *Under arbete* (tekniker1), *Inspekterad* (tekniker2), *Skrotad*, *Saknas*, och ett som inte stod på ordern |
| `DEMO-1003` | Nordverk AB | Fyra lager *Skickad tillbaka*, beslutade efter 1, 2, 4 och 6 dagar |
| `DEMO-2001` | Bergsbruket AB | *Mottagen*, *Inspekterad* och *Skickad tillbaka* |

Allt skapas genom domänens egna metoder, så historiken och besluten blir som när en tekniker använder appen. Ordrarna känns igen på `DEMO-` och skapas bara en gång. Ett fel i demodatan loggas men stoppar inte API:t. Integrationstesterna startar utan demodatan, utom `DemoSeedTests` som prövar just den.

### Kör lokalt med Docker

Kräver Docker Desktop. Allt startar med ett kommando:

```powershell
Copy-Item .env.example .env   # fyll i POSTGRES_PASSWORD, JWT_KEY och SEED_PASSWORD i .env
docker compose up --build
```

| Tjänst | Adress | Vad |
|---|---|---|
| web | http://localhost:8081 | React-appen (nginx) |
| api | http://localhost:8080/health | .NET-API:t |
| db | localhost:5433 | Postgres 17, data sparas i volymen `pgdata` |

API:t väntar tills databasen svarar på `pg_isready` (healthcheck) innan det startar.
`docker compose down` stoppar allt, och `docker compose down -v` raderar även databasens data.

### Kör lokalt utan Docker

Starta bara databasen i compose och kör API och frontend direkt:

```powershell
docker compose up -d db
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=returspar;Username=returspar;Password=<samma som i .env>" --project backend/src/Returspar.Api
dotnet user-secrets set "Jwt:Key" "<minst 32 slumpade byte>" --project backend/src/Returspar.Api
dotnet user-secrets set "Seed:Password" "<minst 12 tecken>" --project backend/src/Returspar.Api
dotnet user-secrets set "Seed:DemoData" true --project backend/src/Returspar.Api # valfritt, se Testdata
dotnet run --project backend/src/Returspar.Api
```

I en annan terminal: `cd frontend; npm install; npm run dev` (http://localhost:5173).

### Tester

```powershell
dotnet test backend      # kräver Docker, integrationstesterna startar Postgres med Testcontainers
cd frontend; npm test
```

Testnamn skrivs på svenska utan å, ä och ö, så att de matchar acceptanskriterierna i [docs/04](docs/04-user-stories.md), till exempel `Tekniker_far_403_nar_hen_byter_ansvarig`. All annan kod är på engelska.

### Driftsättning

| Del | Var | Adress |
|---|---|---|
| Frontend | Render Static Site | https://returspar-web.onrender.com |
| API | Render Web Service (Docker, gratisnivå, Frankfurt) | https://returspar-api.onrender.com/health |
| Databas | Neon Postgres 18 (gratisnivå, Frankfurt) | bara åtkomlig för API:t |

- **Hur:** [`render.yaml`](render.yaml) beskriver båda tjänsterna. Merge till `main` kör CI, och när `CI OK` är grön anropar jobbet `deploy` Renders deploy hooks med commitens sha. Render driftsätter aldrig på egen hand.
- **Migreringar:** API:t kör `Database.Migrate()` när det startar. Gratisnivån har bara en instans, så två migreringar kan inte krocka.
- **Hemligheter:** kopplingssträngen till Neon och `Jwt__Key` (slumpad av Render) finns bara i Renders miljövariabler, och deploy hooks bara i GitHub Secrets (`RENDER_DEPLOY_HOOK_API`, `RENDER_DEPLOY_HOOK_WEB`).
- **Varför Postgres och inte SQL Server:** Renders gratisnivå har 512 MB minne, och SQL Server kräver 2 GB. Läraren godkände Postgres för Del B.
- **Obs:** API:t somnar efter 15 minuter utan trafik. Första anropet efter det tar 30–60 sekunder. Frontenden sover aldrig.

### Mätvärden

De tre mätvärdena från [docs/06](docs/06-teknisk-plan.md#mätvärden), uppmätta i den driftsatta appen den 11 december 2026 med testdatan ovan.

![Översikten på Render med de tre mätvärdena](docs/matvarden/oversikt-render-2026-12-11.png)

| Mätvärde | Uppmätt | Mål | Nått? |
|---|---|---|---|
| Ledtid från mottaget till beslut | **2,5 dagar** (median, 10 lager). Till *Skickad tillbaka*: 6,0 dagar (5 lager) | Median under 5 arbetsdagar, synlig varje vecka | Ja, med testdata |
| Statusfrågor som kunden löser själv | **50 %** (2 av 4 ordrar följdes i appen) | Minst 80 % av ordrarna | Nej |
| Sparat stål | **Nordverk AB 1,7 kg** (nov 2026), **Bergsbruket AB 0,7 kg** (dec 2026) | Per kund och månad utan handräkning, och stämmer med testdatan | Ja |

**Metod**

1. **Ledtid:** översikten räknar medianen av tiden från lagrets första *Mottagen* till första *Inspekterad*, för lager som fått beslut de senaste 30 dagarna, ur statushistoriken. Under tre lager visas "För lite data".
2. **Statusfrågor:** varje gång en kund öppnar en order eller ett lager sparas en öppning. Andelen är ordrar som kunden öppnat efter att ett lager togs emot, av ordrar med ett lager mottaget de senaste 30 dagarna, avrundat nedåt. Vid mätningen loggade jag in som kund på båda företagen och öppnade två av ordrarna, för att se att talet rör sig som det ska.
3. **Sparat stål:** 0,7 × lagertypens vikt för renoverade lager som skickats tillbaka, per kund och månad i svensk tid. Siffrorna stämmer med demodatan: Nordverk har två lager om 1,05 kg och två om 0,13 kg (0,7 × 2,36 = 1,65 kg), Bergsbruket ett lager om 1,05 kg (0,74 kg). Integrationstesterna prövar samma regel med en lagertyp om 10 kg.

**Begränsningar**

- Allt är testdata som jag själv skapat, och perioden är några dagar. Siffrorna visar att mätningen fungerar i drift, inte hur ett riktigt center presterar.
- Mätvärde 2 är en approximation: appen ser inte telefonsamtal. 50 % betyder här bara att jag öppnade två av fyra ordrar. Hos en riktig kund skulle man räkna samtal till kundtjänst före och efter, se [reflektionen](docs/reflektion.md#avvägningar).
- Ledtiden räknas i kalenderdagar, medan målet är arbetsdagar. Med 2,5 dagar spelar det ingen roll här.
