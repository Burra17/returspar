# 02 – Kundfrågor

Ställda som kommentar på Learnpoint 2026-11-30. Svaren dröjde, så Del A lämnades in 2026-12-06 med **uttalade
antaganden**. Kunden (Mika, chef för renoveringscentret) svarade 2026-12-07. Nedan står varje fråga med svaret,
mitt antagande och vad svaret ändrade. Sju av tio antaganden stämde. Tre svar gav något nytt: skadeklass, att
centrumchefen kan flytta arbete och att materialbesparingen är ett mätvärde.

| # | Fråga | Svar i korthet | Antagandet | Syns i |
|---|---|---|---|---|
| 1 | Vem skickar in och följer ordern? | Inköparen skickar in, hela kundföretaget ser ordrarna | Stämde | Matris, MB-1 |
| 2 | Ändrat beslut | Teknikern ändrar med motivering, det gamla syns i historiken | Stämde | UC-3, US-2.3, MB-4 |
| 3 | Kundens godkännande | Kunden informeras, godkännande är "bra att ha" | Stämde | Scope, US-1.5 (Could) |
| 4 | Teknikernas arbete | Den som inspekterar äger lagret, **centrumchefen kan flytta det** | Delvis, nytt | UC-5, US-3.5, MB-3, MB-7 |
| 5 | Underlag vid skrotning | **Skadeklass 1–4**, skadetyp och kommentar | Delvis, nytt | UC-3, US-2.2 |
| 6 | Internt eller synligt | Samma gräns, **kunden ser sin egen besparing** | Stämde, nytt | Matris, MB-2, US-3.3 |
| 7 | Färre lager än anmält | Teknikern markerar *Saknas*, kunden ser det | Stämde | UC-2, US-2.1 |
| 8 | Materialbesparing | **Kilo stål, 70 % av lagertypens vikt**, för rapporter och försäljning | Fel, ändrat | Mätvärde 3, US-3.3 |
| 9 | Ledtid | Från mottaget till beslut, tiden till retur i andra hand | Stämde | Mätvärde 1, US-3.1 |
| 10 | Det viktigaste | Kunden skickar in en order och följer varje lager till beslut | Stämde | Epic 1 och 2, Must |

## 1. Vem skickar in och följer ordern?

**Fråga:** Vem på kundföretaget skickar in returordern, och vem följer upp den? Är det samma person, eller flera som ska se samma ordrar?

**Svar:** Kundens inköpare skickar in returordern, men flera personer på samma kundföretag ska se företagets ordrar.

**Mitt antagande:** Flera personer på samma kundföretag har konton, och alla ser alla företagets ordrar. *Stämde.*

**Vad det ändrade:** Inget. Dataavgränsningen sker per kundföretag, med ett filter på `CustomerId` i databasen
(se [06](06-teknisk-plan.md)). En annan kunds order ger 404 (MB-1).

## 2. Ändrat beslut

**Fråga:** Om en tekniker har beslutat "renovera" och sedan hittar en spricka under arbetet, vad händer då med beslutet, och vem får ändra det?

**Svar:** Teknikern ändrar beslutet till Skrotas och skriver varför. Det gamla beslutet ska synas i historiken.

**Mitt antagande:** Teknikern som äger inspektionen får ändra beslutet med en motivering, och det gamla beslutet
sparas i historiken. *Stämde.*

**Vad det ändrade:** Beslut sparas som en historik, inte som ett fält som skrivs över (US-2.3, MB-4). Med det nya
statusflödet (se andra studenters frågor) går beslutet att ändra under *Inspekterad* och *Under arbete*. När lagret är
*Skickat tillbaka* eller *Skrotat* nekas en ändring (409).

## 3. Kundens godkännande

**Fråga:** Ska kunden godkänna ert beslut innan arbetet börjar, eller informeras kunden bara om det?

**Svar:** Kunden informeras bara i första versionen. Att godkänna innan arbetet börjar är en "bra att ha".

**Mitt antagande:** Kunden informeras, och godkännande är en Could-story. *Stämde.*

