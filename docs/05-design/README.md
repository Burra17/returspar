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
| 1 | Inloggning | Alla | E-post, lösenord, ett felmeddelande för alla fel | – | | |
| 2 | Orderlista | Kund | Ordrar med sammanfattning och markering av nytt | [01](skisser/01-kund-orderlista.png) | | |
| 3 | Ordervy | Kund | Orderns uppgifter och dess lager med status och beslut | – | | |
| 4 | Lagrets detaljvy | Kund, tekniker | Beslut och skäl överst, tidslinje över stegen under | – | | |
| 5 | Arbetskö | Tekniker | Mina påbörjade, sedan lager som väntar (äldst först) | [02](skisser/02-tekniker-ko.png) | | |
| 6 | Översikt | Centrumchef | Två nyckeltal och lager som legat för länge | – | | |
| 7 | Ny returorder | Kund | _Väntar på kundsvaren (fält, flera lager per order)_ | – | | |
| 8 | Inspektion | Tekniker | _Väntar på kundsvaren (vad som dokumenteras, beslut)_ | – | | |
