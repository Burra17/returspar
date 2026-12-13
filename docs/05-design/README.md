# 05 – Design

- **Wireframes (Figma):** [Returspår – wireframes](https://www.figma.com/design/fhMsZzSpAcbzA4muO7dfGV/Retursp%C3%A5r-%E2%80%93-wireframes) (sex vyer: 1, 2, 4, 5, 6 och 8)
- **Klickbar prototyp:** [Returspår – prototyp](https://www.figma.com/proto/fhMsZzSpAcbzA4muO7dfGV/Retursp%C3%A5r-%E2%80%93-wireframes?node-id=20-208&scaling=min-zoom&content-scaling=fixed&page-id=0%3A1&starting-point-node-id=20%3A208&show-proto-sidebar=1) (ett flöde per roll, se nedan)
- **Skisser:** ritade i Excalidraw, i [skisser/](skisser/). Varje skiss visar ett valt upplägg och ett bortvalt alternativ.

## Skisser

### Kundens orderlista

![Kundens orderlista](skisser/01-kund-orderlista.png)

En rad per order med en sammanfattning ("3 klara · 1 skrotas · 2 insp") och en markering när något är nytt. Kunden ser hur det går utan att öppna ordern, och det är det kunden ringer om i dag. Under skissen visas lägena för laddning, fel och tom lista, som gäller alla listor i appen.

### Teknikerns kö

![Teknikerns kö](skisser/02-tekniker-ko.png)

**Valt:** stora kort, äldst först, och teknikerns egna påbörjade inspektioner överst. Teknikern använder surfplatta, ofta med handskar, så knapparna måste vara stora. Äldst först håller nere ledtiden. På dator visas samma kort i tre kolumner.

**Bortvalt:** en tabell. Den visar mer på en gång, men klickytorna blir för små på surfplatta.

## Gemensamt för alla vyer

- Efter inloggningen landar varje roll på sin egen startvy: kunden på orderlistan, teknikern på kön och centrumchefen på översikten.
- Överst syns appens namn, som leder till rollens startvy, kundens företag, e-post, roll och en knapp för att logga ut. Användarna har inga namn i Returspår, så e-posten visas i stället. Tekniker och centrumchef hör inte till något kundföretag och ser inget företag ([#87](https://github.com/Burra17/returspar/issues/87)).
- **Gemensamt utseende** ([#87](https://github.com/Burra17/returspar/issues/87)): CSS:en i `frontend/src/styles/` har fyra filer. `tokens.css` har färger, avstånd och former som variabler, och resten av CSS:en använder bara dem. `base.css` ger knappar, fält, tabeller, länkar, fel och bekräftelser sin stil, så vyerna behöver inga egna klasser för dem. `components.css` har det som flera vyer delar: delarna i `ui/`, headern, inloggningen, rubriken med huvudknapp, tillbaka-länken, den ljusa rutan `.surface`, faktarutan (bara så bred som innehållet), lagerkortet och beslutsrutan. `views.css` har de enskilda vyernas klasser. Tabeller rullar i sidled i en ram på smala skärmar. I formulär är det viktigaste valet huvudknapp, och övriga val som *Avbryt* och *Lägg till lager* är ljusa knappar ([#89](https://github.com/Burra17/returspar/issues/89), [#91](https://github.com/Burra17/returspar/issues/91)). En återhållsam blå huvudfärg och en färg per status: grå väntar, blå mottagen, lila inspekterad, orange under arbete, grön skickad tillbaka, röd skrotad och gul saknas. Gult används också för rutan efter en mottagning där något saknas ([#91](https://github.com/Burra17/returspar/issues/91)). Typsnittet är Inter, som i prototypen. Tal i tabeller, som kilo sparat stål, står till höger ([#93](https://github.com/Burra17/returspar/issues/93)).
- **Laddning** ([#93](https://github.com/Burra17/returspar/issues/93)): skiss 01 visar laddningen som skeleton, grå platshållare i listans form. Appen visar i stället en spinner med en text, till exempel *Hämtar översikten…*, i komponenten ui/Loading. Den används i alla vyer, läses upp av skärmläsare eftersom den har ole="status", och följer inställningen för minskade rörelser. Ett skeleton hade behövt en egen form för varje lista och en dold text för skärmläsare, för en vinst som är liten när API:t oftast svarar på under en sekund. Undantaget är när Render har somnat, och det förklarar inloggningssidan redan efter tre sekunder.
- **Delade komponenter i `frontend/src/ui/`:** `Loading` (snurra och text, uppläst av skärmläsare) för alla laddningslägen och `StatusBadge` för lagrets status som färgad etikett, alltid med text så att statusen inte bara bärs av färgen.
- **Långsam start:** API:t på Render somnar efter 15 minuter. Inloggningssidan väcker det medan användaren skriver, och tar inloggningen mer än 3 sekunder förklaras väntan.
- Kunden och centrumchefen arbetar vid dator, teknikern på surfplatta. Alla vyer ska också fungera på dator.

## Vyer

| # | Vy | Roll | Innehåll | Skiss | Wireframe | User stories |
|---|---|---|---|---|---|---|
| 1 | Inloggning | Alla | E-post, lösenord, ett felmeddelande för alla fel | – | Ram `1 Inloggning` | [US-4.1](https://github.com/Burra17/returspar/issues/34), [US-4.3](https://github.com/Burra17/returspar/issues/36) |
| 2 | Orderlista | Kund | Ordrar med sammanfattning, företagets sparade stål (senaste månaden och tolv månader) och markering av nytt, lägen för laddning, fel och tom lista | [01](skisser/01-kund-orderlista.png) | Ram `2 Kund – Orderlista` | [US-1.2](https://github.com/Burra17/returspar/issues/18), [US-1.6](https://github.com/Burra17/returspar/issues/22), [US-3.3](https://github.com/Burra17/returspar/issues/32) |
| 3 | Ordervy | Kund, tekniker | *Tillbaka till ordrarna* överst, orderns uppgifter och antal per status i en faktaruta, och dess lager med serienummer, typ, storlek, status och beslut ([#89](https://github.com/Burra17/returspar/issues/89)). Lager som inte stod på ordern är markerade *Inte anmält*. Lägen för laddning, fel och "Ordern finns inte". Teknikern ser kryssrutor för mottagning, extra lager som samma kort som i vy 7, *Tillbaka till arbetskön* överst och efter mottagningen en gul ruta om något saknas (grön annars) och knappen *Till arbetskön* ([#91](https://github.com/Burra17/returspar/issues/91)). | – | Beskriven här, wireframe i Del B | [US-1.3](https://github.com/Burra17/returspar/issues/19), [US-2.1](https://github.com/Burra17/returspar/issues/24) |
| 4 | Lagrets detaljvy | Kund, tekniker | Beslut och skäl överst i en ruta (utfallet stort, sedan datum, skadeklass, skadetyper och kommentaren till kunden, eller "Inget beslut än"), tidslinje under som en lodrät linje med en statusetikett och datum och tid per steg, äldst först ([#89](https://github.com/Burra17/returspar/issues/89)). Inspektionen (vy 8) visar beslutet i samma ruta. Kunden öppnar lagret från serienumret i ordervyn. Teknikern ser en stor knapp för nästa steg, och *Skicka tillbaka* och *Skrota* kräver ett andra tryck. I prototypen visar teknikern lagret på inspektionssidan (vy 8) efter beslutet. | – | Ram `4 Lagrets detaljvy` | [US-1.4](https://github.com/Burra17/returspar/issues/20), [US-2.6](https://github.com/Burra17/returspar/issues/29) |
| 5 | Arbetskö | Tekniker | Sökning på ordernummer på en rad, sedan Mina påbörjade, *Mina i arbete* (efter beslutet) och lager som väntar (äldst först). Korten säger *Väntat N dagar* eller *N dagar i status*, och *Påbörjad* visar bara klockslaget om det var i dag, annars datum och klockslag som i kundens vyer ([#91](https://github.com/Burra17/returspar/issues/91)) | [02](skisser/02-tekniker-ko.png) | Ram `5 Tekniker – Kö` | [US-2.4](https://github.com/Burra17/returspar/issues/27), [US-2.6](https://github.com/Burra17/returspar/issues/29) |
| 6 | Översikt | Centrumchef | Medianledtid som stora tal: mottaget till beslut och mottaget till skickad tillbaka, med antal lager eller "För lite data", och bredvid dem andelen ordrar som följs i appen (mätvärde 2). Under dem en tabell med sparat stål per kund och månad. Sedan andel renoverade och lager som legat för länge | – | Ram `6 Chef – Översikt` | [US-3.1](https://github.com/Burra17/returspar/issues/30), [US-3.2](https://github.com/Burra17/returspar/issues/31), [US-3.3](https://github.com/Burra17/returspar/issues/32), [US-3.4](https://github.com/Burra17/returspar/issues/33) |
| 7 | Ny returorder | Kund | Kontaktperson, frivillig referens och ett kort per lager (typ, storlek och serienummer). Storlek och serienummer har en hjälptext med exempel som alltid syns, i stället för grå exempeltext i fältet, som försvinner när man skriver ([#89](https://github.com/Burra17/returspar/issues/89)) | – | Beskriven här, wireframe i Del B | [US-1.1](https://github.com/Burra17/returspar/issues/17) |
| 8 | Inspektion | Tekniker | *Tillbaka till arbetskön* överst och lagrets uppgifter i en faktaruta. Tre stora beslutsknappar, skadetyper som knappar, kommentar till kunden och intern kommentar. Efter beslutet samma beslutsruta som vy 4 och nästa steg som stor huvudknapp ([#91](https://github.com/Burra17/returspar/issues/91)) | – | Ram `8 Tekniker – Inspektion` | [US-2.2](https://github.com/Burra17/returspar/issues/25), [US-2.3](https://github.com/Burra17/returspar/issues/26) |

## Flöden i prototypen

Tre flöden (*Flow starting point* i Figma), ett per roll. Knappen *Logga in* kan bara leda till en vy i prototypen, så kundens flöde börjar på inloggningen och de andra två på rollens startvy, där användaren landar efter inloggningen (UC-6).

| Flöde i Figma | Roll | Vyer i ordning | Use case |
|---|---|---|---|
| Kund – följa ordern | Kund | 1 → 2 → 4 → 2 | UC-6, UC-4 |
| Tekniker – inspektera | Tekniker | 5 → 8 → 4 | UC-3 |
| Chef – följa upp | Centrumchef | 6 → 4 | UC-5 |

Vy 3 (ordervyn och teknikerns mottagning) och vy 7 (ny returorder) finns inte som wireframes än. De är beskrivna i tabellen ovan och i [03 – Use cases](../03-use-cases.md) (UC-1, UC-2, UC-4) och ritas först i Del B. I prototypen leder kundens orderrad därför direkt till lagrets detaljvy. Lägena för laddning, fel och tom lista finns i skiss 01.
