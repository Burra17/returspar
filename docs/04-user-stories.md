# 04 – User stories

Prioriterade med MoSCoW. Varje story går att spåra till ett use case i [03](03-use-cases.md), en vy i
[05](05-design/README.md) och en issue i [GitHub Project](https://github.com/users/Burra17/projects/8).
Must-stories räcker för det kunden sa är viktigast första veckan: att skicka in en order och följa varje lager till
beslut (svar 10 i [02](02-kundfragor.md)).

| Epic | Must | Should | Could | Won't |
|---|---|---|---|---|
| 1 Kundens insyn | 1.1, 1.2, 1.3, 1.4 | 1.6 | 1.5 | 1.7 |
| 2 Inspektion och beslut | 2.1, 2.2, 2.4, 2.6 | 2.3 | 2.5 | |
| 3 Uppföljning för centret | 3.1 | 3.2, 3.3, 3.4, 3.5 | | |
| 4 Konto och inloggning | 4.1, 4.3 | 4.2 | | |

## Epic 1: Kundens insyn

### US-1.1: Skicka in returorder

**Som** kund **vill jag** skicka in en returorder med de lager som ska renoveras **så att** centret vet vad som kommer och jag kan följa varje lager.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Must | M | UC-1 | 7 Ny returorder | [#17](https://github.com/Burra17/returspar/issues/17) |

**Acceptanskriterier**
- [ ] **Givet** att jag är inloggad som kund **när** jag skickar en order med kontaktperson och två lager (lagertyp, storlek och serienummer) **så** sparas ordern med ett ordernummer, och båda lagren får status *Registrerad*.
- [ ] **Givet** en order utan kontaktperson, eller ett lager utan lagertyp, storlek eller serienummer **när** jag skickar den **så** visas vad som saknas vid fältet och inget sparas.
- [ ] **Givet** en order utan lager **när** jag skickar den **så** visas "Lägg till minst ett lager" och inget sparas.
- [ ] **Givet** samma serienummer två gånger i ordern **när** jag skickar den **så** markeras raden med fel och inget sparas.
- [ ] **Givet** att jag skickar en order **när** den sparas **så** hör den till mitt företag, oavsett vad som står i anropet.

### US-1.2: Se företagets ordrar

**Som** kund **vill jag** se alla mitt företags ordrar med en sammanfattning **så att** jag ser hur det går utan att ringa.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Must | M | UC-4 | 2 Orderlista | [#18](https://github.com/Burra17/returspar/issues/18) |

**Acceptanskriterier**
- [ ] **Givet** att mitt företag har tre ordrar **när** jag öppnar orderlistan **så** ser jag alla tre, nyast först, med datum, antal lager och antal lager per status.
- [ ] **Givet** att en kollega på samma företag skapat en order **när** jag öppnar orderlistan **så** ser jag den ordern också.
- [ ] **Givet** att ett annat företag har ordrar **när** jag öppnar orderlistan **så** syns ingen av dem.
- [ ] **Givet** att mitt företag inte har några ordrar **när** jag öppnar listan **så** ser jag "Inga ordrar än" och *Skapa din första*.
- [ ] **Givet** att ordrarna inte kan hämtas **när** jag öppnar listan **så** ser jag ett felmeddelande och *Försök igen*.

### US-1.3: Se en order och dess lager

**Som** kund **vill jag** öppna en order och se varje lager med status och beslut **så att** jag vet vilka lager som kommer tillbaka.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Must | S | UC-4 | 3 Ordervy | [#19](https://github.com/Burra17/returspar/issues/19) |

**Acceptanskriterier**
- [ ] **Givet** en order med fyra lager **när** jag öppnar den **så** ser jag serienummer, status och beslut för alla fyra.
- [ ] **Givet** ett lager som inte kom fram till centret **när** jag öppnar ordern **så** har det status *Saknas*.
- [ ] **Givet** ett annat företags order **när** jag öppnar den via dess id **så** svarar API:t 404.

### US-1.4: Se beslut, skäl och tidslinje för ett lager

**Som** kund **vill jag** se beslutet och skälet för ett lager och när varje steg hände **så att** jag kan planera stoppet och förstå varför ett lager skrotas.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Must | M | UC-4 | 4 Lagrets detaljvy | [#20](https://github.com/Burra17/returspar/issues/20) |

**Acceptanskriterier**
- [ ] **Givet** ett skrotat lager **när** jag öppnar det **så** ser jag beslutet, skadeklassen, skadetyperna och kommentaren till kunden.
- [ ] **Givet** ett lager som passerat fyra steg **när** jag öppnar det **så** visar tidslinjen alla fyra med datum och tid.
- [ ] **Givet** att teknikern skrivit en intern kommentar **när** jag öppnar lagret **så** syns den inte, och inte heller teknikerns namn.
- Kriteriet om ändrat beslut är flyttat till [US-2.3](#us-23-ändra-ett-beslut): beslutet kan inte ändras förrän där. Svaret har redan fältet `decisionChanged`.

### US-1.5: Godkänna skrotning

**Som** kund **vill jag** godkänna ett skrotbeslut innan lagret skrotas **så att** jag kan välja ett nytt lager i stället.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Could | M | UC-4 | 4 Lagrets detaljvy | [#21](https://github.com/Burra17/returspar/issues/21) |

**Acceptanskriterier**
- [ ] **Givet** ett lager med beslutet *Skrota* **när** jag godkänner **så** går lagret vidare till *Skrotad*.
- [ ] **Givet** ett lager med beslutet *Renovera* **när** jag försöker godkänna **så** nekas det (409).

### US-1.6: Markering av nytt

**Som** kund **vill jag** se vilka ordrar som har ändrats sedan jag tittade senast **så att** jag inte behöver öppna alla.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Should | S | UC-4 | 2 Orderlista | [#22](https://github.com/Burra17/returspar/issues/22) |

**Acceptanskriterier**
- [ ] **Givet** att ett lager fått ett beslut efter mitt senaste besök **när** jag öppnar orderlistan **så** är ordern markerad *Nytt*.
- [ ] **Givet** en markerad order **när** jag har öppnat den **så** är markeringen borta nästa gång.

### US-1.7: Spåra paketet under frakten

**Som** kund **vill jag** följa paketet på vägen till centret **så att** jag vet när det har kommit fram.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Won't | L | – | – | [#23](https://github.com/Burra17/returspar/issues/23) |

**Varför Won't:** Frakten ligger utanför scope (se [01](01-foretaget.md)). Kräver integration med fraktbolag.

## Epic 2: Inspektion och beslut

### US-2.1: Ta emot en order

**Som** tekniker **vill jag** bocka av lagren i ett paket mot ordern **så att** det syns direkt om något lager saknas.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Must | M | UC-2 | 3 Ordervy (tekniker) | [#24](https://github.com/Burra17/returspar/issues/24) |

**Acceptanskriterier**
- [ ] **Givet** en order med tre lager **när** jag bockar av alla tre och bekräftar **så** får de status *Mottagen* med tidpunkt och hamnar i arbetskön.
- [ ] **Givet** en order med tre lager **när** jag bockar av två och bekräftar **så** får det tredje status *Saknas*.
- [ ] **Givet** ett lager i paketet som inte står på ordern **när** jag lägger till det med lagertyp, storlek, serienummer och en kommentar **så** får det status *Mottagen*, och kunden ser det på ordern.
- [ ] **Givet** en order som redan är mottagen **när** jag bekräftar igen **så** nekas det (409) och inget ändras.

### US-2.2: Registrera beslut

**Som** tekniker **vill jag** registrera skadeklass, skadetyp och beslut med några klick **så att** jag kan gå vidare till nästa lager.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Must | L | UC-3 | 8 Inspektion | [#25](https://github.com/Burra17/returspar/issues/25) |

**Acceptanskriterier**
- [ ] **Givet** ett lager jag äger **när** jag väljer skadeklass 1 eller 2 **så** föreslås *Renovera*, vid 3 *Reparera* och vid 4 *Skrota*.
- [ ] **Givet** skadeklass 2 och det föreslagna beslutet **när** jag sparar **så** får lagret status *Inspekterad* med tidpunkt.
- [ ] **Givet** skadeklass 4 **när** jag väljer *Renovera* utan motivering **så** visas "Skriv varför du avviker" och inget sparas. Med en motivering sparas beslutet.
- [ ] **Givet** ett beslut utan skadeklass **när** jag sparar **så** visas "Välj skadeklass" och inget sparas.
- [ ] **Givet** en inspektion **när** jag väljer *Skrota* eller *Reparera* utan skadetyp **så** visas "Välj minst en skadetyp" och inget sparas.
- [ ] **Givet** en inspektion **när** jag skriver en intern kommentar och en kommentar till kunden **så** sparas båda, och bara den till kunden syns för kunden.

*Starta* ligger i [US-2.4](#us-24-arbetskö), eftersom knappen finns på kortet i arbetskön.

### US-2.3: Ändra ett beslut

**Som** tekniker **vill jag** ändra ett beslut med en motivering om jag hittar ny skada **så att** beslutet stämmer och det syns varför det ändrades.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Should | M | UC-3 | 8 Inspektion | [#26](https://github.com/Burra17/returspar/issues/26) |

**Acceptanskriterier**
- [ ] **Givet** ett lager *Under arbete* med beslutet *Renovera* **när** jag ändrar till *Skrota* med en motivering **så** sparas det nya beslutet, och det gamla finns kvar i historiken.
- [ ] **Givet** en ändring utan motivering **när** jag sparar **så** nekas den med ett felmeddelande.
- [ ] **Givet** ett lager som är *Skickat tillbaka* eller *Skrotat* **när** jag försöker ändra beslutet **så** nekas det (409).
- [ ] **Givet** att beslutet har ändrats **när** kunden öppnar lagret **så** ser kunden det nya beslutet och att det ändrats, men inte motiveringen (flyttat från US-1.4).

### US-2.4: Arbetskö

**Som** tekniker **vill jag** se mottagna lager äldst först och mina påbörjade överst **så att** jag vet vad jag ska ta härnäst.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Must | S | UC-3 | 5 Arbetskö | [#27](https://github.com/Burra17/returspar/issues/27) |

**Acceptanskriterier**
- [ ] **Givet** ett mottaget lager **när** jag väljer *Starta* **så** blir jag ägare av lagret, och det visas under *Mina påbörjade*. Startar en kollega samma lager samtidigt får den som sparar sist 409.
- [ ] **Givet** ett lager som en kollega äger **när** jag väljer *Starta* **så** visas vem som äger det (403).
- [ ] **Givet** tre mottagna lager **när** jag öppnar kön **så** visas de sorterade efter när de togs emot, äldst först, med antal dagar.
- [ ] **Givet** att jag äger ett lager utan beslut **när** jag öppnar kön **så** visas den överst under *Mina påbörjade*.
- [ ] **Givet** att en kollega har en påbörjad inspektion **när** jag öppnar kön **så** visas den inte under *Mina påbörjade*.

### US-2.5: Foto vid inspektion

**Som** tekniker **vill jag** bifoga foto på skadan **så att** kunden ser skälet till skrotningen.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Could | L | UC-3 | 8 Inspektion | [#28](https://github.com/Burra17/returspar/issues/28) |

**Acceptanskriterier**
- [ ] **Givet** en inspektion jag äger **när** jag laddar upp en JPG under 5 MB **så** sparas den och visas för kunden.
- [ ] **Givet** en fil som inte är en bild, eller som är större än 5 MB **när** jag laddar upp den **så** nekas den.

### US-2.6: Flytta lagret genom stegen

**Som** tekniker **vill jag** flytta lagret till *Under arbete* och *Skickad tillbaka*, eller *Skrotad* **så att** kunden ser var det är.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Must | S | UC-3 | 4 Lagrets detaljvy | [#29](https://github.com/Burra17/returspar/issues/29) |

**Acceptanskriterier**
- [ ] **Givet** ett *Inspekterat* lager med beslutet *Renovera* **när** jag väljer *Starta arbete* **så** får det status *Under arbete* med tidpunkt.
- [ ] **Givet** ett lager *Under arbete* **när** jag väljer *Skicka tillbaka* **så** får det status *Skickad tillbaka* med tidpunkt.
- [ ] **Givet** ett *Inspekterat* lager med beslutet *Skrota* **när** jag avslutar **så** får det status *Skrotad* utan att gå via *Under arbete*.
- [ ] **Givet** ett lager *Mottagen* **när** jag försöker sätta *Skickad tillbaka* direkt **så** nekas det (409).

## Epic 3: Uppföljning för centret

### US-3.1: Medianledtid

**Som** centrumchef **vill jag** se medianledtiden från mottaget till beslut **så att** jag ser om centret blir snabbare.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Must | M | UC-5 | 6 Översikt | [#30](https://github.com/Burra17/returspar/issues/30) |

**Acceptanskriterier**
- [ ] **Givet** fem lager som beslutats de senaste 30 dagarna efter 1, 2, 3, 4 och 9 dagar **när** jag öppnar översikten **så** visas medianen 3 dagar.
- [ ] **Givet** lager som skickats tillbaka under perioden **när** jag öppnar översikten **så** visas också medianen från mottaget till *Skickad tillbaka*, som ett andra tal.
- [ ] **Givet** färre än tre beslut under perioden **när** jag öppnar översikten **så** visas "För lite data".
- [ ] **Givet** att jag är inloggad som kund eller tekniker **när** jag anropar översikten **så** svarar API:t 403.

### US-3.2: Lager som legat för länge

**Som** centrumchef **vill jag** se lager som legat mer än 5 arbetsdagar utan beslut **så att** jag kan agera innan kunden ringer.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Should | S | UC-5 | 6 Översikt | [#31](https://github.com/Burra17/returspar/issues/31) |

**Acceptanskriterier**
- [ ] **Givet** ett lager mottaget för 6 arbetsdagar sedan utan beslut **när** jag öppnar översikten **så** finns det i listan.
- [ ] **Givet** ett lager mottaget för 4 arbetsdagar sedan **när** jag öppnar översikten **så** finns det inte i listan.

### US-3.3: Materialbesparing

**Som** centrumchef **vill jag** se hur många kilo stål renoveringen har sparat per kund och månad **så att** centret kan använda siffran i rapporter och när säljarna pratar med kunder.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Should | M | UC-4, UC-5 | 6 Översikt, 2 Orderlista | [#32](https://github.com/Burra17/returspar/issues/32) |

Kunden bad om besparingen i svar 6 och 8 i [02](02-kundfragor.md). Den är mätvärde 3 i [06](06-teknisk-plan.md).

**Acceptanskriterier**
- [ ] **Givet** en lagertyp som väger 10 kg och två lager av den typen som renoverats i december **när** jag öppnar översikten **så** visas 14 kg sparat stål för den kunden i december (70 % av vikten per lager).
- [ ] **Givet** lager med beslutet *Reparera* eller *Skrota* **när** besparingen räknas **så** räknas de inte med.
- [ ] **Givet** ett lager vars beslut ändrats från *Renovera* till *Skrota* **när** besparingen räknas **så** räknas det inte med.
- [ ] **Givet** att jag är inloggad som kund **när** jag öppnar orderlistan **så** ser jag mitt företags besparing i kilo, och inget om andra företag.

### US-3.4: Andel renoverade

**Som** centrumchef **vill jag** se andelen lager som renoveras i stället för att skrotas **så att** jag kan följa cirkulariteten.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Should | S | UC-5 | 6 Översikt | [#33](https://github.com/Burra17/returspar/issues/33) |

**Acceptanskriterier**
- [ ] **Givet** tio beslut under perioden varav sju *Renovera* **när** jag öppnar översikten **så** visas 70 %.

### US-3.5: Flytta lager till annan tekniker

**Som** centrumchef **vill jag** flytta ett lager till en annan tekniker **så att** inget lager fastnar när någon är sjuk eller har för mycket.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Should | S | UC-5 | 6 Översikt | [#43](https://github.com/Burra17/returspar/issues/43) |

**Acceptanskriterier**
- [ ] **Givet** ett lager som ägs av tekniker A **när** jag flyttar det till tekniker B **så** blir B ägare, lagret visas under B:s *Mina påbörjade*, och flytten sparas i historiken.
- [ ] **Givet** en användare som inte är tekniker **när** jag försöker flytta ett lager till den **så** nekas det (400).
- [ ] **Givet** ett lager som är *Skickat tillbaka* eller *Skrotat* **när** jag försöker flytta det **så** nekas det (409).

## Epic 4: Konto och inloggning

### US-4.1: Logga in

**Som** användare **vill jag** logga in och hamna på min rolls startvy **så att** jag kommer direkt till det jag ska göra.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Must | M | UC-6 | 1 Inloggning | [#34](https://github.com/Burra17/returspar/issues/34) |

**Acceptanskriterier**
- [ ] **Givet** ett kundkonto **när** jag loggar in med rätt uppgifter **så** hamnar jag på orderlistan. Teknikern hamnar på arbetskön och centrumchefen på översikten.
- [ ] **Givet** fel lösenord eller okänd e-post **när** jag loggar in **så** visas samma meddelande, "Fel e-post eller lösenord".
- [ ] **Givet** att jag inte är inloggad **när** jag anropar ett skyddat API **så** svarar det 401.

### US-4.2: Förbli inloggad

**Som** användare **vill jag** förbli inloggad under arbetsdagen **så att** jag inte behöver logga in var 15:e minut.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Should | M | UC-6 | – | [#35](https://github.com/Burra17/returspar/issues/35) |

**Acceptanskriterier**
- [ ] **Givet** en giltig refresh token **när** access token har gått ut **så** får jag ett nytt par utan att logga in.
- [ ] **Givet** en refresh token som redan använts **när** den används igen **så** nekas den (401), och hela kedjan återkallas.
- [ ] **Givet** en inloggning för 8 dagar sedan **när** jag försöker förnya **så** nekas det (401).

### US-4.3: Logga ut

**Som** användare **vill jag** logga ut **så att** ingen annan kan använda min session på en delad surfplatta.

| Prioritet | Storlek | Use case | Vy | Issue |
|---|---|---|---|---|
| Must | XS | UC-6 | Alla vyer (toppen) | [#36](https://github.com/Burra17/returspar/issues/36) |

**Acceptanskriterier**
- [ ] **Givet** att jag är inloggad **när** jag loggar ut **så** hamnar jag på inloggningen och min refresh token fungerar inte längre.

## Missbruksberättelser

### MB-1: Läsa en annan kunds order

**Som** angripare med ett kundkonto **vill jag** öppna ett annat företags order genom att ändra id i anropet **så att** jag ser deras lager och beslut.

**Ska nekas:**
- [ ] **Givet** att jag är inloggad som kund på företag A **när** jag anropar `GET /api/orders/{id}` för en order hos företag B **så** svarar API:t 404, inte 403, så att det inte syns att ordern finns.
- [ ] **Givet** samma sak för ett lager **när** jag anropar `GET /api/orders/{orderId}/bearings/{id}` **så** svarar API:t 404. Teknikerns adress `GET /api/bearings/{id}` ger kunden 403.

Issue: [#37](https://github.com/Burra17/returspar/issues/37) · Use case: UC-4

### MB-2: Se centrets interna uppgifter

**Som** nyfiken kund **vill jag** läsa teknikerns interna kommentarer och namn i API-svaret **så att** jag får mer än centret vill visa.

**Ska nekas:**
- [ ] **Givet** ett lager med en intern kommentar **när** jag som kund hämtar lagret **så** saknas fälten för intern kommentar och tekniker helt i JSON-svaret.
- [ ] **Givet** att jag är kund **när** jag anropar översiktens API **så** svarar det 403.

Issue: [#38](https://github.com/Burra17/returspar/issues/38) · Use case: UC-4, UC-5

### MB-3: Ändra en annan teknikers inspektion

**Som** tekniker **vill jag** ändra beslutet i en kollegas inspektion **så att** mina siffror ser bättre ut.

**Ska nekas:**
- [ ] **Givet** en inspektion som ägs av en annan tekniker **när** jag skickar ett nytt beslut **så** svarar API:t 403 och beslutet är oförändrat.

Issue: [#39](https://github.com/Burra17/returspar/issues/39) · Use case: UC-3

### MB-4: Skriva över historiken

**Som** tekniker som gjort fel **vill jag** ändra beslutet efter att lagret är skickat **så att** ingen ser att jag bedömde fel.

**Ska nekas:**
- [ ] **Givet** ett lager *Skickad tillbaka* eller *Skrotad* **när** jag skickar ett nytt beslut **så** svarar API:t 409.
- [ ] **Givet** ett beslutat lager **när** jag försöker ta bort ett beslut eller en statusändring (`DELETE` på `/decisions` eller `/status`) **så** finns ingen endpoint för det (405), och beslutet och statusen är oförändrade.

Issue: [#40](https://github.com/Burra17/returspar/issues/40) · Use case: UC-3

### MB-5: Sätta eget beslut eller företag

**Som** angripare med ett kundkonto **vill jag** skicka med `status`, `decision` eller `customerId` när jag skapar en order **så att** mina lager ser renoverade ut, eller hamnar hos ett annat företag.

**Ska nekas:**
- [ ] **Givet** att jag skickar en order med `status: "Skickad tillbaka"` och ett annat `customerId` **när** den sparas **så** får lagren status *Registrerad* och ordern hör till mitt företag. Extra fält ignoreras.
- [ ] **Givet** att jag är kund **när** jag anropar teknikerns endpoint för beslut **så** svarar API:t 403.

Issue: [#41](https://github.com/Burra17/returspar/issues/41) · Use case: UC-1

### MB-6: Gissa lösenord

**Som** angripare **vill jag** prova många lösenord mot inloggningen **så att** jag kommer in på ett konto.

**Ska nekas:**
- [ ] **Givet** fem inloggningsförsök från samma IP inom en minut **när** jag gör ett sjätte **så** svarar API:t 429 med `Retry-After`.
- [ ] **Givet** fem fel lösenord i rad på samma konto **när** jag försöker igen med rätt lösenord **så** är kontot tillfälligt låst och svaret är detsamma som vid fel lösenord.

Issue: [#42](https://github.com/Burra17/returspar/issues/42) · Use case: UC-6

### MB-7: Ta en kollegas lager

**Som** tekniker **vill jag** flytta en kollegas lager till mig själv **så att** jag får de enkla lagren och mina siffror ser bättre ut.

**Ska nekas:**
- [ ] **Givet** ett lager som en kollega har startat **när** jag som tekniker anropar `POST /api/bearings/{id}/start` **så** svarar API:t 403 med vem som äger lagret, och ägaren är oförändrad.
- [ ] **Givet** att jag är kund eller centrumchef **när** jag anropar samma endpoint **så** svarar API:t 403.

> Chefens flytt av lager (`PUT /api/bearings/{id}/assignee`) kommer med [US-3.5](https://github.com/Burra17/returspar/issues/43). Då testas också att en tekniker och en kund får 403 där.

Issue: [#44](https://github.com/Burra17/returspar/issues/44) · Use case: UC-5