**Vad det ändrade:** Inget. Ingen status *Väntar på kund* i flödet. Kundens godkännande av skrotning är fortfarande
Could (US-1.5).

## 4. Teknikernas arbete

**Fråga:** Hur fördelas arbetet mellan teknikerna? Ägs en inspektion av den som gjorde den, eller kan alla tekniker ändra allt?

**Svar:** Den som inspekterar ett lager äger det. Centrumchefen kan flytta ett lager till en annan tekniker.

**Mitt antagande:** Den som startar en inspektion äger den, och andra tekniker kan inte ändra den. *Stämde, men
flytten var ny.*

**Vad det ändrade:** Ny story US-3.5 *Flytta lager till annan tekniker* (Should) för centrumchefen. En ny rad i
behörighetsmatrisen och en ny missbruksberättelse: en tekniker som försöker flytta ett lager får 403 (MB-7). En
annan teknikers inspektion ger fortfarande 403 vid ändring (MB-3).

## 5. Underlag vid skrotning

**Fråga:** Vilket underlag dokumenterar teknikern vid ett skrotbeslut (till exempel skadetyp, mått eller foto), och vad av det ska kunden kunna se?

**Svar:** Skadeklass (1–4), skadetyp från en lista och en kommentar. Kunden ser beslut, skadeklass och skadetyp, inte
den interna kommentaren.

**Mitt antagande:** Fasta skadetyper och en kommentar, foto ingår inte. *Delvis: skadeklassen saknades.*

**Vad det ändrade:** Skadeklass 1–4 krävs vid varje inspektion och visas för kunden. Klassen föreslår ett beslut
(se andra studenters frågor), och om teknikern väljer ett annat beslut krävs en motivering (400 utan). Det blir en
domänregel med enhetstester (US-2.2, UC-3). Skadetyperna är kvar som en fast lista. Foto är fortfarande Could (US-2.5).

## 6. Internt eller synligt för kunden

**Fråga:** Var går gränsen mellan det kunden ser och det som är internt för centret, när det gäller anteckningar, vilken tekniker som gjorde inspektionen och statistik för hela centret?

**Svar:** Kunden ser sina lager, status, beslut och sin egen besparing. Interna anteckningar, vem som inspekterade och
statistik för hela centret är internt.

**Mitt antagande:** Kunden ser inte teknikerns namn, interna kommentarer eller centrets statistik. *Stämde.*

**Vad det ändrade:** Gränsen är oförändrad: kundens svar byggs av en egen DTO utan de interna fälten (MB-2). Nytt är
att kunden ser sin egen besparing i kilo, men bara för sitt eget företag (US-3.3, datadelen av matrisen i
[06](06-teknisk-plan.md)).

## 7. Färre lager än anmält

**Fråga:** Om en kund anmäler 10 lager men paketet bara innehåller 9, vem upptäcker det, och vad får kunden veta?

**Svar:** Teknikern som tar emot paketet markerar lagret som "Saknas". Kunden ser det på ordern.

**Mitt antagande:** Teknikern bockar av lagren mot ordern, och ett lager som inte kom får status *Saknas*. *Stämde.*

**Vad det ändrade:** Inget. Mottagning är ett eget steg med statusen *Saknas* (UC-2, US-2.1).

## 8. Materialbesparing

**Fråga:** Vad ska materialbesparingen användas till, rapporter eller säljargument, och vilken enhet och vilket underlag behövs för det?

**Svar:** Både och. Enheten är kilo stål som inte behövde tillverkas: ett renoverat lager sparar 70 % av lagrets vikt
(påhittat). Varje lagertyp har en vikt.

**Mitt antagande:** Besparingen är inte det kunden ringer om och saknar underlag, så den är Could. *Fel.*

**Vad det ändrade:** Underlaget finns nu: varje lagertyp får en vikt i kilo, och besparingen räknas som 70 % av
vikten för varje renoverat lager. Besparingen blir **mätvärde 3** i [06](06-teknisk-plan.md), och US-3.3 går från
Could till Should. Kunden ser sin egen besparing, och centrumchefen ser den per kund och månad.

## 9. Ledtid

