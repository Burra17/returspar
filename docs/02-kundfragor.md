# 02 – Kundfrågor

Ställda som kommentar på Learnpoint 2026-11-30. Kunden skulle svara torsdag 3 dec, men meddelade att svaren kommer
under helgen. Del A lämnas därför in med **uttalade antaganden** i stället för svar. Varje antagande står nedan
tillsammans med var det syns i lösningen. När svaren kommer stämmer jag av dem här, och ändrar det som inte stämmer.

| # | Fråga | Antagande i korthet | Syns i |
|---|---|---|---|
| 1 | Vem skickar in och följer ordern? | Alla användare på kundföretaget ser företagets ordrar | Matris, MB-1 |
| 2 | Ändrat beslut | Teknikern får ändra med motivering tills lagret är klart, historiken sparas | UC-3, US-2.3, MB-4 |
| 3 | Kundens godkännande | Kunden informeras, centret beslutar | Scope, US-1.5 (Could) |
| 4 | Teknikernas arbete | Den som startar en inspektion äger den | UC-3, MB-3 |
| 5 | Underlag vid skrotning | Fast skadetyp + kommentar, krävs vid skrota och reparera | UC-3, US-2.2 |
| 6 | Internt eller synligt | Kunden ser inte teknikerns namn, interna kommentarer eller centrets statistik | Matris, MB-2 |
| 7 | Färre lager än anmält | Teknikern markerar lagret "Saknas vid mottagning", kunden ser det | UC-2, US-2.1 |
| 8 | Materialbesparing | Could, inte i första versionen | Scope, US-3.3 |
| 9 | Ledtid | Från mottaget till beslut | 06 Mätvärden, US-3.1 |
| 10 | Det viktigaste | Kunden ser status och beslut per lager | Epic 1, Must |

## 1. Vem skickar in och följer ordern?

**Fråga:** Vem på kundföretaget skickar in returordern, och vem följer upp den? Är det samma person, eller flera som ska se samma ordrar?

**Svar:** Inget svar vid inlämningen.

**Mitt antagande:** Flera personer på samma kundföretag har konton, och alla ser alla företagets ordrar. Den som skapade
ordern visas på ordern.

**Vad det ändrade:** Dataavgränsningen sker per kundföretag, inte per användare. Det blir ett filter på `CustomerId` i
databasen (se [06](06-teknisk-plan.md)). En annan kunds order ger 404 (MB-1).

## 2. Ändrat beslut

**Fråga:** Om en tekniker har beslutat "renovera" och sedan hittar en spricka under arbetet, vad händer då med beslutet, och vem får ändra det?

**Svar:** Inget svar vid inlämningen.

**Mitt antagande:** Teknikern som äger inspektionen får ändra beslutet så länge lagret inte är *Klart*. En ändring
kräver en motivering, och det gamla beslutet sparas i historiken. Kunden ser det nya beslutet och att det ändrats.

**Vad det ändrade:** Beslut sparas som en historik, inte som ett fält som skrivs över. Ändring efter *Klart* ger 409
(US-2.3, MB-4). Det blir en domänregel med enhetstester.

## 3. Kundens godkännande

**Fråga:** Ska kunden godkänna ert beslut innan arbetet börjar, eller informeras kunden bara om det?

**Svar:** Inget svar vid inlämningen.

**Mitt antagande:** Kunden informeras. Centret beslutar, eftersom det är centrets tekniker som kan bedöma lagret.

**Vad det ändrade:** Ingen status *Väntar på kund* i flödet, vilket håller Must-delen liten. Kundens godkännande av
skrotning finns som en Could-story (US-1.5).

## 4. Teknikernas arbete

**Fråga:** Hur fördelas arbetet mellan teknikerna? Ägs en inspektion av den som gjorde den, eller kan alla tekniker ändra allt?

**Svar:** Inget svar vid inlämningen.

**Mitt antagande:** Teknikerna tar lager ur en gemensam kö, äldst först. Den som startar en inspektion äger den. Andra
tekniker kan se den men inte ändra den.

**Vad det ändrade:** Kön med "Mina påbörjade" överst (skiss 02). En annan teknikers inspektion ger 403 vid ändring (MB-3).

## 5. Underlag vid skrotning

**Fråga:** Vilket underlag dokumenterar teknikern vid ett skrotbeslut (till exempel skadetyp, mått eller foto), och vad av det ska kunden kunna se?

**Svar:** Inget svar vid inlämningen.

