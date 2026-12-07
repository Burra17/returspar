# 01 – Företaget

> Fiktivt skolcase inspirerat av SKF, byggt på offentlig information. Företaget har inte beställt något, och
> personerna nedan är påhittade.

## Företaget med egna ord

SKF är ett industriföretag med huvudkontor i Göteborg som gör kullager, tätningar, smörjsystem och tjänster för att
övervaka maskiners skick. Bolaget har cirka 30 000 anställda, finns i ungefär 130 länder, har runt 7 000 distributörer
och säljer till ett 20-tal industrier[^1]. (Caset anger cirka 37 000 anställda. Siffran skiljer sig mellan källor och år,
så jag använder SKF:s egen webbplats.)

En del av verksamheten är **remanufacturing**, det vill säga att renovera begagnade lager i stället för att skrota dem.
Lagret rengörs och inspekteras, och skadade delar byts mot nya. Det gör det billigare för kunden och minskar avfallet.
Enligt SKF ger ett renoverat lager upp till 90 % mindre koldioxidavtryck och upp till 75 % lägre livscykelkostnad
jämfört med ett nytt, och ledtiden kan bli kortare än att vänta på ett nytt lager som inte finns i lager[^2].
SKF har också tagit fram lager som är byggda för att renoveras om och om igen, där materialet väljs så att lagret
klarar krävande användning genom flera livscykler[^3]. Arbetet med renovering fick pris som ett av SBCOP:s Best Cases
på klimatmötet COP30 2025[^4].

Det betyder att renoveringen både är en affär och ett hållbarhetslöfte. Därför vill centret kunna **visa** hur mycket
material och koldioxid kunden sparar, inte bara säga det.

## Intressenter

| Intressent | Vad de vill | Använder systemet? |
|---|---|---|
| Kund (underhåll hos industrikunden) | Veta var lagren är och när de kommer tillbaka, utan att ringa | Ja, roll **Kund** |
| Tekniker på renoveringscentret | Registrera fynd och beslut snabbt, utan onödig administration | Ja, roll **Tekniker** |
| Centrumchef | Följa ledtider och andelen lager som går att renovera | Ja, roll **Centrumchef** |
| Kundtjänst på centret | Färre samtal om status, så att tid frigörs | Nej, men avlastas mest |
| Hållbarhetsansvarig eller inköp hos kunden | En siffra på sparat material och CO₂ till den egna hållbarhetsrapporten | Nej, får siffran via kunden |
| SKF:s säljare | Använda besparingen som säljargument för renovering i stället för nytt | Nej |
| SKF:s ledning | Visa att cirkularitetsarbetet ger resultat | Nej, får siffror via centrumchefen |

## Personas

### Persona 1: Kund – Jonas Ek, underhållsingenjör

- **Vem:** 42 år, underhållsingenjör på ett pappersbruk i Värmland. Ansvarar för att pappersmaskinerna går.
- **Situation:** När ett lager går sönder står en del av produktionen still. Han skickar begagnade lager till
  renoveringscentret några gånger i månaden.
- **Vill:** Veta *när* lagret kommer tillbaka, så att han kan planera stoppet. Detaljerna i inspektionen är mindre viktiga.
  Om ett lager skrotas vill han förstå varför.
- **Frustration i dag:** Han måste ringa centret och vänta på svar. Ibland vet inte den som svarar.
- **Teknik:** Dator vid skrivbordet, mobilen ute i fabriken.
- **Vad det betyder för lösningen:** Kundens första vy ska visa status per lager och när ordern beräknas vara klar.

### Persona 2: Tekniker – Elin Berg, tekniker i verkstaden

- **Vem:** 35 år, har jobbat med lager i tolv år. Erfaren och snabb.
- **Situation:** Står vid arbetsbänken i en verkstad med olja, handskar och buller. Inspekterar många lager per dag.
- **Vill:** Registrera vad hon hittade och sitt beslut på några sekunder, och sedan gå vidare till nästa lager.
- **Frustration i dag:** Administration tar tid från det riktiga jobbet, och samma sak skrivs på flera ställen.
- **Teknik:** Surfplatta vid arbetsbänken.
- **Vad det betyder för lösningen:** Stora knappar, fasta skadetyper att klicka på i stället för fritext, och så få fält
  som möjligt.

### Persona 3: Centrumchef – Mika Holm

- **Vem:** 50 år, chef för renoveringscentret.
- **Situation:** Tittar på siffrorna en gång i veckan inför mötet med ledningen.
- **Vill:** Se trender: blir ledtiden kortare, och ökar andelen lager som går att renovera? Enskilda lager är mindre
  intressanta.
- **Frustration i dag:** Siffrorna finns inte samlade, så det tar tid att ta fram dem, och de går inte att lita på.
- **Teknik:** Dator.
- **Vad det betyder för lösningen:** En översikt med några nyckeltal i stället för långa listor.

## Problemet i en mening

Kunderna kan inte själva se var deras lager är i renoveringen eller vad de har sparat, så de ringer, och centret saknar
samlade data för att visa resultatet och följa ledtiderna.

## Scope

Scopet bygger på kundsvaren i [02 – Kundfrågor](02-kundfragor.md). Kundens godkännande av skrotning och foto vid inspektion är medvetet Could (se [04](04-user-stories.md)). Materialbesparingen var Could i Del A, men blev ett mätvärde (Should) när kunden svarade.

### Med

- Kunden skickar in en returorder med de lager som ska renoveras och följer varje lager.
- Kunden ser beslutet för varje lager (renovera, reparera eller skrota) och skälet.
- Teknikern registrerar fynd och beslut per lager.
- Centrumchefen ser ledtider och andelen lager som går att renovera.
- Inloggning med tre roller, där varje kund bara ser sitt eget företags ordrar.

### Inte med

- Offerter, priser och betalningar (står i caset).
- Frakt och spårning av paketet på vägen till centret.
- Integration med SKF:s riktiga system. All data är påhittad, och lagertyper och serienummer är påhittade.

### Antaganden

- Systemet hanterar ett renoveringscenter.
- Fynd registreras som fasta skadetyper plus en fri kommentar (fasta typer går att räkna på, fritext gör det inte).

## Källor

[^1]: [SKF: Om SKF](https://www.skf.com/se/organisation/about-skf), hämtad 2026-12-01.
[^2]: [SKF: Remanufacturing](https://www.skf.com/se/services/remanufacturing), hämtad 2026-12-01.
[^3]: [SKF: lager som är gjorda för cirkularitet](https://news.cision.com/skf/r/skf-develops-first-bearings-designed-for-circular-performance,c4072883)
[^4]: [SKF presenterar cirkulära lösningar på COP30 och vinner SBCOP:s Best Cases](https://www.skf.com/se/news-and-events/news/2025/2025-Nov-10-skf-presents-scalable-clean-technologies-and-circular-solutions-at-cop30-wins-sbcops-best-cases), 2025-11-10.

Övrig källa: [SKF: års- och hållbarhetsredovisning 2025](https://news.cision.com/skf/r/skf-publishes-annual-and-sustainability-report-2025,c4317545)
