# Reflektion

Det viktigaste för kunden var att kunna skicka in en order och följa varje lager till ett beslut (svar 10 i
[02](02-kundfragor.md)). Nästan alla beslut nedan går tillbaka till det.

## De viktigaste designbesluten

1. **Lagrets status är en tillståndsmaskin i domänen.** `Bearing.MoveTo` tillåter bara stegen i flödet
   Registrerad → Mottagen → Inspekterad → Under arbete → Skickad tillbaka, med Skrotad och Saknas som slutlägen. Ett
   förbjudet steg ger fel och är testat. Varje steg sparas med vem och när, och det är därför kunden kan se en
   tidslinje per lager och centrumchefen kan få ledtiden ur historiken utan något extra.
2. **Kunden ser bara sitt eget företag.** Ett global query filter i EF Core på `CustomerId` gör att ett glömt
   filter inte läcker en annan kunds order. En annan kunds order ger 404, så att det inte ens syns att den finns.
   Missbruksfallen i [06](06-teknisk-plan.md#missbruksberättelser-och-deras-tester) har egna tester.
3. **Ett ändrat beslut ersätter det gamla men tas aldrig bort.** Det nya beslutet blir `IsCurrent`, det gamla ligger
   kvar i historiken, och kunden ser "(beslutet har ändrats)". Kunden ska kunna lita på det som står, även när en
   spricka upptäcks senare (svar 2).
4. **Skadeklassen föreslår beslutet, och en avvikelse kräver en motivering.** Klass 1–2 renoveras, 3 repareras och
   4 skrotas. Teknikern kan välja något annat men måste skriva varför. Regeln finns både i formuläret, så att felet
   syns direkt, och i API:t, som svarar 400.

## Vad kundsvaren ändrade

Sju av tio antaganden stämde. Fyra svar ändrade ändå appen:

- **Materialbesparingen** var det enda svaret där jag hade fel. Jag trodde att den inte var det kunden ringer om och
  att underlag saknades, så jag lade den som Could. Kunden ville ha den både i rapporter och som säljargument, i kilo
  stål: 70 % av lagertypens vikt för varje renoverat lager. Den blev mätvärde 3 och US-3.3, och kunden ser sin egen
  besparing.
- **Skadeklass 1–4** fanns inte i mina antaganden. Den gav inspektionsformuläret sin form och regeln om motivering.
- **Centrumchefen kan flytta ett lager** till en annan tekniker. Det blev US-3.5 och en rad i behörighetsmatrisen,
  men storyn hann jag inte bygga.
- **Kontaktperson, storlek och fel lager i paketet** gav orderns fält och möjligheten att ta emot extra lager med en
  kommentar.

## Avvägningar

- **Render gratis i stället för en betald plan.** Skolan kunde inte ge Azure, och Render med Postgres på Neon räckte
  för uppgiften. Priset är att servern somnar. I stället för att betala väcker inloggningssidan API:t medan
  användaren skriver, och efter tre sekunder förklarar den att servern startar. Som bonus kör allt samma databas:
  lokalt, i testerna och i produktion.
- **Refresh token i `sessionStorage`.** En omladdning loggar inte ut, och token försvinner när fliken stängs. Men det
  är sämre mot XSS än en httpOnly-cookie, och en ny flik kräver ny inloggning. Tokens roteras och inloggningen har ett
  tak. Övriga kända begränsningar står i [säkerhetsgranskningen](sakerhet.md).
- **Mätvärde 2 är en approximation.** Målet är att kunden löser statusfrågor själv i stället för att ringa, men
  appen ser inga telefonsamtal. Den räknar i stället hur många ordrar kunden öppnat efter att ett lager tagits
  emot. Talet visar att kunden använder appen, inte att samtalen minskat. Hos en riktig kund skulle jag räkna samtal
  till kundtjänst före och efter att appen införts.

## Nästa version

1. **US-2.3 Ändra ett beslut och US-3.5 Flytta lager.** Kunden bad om båda, och grunden finns redan: datamodellen
   sparar flera beslut, och ägandet av ett lager är på plats.
2. **Mätvärde 2 på riktigt**, med samtalen till kundtjänst som underlag i stället för öppnade ordrar.
3. **US-1.5 Godkänna skrotning**, som kunden kallade "bra att ha".
4. **Mer fokus på frontend.** Jag har lagt det mesta av tiden på att logiken ska fungera och att appen ska vara
   stabil och säker, och utseendet kom sist i en egen runda. En riktig app skulle också ha en logga, titlar och
   beskrivningar per sida för sökmotorer och delning, och en genomgång av hela flödet på mobil.
