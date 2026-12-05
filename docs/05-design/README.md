# 05 – Design

- **Wireframes (Figma):** [Returspår – wireframes](https://www.figma.com/design/fhMsZzSpAcbzA4muO7dfGV/Retursp%C3%A5r-%E2%80%93-wireframes) (minst fem vyer, byggs efter kundsvaren)
- **Klickbar prototyp:** _länk kommer när flödena är kopplade_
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
- Överst syns namn, roll, företag och en knapp för att logga ut.
- Kunden och centrumchefen arbetar vid dator, teknikern på surfplatta. Alla vyer ska också fungera på dator.

## Vyer

| # | Vy | Roll | Innehåll | Skiss | Wireframe | User stories |
|---|---|---|---|---|---|---|
| 1 | Inloggning | Alla | E-post, lösenord, ett felmeddelande för alla fel | – | Ram `1 Inloggning` | [US-4.1](https://github.com/Burra17/returspar/issues/34), [US-4.3](https://github.com/Burra17/returspar/issues/36) |
| 2 | Orderlista | Kund | Ordrar med sammanfattning och markering av nytt, lägen för laddning, fel och tom lista | [01](skisser/01-kund-orderlista.png) | Ram `2 Kund – Orderlista` | [US-1.2](https://github.com/Burra17/returspar/issues/18), [US-1.6](https://github.com/Burra17/returspar/issues/22) |
| 3 | Ordervy | Kund, tekniker | Orderns uppgifter och dess lager med status och beslut. Teknikern ser kryssrutor för mottagning. | – | Ram `3 Ordervy` och `3b Tekniker – Mottagning` | [US-1.3](https://github.com/Burra17/returspar/issues/19), [US-2.1](https://github.com/Burra17/returspar/issues/24) |
| 4 | Lagrets detaljvy | Kund, tekniker | Beslut och skäl överst, tidslinje över stegen under. Teknikern ser knappar för nästa steg. | – | Ram `4 Lagrets detaljvy` | [US-1.4](https://github.com/Burra17/returspar/issues/20), [US-2.6](https://github.com/Burra17/returspar/issues/29) |
| 5 | Arbetskö | Tekniker | Mina påbörjade, sedan lager som väntar (äldst först) | [02](skisser/02-tekniker-ko.png) | Ram `5 Tekniker – Kö` | [US-2.4](https://github.com/Burra17/returspar/issues/27) |
| 6 | Översikt | Centrumchef | Medianledtid, andel renoverade och lager som legat för länge | – | Ram `6 Chef – Översikt` | [US-3.1](https://github.com/Burra17/returspar/issues/30), [US-3.2](https://github.com/Burra17/returspar/issues/31), [US-3.4](https://github.com/Burra17/returspar/issues/33) |
| 7 | Ny returorder | Kund | Referens, leveransdatum och en rad per lager (typ och serienummer) | – | Ram `7 Kund – Ny returorder` | [US-1.1](https://github.com/Burra17/returspar/issues/17) |
| 8 | Inspektion | Tekniker | Tre stora beslutsknappar, skadetyper som knappar, kommentar till kunden och intern kommentar | – | Ram `8 Tekniker – Inspektion` | [US-2.2](https://github.com/Burra17/returspar/issues/25), [US-2.3](https://github.com/Burra17/returspar/issues/26) |

## Flöden i prototypen

Ett flöde per roll (*Flow starting point* i Figma), som går att klicka igenom från inloggningen:

| Flöde | Roll | Vyer i ordning | Use case |
|---|---|---|---|
| Följa ordern | Kund | 1 → 2 → 3 → 4 | UC-6, UC-4 |
| Skicka in order | Kund | 2 → 7 → 2 | UC-1 |
| Ta emot och inspektera | Tekniker | 1 → 5 → 3b → 5 → 8 → 4 | UC-6, UC-2, UC-3 |
| Följa upp centret | Centrumchef | 1 → 6 → 4 | UC-6, UC-5 |