**Mitt antagande:** Teknikern väljer en eller flera fasta skadetyper (sprickbildning, korrosion, slitage, överhettning,
annat) och kan skriva en kommentar. Skadetyp krävs vid *Skrota* och *Reparera*. Foto ingår inte i första versionen.

**Vad det ändrade:** Fasta skadetyper går att räkna på i chefens översikt, fritext gör det inte. Valideringen "skadetyp
krävs" blir en domänregel (US-2.2). Foto är en Could-story (US-2.5).

## 6. Internt eller synligt för kunden

**Fråga:** Var går gränsen mellan det kunden ser och det som är internt för centret, när det gäller anteckningar, vilken tekniker som gjorde inspektionen och statistik för hela centret?

**Svar:** Inget svar vid inlämningen.

**Mitt antagande:** Kunden ser status, tidslinje, beslut, skadetyp och den kommentar teknikern markerar som synlig för
kunden. Kunden ser *inte* teknikerns namn, interna kommentarer eller statistik för centret.

**Vad det ändrade:** Två sorters kommentarer (för kunden och interna). Kundens svar byggs av en egen DTO som saknar de
interna fälten, så att de inte kan läcka (MB-2). Datadelen av behörighetsmatrisen i [06](06-teknisk-plan.md).

## 7. Färre lager än anmält

**Fråga:** Om en kund anmäler 10 lager men paketet bara innehåller 9, vem upptäcker det, och vad får kunden veta?

**Svar:** Inget svar vid inlämningen.

**Mitt antagande:** Teknikern som tar emot paketet bockar av lagren mot ordern. Ett lager som inte kom markeras
*Saknas vid mottagning*, och kunden ser det direkt på ordern.

**Vad det ändrade:** En egen status för saknade lager, och mottagning som ett eget steg (UC-2, US-2.1).

## 8. Materialbesparing

**Fråga:** Vad ska materialbesparingen användas till, rapporter eller säljargument, och vilken enhet och vilket underlag behövs för det?

**Svar:** Inget svar vid inlämningen.

**Mitt antagande:** Besparingen är värdefull men inte det kunden ringer om. Utan ett känt underlag (vikt per lagertyp)
blir siffran en gissning.

**Vad det ändrade:** Materialbesparingen är en Could-story (US-3.3) och inte ett av de två mätvärdena.

## 9. Ledtid

**Fråga:** Börjar ledtiden när kunden skickar ordern, när paketet kommer fram eller när inspektionen startar, och slutar den vid beslutet eller när lagret är tillbaka hos kunden?

**Svar:** Inget svar vid inlämningen.

**Mitt antagande:** Ledtiden räknas från *Mottagen* till *Beslutad*. Det är den del centret själv styr över: frakt
dit och tillbaka ligger utanför systemet.

**Vad det ändrade:** Varje statusändring sparas med tidpunkt, så att ledtiden kan räknas. Mätvärde 1 i
[06](06-teknisk-plan.md) och chefens översikt (US-3.1).

## 10. Det viktigaste

**Fråga:** Om bara en sak fungerar första veckan, vad ska det vara?

**Svar:** Inget svar vid inlämningen.

**Mitt antagande:** Att kunden kan se status och beslut för sina lager utan att ringa. Det är problemet i en mening
i [01](01-foretaget.md).

**Vad det ändrade:** Epic 1 (kundens insyn) är Must. Teknikerns registrering är också Must, eftersom kunden annars
inte har något att se.

## Andra studenters frågor

Frågor från en annan student på samma case, som påverkar min lösning. Inte heller de var besvarade vid inlämningen.

| Fråga | Mitt antagande | Syns i |
|---|---|---|
| Vilka steg genomgår ett lager? | Registrerad → Mottagen → Inspekteras → Beslutad → I arbete → Klar → Skickad. Skrotade lager går från Beslutad till Klar. Saknade lager stannar vid *Saknas*. | Tillståndsdiagram i [06](06-teknisk-plan.md), tidslinjen i vy 4 |
| Vad registrerar kunden i en returorder? | Kundens referens (till exempel inköpsorder), önskat leveransdatum och per lager: lagertyp och serienummer. | UC-1, US-1.1 |
| Kan en order innehålla flera lager? | Ja, varje lager med eget serienummer och egen status. | Domänmodellen, ordervyn |

## Följdfrågor

Att ställa när kunden återkommer:

1. Stämmer flödet ovan, och finns det steg jag har missat?
2. Får teknikern ändra ett beslut, och i så fall fram till när?
3. Vill kunden kunna stoppa en skrotning?
4. Vilket nyckeltal tittar centrumchefen på först?
