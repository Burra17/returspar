# Returspår

Spårning av begagnade industrilager som skickas in för renovering. Kunden skickar en returorder och följer varje lager. Teknikern registrerar vad hen hittade och beslutar om lagret ska renoveras, repareras eller skrotas. Centrumchefen följer ledtider och hur stor andel som går att renovera.

> **Fiktivt skolcase.** Inlämningsuppgift 1 i kursen Objektorienterad programmering, avancerad (NBI/Handelsakademin). Caset är inspirerat av SKF och bygger på offentlig information. Företaget har inte beställt något, och all data är påhittad.

## Del A: Förstå kunden

| Del | Innehåll |
|---|---|
| [01 – Företaget](docs/01-foretaget.md) | Företaget, intressenter, personas, problemet och scope |
| [02 – Kundfrågor](docs/02-kundfragor.md) | Frågor, antaganden när svaren uteblev och vad de ändrade |
| [03 – Use cases](docs/03-use-cases.md) | Use case-diagram och use cases |
| [04 – User stories](docs/04-user-stories.md) | User stories med MoSCoW och missbruksberättelser |
| [05 – Design](docs/05-design/README.md) | Skisser, wireframes och prototyp |
| [06 – Teknisk plan](docs/06-teknisk-plan.md) | Domänmodell, arkitektur, endpoints, behörighetsmatris och mätvärden |
| [AI-logg](docs/ai-logg.md) | Vad AI användes till |
| [Board](docs/board/) | Skärmdumpar av GitHub Project vid varje inlämning |

- **Wireframes (Figma):** [Returspår – wireframes](https://www.figma.com/design/fhMsZzSpAcbzA4muO7dfGV/Retursp%C3%A5r-%E2%80%93-wireframes)
- **Klickbar prototyp:** [Returspår – prototyp](https://www.figma.com/proto/fhMsZzSpAcbzA4muO7dfGV/Retursp%C3%A5r-%E2%80%93-wireframes?node-id=20-208&scaling=min-zoom&content-scaling=fixed&page-id=0%3A1&starting-point-node-id=20%3A208&show-proto-sidebar=1)
- **GitHub Project:** [Returspår](https://github.com/users/Burra17/projects/8)

## Del B: Bygg och leverera

### Kör lokalt med Docker

Kräver Docker Desktop. Allt startar med ett kommando:

```powershell
Copy-Item .env.example .env   # fyll i POSTGRES_PASSWORD i .env
docker compose up --build
```

| Tjänst | Adress | Vad |
|---|---|---|
| web | http://localhost:8081 | React-appen (nginx) |
| api | http://localhost:8080/health | .NET-API:t |
| db | localhost:5433 | Postgres 17, data sparas i volymen `pgdata` |

API:t väntar tills databasen svarar på `pg_isready` (healthcheck) innan det startar.
`docker compose down` stoppar allt, och `docker compose down -v` raderar även databasens data.
