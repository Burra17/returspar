# AI-logg

Vad jag har använt AI (Claude) till och vad jag själv har ändrat eller bestämt.

| Datum      | Vad AI användes till                                                                                                     | Vad jag gjorde och ändrade                                                                                |
| ---------- | ------------------------------------------------------------------------------------------------------------------------ | --------------------------------------------------------------------------------------------------------- |
| 2026-11-30 | Grillning om luckor i caset: vad mejlet inte säger, och vad som är kundens regler, mina egna designval eller antaganden. | Svarade på grillningen och valde de tio frågeområdena och vilka som blir antaganden i stället för frågor. |
| 2026-11-30 | Tre formuleringsförslag per kundfråga.                                                                                   | Valde formulering per fråga. Bytte till AI:ns förslag på fråga 7, 9 och 10 efter granskning.              |
| 2026-11-30 | Mallar med rubriker för docs/01–06 och README.                                                                           | Fyllde i innehållet senare, se raderna nedan.                                                                 |
| 2026-11-30 | Skapa issues, projektfält och automatiseringar via gh utifrån mina beslut i grillningen; guidning för vyerna.            | Bestämde uppdelning, fält och storlekar. Satte upp vyerna själv.                                          |
| 2026-12-01 | Grillning om intressenter och personas, sedan ett utkast till docs/01-foretaget.md byggt på mina stödord och svar. | Läste källorna och skrev stödorden (fakta, CO₂, kostnad, ledtid, COP30). Valde kundpersona (pappersbruk) och intressenter. Granskade och ändrade utkastet. |
| 2026-12-03 | Grillning om tekniska val i docs/06 (arkitektur, databas, inloggning, validering, felhantering, tester, drift) med tre förslag per fråga, sedan inskrivning av besluten. | Valde Clean Architecture i stället för AI:ns förslag (vertical slices), utifrån kravet på tydliga lager. Valde FluentValidation och TanStack Query som jag använt förut. Bestämde Azure som mål med Render som reserv. Granskade texten. |
| 2026-12-03 | Grillning om vyerna (startvy per roll, innehåll, surfplatta eller dator) och ASCII-förslag att rita skisserna efter; granskning av skisserna; README i docs/05-design. | Valde upplägg per vy. Ritade skisserna själv i Excalidraw och rättade efter granskningen. Lade till att alla vyer ska fungera på dator. |
| 2026-12-05 | Grillning om antaganden när kundsvaren uteblev, med tre förslag per fråga. Utkast till 02 (antaganden), 03 (use cases), 04 (stories och missbruksberättelser) och resten av 06 (domänmodell, statusflöde, endpoints, matris, mätvärden) byggt på mina val. Skript som skapade epics och story-issues i GitHub Project från 04. | Valde alla antaganden. Läste och granskade utkasten och issues innan commit. |
| 2026-12-06 | Steg-för-steg-guidning i Figma (mått, placering, gruppering, prototypkopplingar) och felsökning utifrån mina skärmdumpar. Uppdatering av docs/05-design och README med vyer, flöden och länkar. | Ritade alla sex wireframes och kopplade prototypen själv i Figma. Valde vilka vyer som blir wireframes och skrev texterna i dem. Testade de tre flödena. Granskade dokumenten innan commit. |
| 2026-12-07 | Jämförelse av kundsvaren med mina antaganden och grillning om vad som ska ändras (tre förslag per fråga). Utkast till uppdaterade 01, 02, 03, 04 och 06, och skript som skapade och uppdaterade issues. | Valde alla ändringar (statusflöde, skadeklass, flytt av lager, besparing som Should och mätvärde, orderns fält). Granskade utkasten och issues innan commit. |

## Del B: arbetssättet

Från 8 december har jag byggt appen tillsammans med AI (Claude Code) på samma sätt för varje story, i stället för att logga varje enskild ändring:

1. **Issue per story.** Varje user story och missbruksberättelse är en issue i GitHub Project, med egen gren och egen PR som stänger issuen. Issuen flyttas mellan kolumnerna på boarden när arbetet går framåt.
2. **Grillning före kod.** AI:n ställer numrerade frågor om det som inte är bestämt (till exempel statuskoder, var en knapp ska ligga, hur samtidiga ändringar hanteras), med tre förslag och en rekommendation per fråga. Jag väljer, och ibland ändrar jag förslaget.
3. **TDD.** AI:n skriver röda tester utifrån acceptanskriterierna, och de committas för sig. Sedan skrivs koden tills testerna är gröna.
4. **Kodgranskning.** Två AI-granskare går igenom ändringen parallellt: en mot kodstandard och en mot issuens kriterier. Fynden blir nya röda tester och sedan fixar.
5. **Min granskning och mitt test.** Jag läser ändringen och testar appen lokalt i webbläsaren med testkontona innan något committas.
6. **PR och merge.** AI:n committar och öppnar PR:en med beskrivning och bevis. Jag mergar när CI är grön, och testar sedan snabbt i drift.

Det AI:n gjorde mest av: kod, tester, PR-texter och kommandon mot GitHub. Det jag gjorde: alla beslut i grillningen, granskningen av koden, testerna i appen och mergen. Docs uppdateras i samma PR som koden de beskriver.