**Fråga:** Börjar ledtiden när kunden skickar ordern, när paketet kommer fram eller när inspektionen startar, och slutar den vid beslutet eller när lagret är tillbaka hos kunden?

**Svar:** Från att paketet kommer fram till beslutet. Tiden tills lagret skickats tillbaka vill vi också se, men den
är andrahandsmåttet.

**Mitt antagande:** Från *Mottagen* till beslut. *Stämde.*

**Vad det ändrade:** Mätvärde 1 är oförändrat, nu från *Mottagen* till *Inspekterad*. Tiden till *Skickad tillbaka*
visas som ett andra tal i chefens översikt (US-3.1). Båda går att räkna eftersom varje statusändring sparas med
tidpunkt.

## 10. Det viktigaste

**Fråga:** Om bara en sak fungerar första veckan, vad ska det vara?

**Svar:** Att kunden kan skicka in en order och följa varje lager till beslut.

**Mitt antagande:** Att kunden ser status och beslut för sina lager. *Stämde.*

**Vad det ändrade:** Inget i prioriteringen. Must-delen är redan order in (US-1.1), teknikerns mottagning och beslut
(Epic 2) och kundens insyn (Epic 1).

## Andra studenters frågor

Martin J ställde frågor om samma case 2026-12-02. Kunden svarade 2026-12-07. Svaren som påverkar min lösning:

| Fråga | Kundens svar | Mitt antagande | Vad det ändrade |
|---|---|---|---|
| Vilka steg genomgår ett lager? | Mottagen → Inspekterad → Under arbete → Skickad tillbaka, eller Skrotad. | Sju steg: Registrerad → Mottagen → Inspekteras → Beslutad → I arbete → Klar → Skickad. | Jag tar kundens namn. Flödet blir Registrerad → Mottagen → Inspekterad → Under arbete → Skickad tillbaka, med slutlägena Skrotad och Saknas. *Registrerad* behövs innan paketet har kommit. Tillståndsdiagrammet i [06](06-teknisk-plan.md) och tidslinjen i vy 4. |
| Vad registrerar kunden i en returorder? | Företag (från inloggningen), kontaktperson och 1–n lager: lagertyp, storlek och serienummer. | Referens, leveransdatum, lagertyp och serienummer. | Kontaktperson och storlek läggs till. Leveransdatum tas bort. Referensen behålls som frivillig, så att kunden hittar sin order (UC-1, US-1.1). |
| Kan en order innehålla flera lager? | Ja, varje lager spåras för sig. | Samma. | Inget. |
| Vilka befogenheter har rollerna? | Kund skapar och ser sitt företags lager. Tekniker tar emot, inspekterar och beslutar. Centrumchef ser allt, flyttar arbete och ser nyckeltal. | Samma, utom att flytta arbete. | Flytt av arbete, se fråga 4. |
| Vad avgör beslutet? | Skadeklass 1–2: renoveras, 3: repareras, 4: skrotas. Teknikern kan avvika med en motivering. | Teknikern väljer fritt. | Klassen föreslår beslutet, och en avvikelse kräver motivering, se fråga 5. |
| Hur hanteras avvikelser? | Saknade lager markeras Saknas. Fel lager i paketet registreras ändå, med en kommentar. | Bara saknade lager. | Nytt alternativt flöde i UC-2: ett lager som inte stod på ordern läggs till vid mottagningen med en kommentar. |
| Vilka nyckeltal behöver chefen? | Ledtid från mottagen till beslut, andel som går att renovera och sparat stål per kund och månad. | Ledtid och andel renoverade. | Sparat stål läggs till, se fråga 8. |

## Följdfrågor

Följdfrågorna från Del A är besvarade ovan: flödet (Martins fråga 1), ändrat beslut (fråga 2), att stoppa en
skrotning (fråga 3) och chefens nyckeltal (Martins fråga 9). Nya frågor att ställa:

1. Får centrumchefen också ändra ett beslut, eller bara flytta lagret till en annan tekniker?
2. Ett lager som inte stod på ordern: ska kunden godkänna det innan det inspekteras?
3. Räknas ett reparerat lager också som en besparing, eller bara ett renoverat?
