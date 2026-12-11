# 03 – Use cases

Bygger på kundsvaren i [02 – Kundfrågor](02-kundfragor.md). Statusflödet för ett lager: Registrerad → Mottagen → Inspekterad → Under arbete → Skickad tillbaka, med slutlägena Skrotad och Saknas. Vyerna finns i [05 – Design](05-design/README.md).

## Use case-diagram

```mermaid
flowchart LR
    Kund([Kund])
    Tekniker([Tekniker])
    Chef([Centrumchef])

    subgraph Returspår
        UC6((UC-6 Logga in))
        UC1((UC-1 Skicka in returorder))
        UC4((UC-4 Följa order och lager))
        UC2((UC-2 Ta emot order))
        UC3((UC-3 Inspektera och besluta))
        UC5((UC-5 Följa upp centret))
    end

    Kund --- UC6
    Kund --- UC1
    Kund --- UC4
    Tekniker --- UC6
    Tekniker --- UC2
    Tekniker --- UC3
    Chef --- UC6
    Chef --- UC5
```

## UC-1: Skicka in returorder

| | |
|---|---|
| **Aktör** | Kund (Jonas) |
| **Förvillkor** | Kunden är inloggad och tillhör ett kundföretag. |
| **Huvudflöde** | 1. Kunden väljer *Ny returorder*.<br>2. Kunden fyller i kontaktperson och, om kunden vill, en egen referens (till exempel inköpsorder). Företaget kommer från inloggningen.<br>3. Kunden lägger till ett lager i taget: lagertyp från en lista, storlek och serienummer.<br>4. Kunden skickar ordern.<br>5. Systemet skapar ordern med status *Registrerad* på varje lager och visar ordernumret. |
| **Alternativa flöden** | 3a. Kunden tar bort ett lager innan ordern skickas.<br>4a. Kunden avbryter: inget sparas. |
| **Felflöden** | 4b. Kontaktperson, lagertyp, storlek eller serienummer saknas, eller ordern har inga lager: systemet visar vad som saknas vid fältet, och inget sparas (400).<br>4c. Samma serienummer finns två gånger i ordern: systemet visar fel på raden (400).<br>4d. Sessionen har gått ut: kunden skickas till inloggningen (401). |
| **User stories** | US-1.1 |
| **Vy** | 7 Ny returorder |

## UC-2: Ta emot order

| | |
|---|---|
| **Aktör** | Tekniker (Elin) |
| **Förvillkor** | Teknikern är inloggad. Paketet har kommit till centret, och ordern har status *Registrerad*. |
| **Huvudflöde** | 1. Teknikern söker fram ordern med ordernumret på följesedeln.<br>2. Systemet visar orderns lager.<br>3. Teknikern bockar av varje lager som finns i paketet.<br>4. Teknikern bekräftar mottagningen.<br>5. Systemet sätter avbockade lager till *Mottagen* med tidpunkt. Lagren hamnar i arbetskön. |
| **Alternativa flöden** | 3a. Ett lager saknas i paketet: teknikern bockar inte av det. Vid 5 får det status *Saknas*, och kunden ser det på ordern.<br>3b. Paketet innehåller ett lager som inte står på ordern: teknikern lägger till det med lagertyp, storlek, serienummer och en kommentar. Det får status *Mottagen* som de andra, och kunden ser det på ordern. |
| **Felflöden** | 1a. Ordernumret finns inte: systemet visar "Ingen order med det numret" (404).<br>4a. Ordern är redan mottagen: systemet visar det och ändrar ingenting (409). |
| **User stories** | US-2.1 |
| **Vy** | 3 Ordervy (teknikerns läge) |

## UC-3: Inspektera och besluta

| | |
|---|---|
| **Aktör** | Tekniker (Elin) |
| **Förvillkor** | Teknikern är inloggad. Lagret har status *Mottagen*. |
| **Huvudflöde** | 1. Teknikern öppnar arbetskön, där mottagna lager visas äldst först.<br>2. Teknikern väljer *Starta* på ett lager. Systemet gör teknikern till ägare av lagret.<br>3. Teknikern väljer skadeklass 1–4. Systemet föreslår ett beslut: klass 1–2 *Renovera*, 3 *Reparera*, 4 *Skrota*.<br>4. Teknikern väljer skadetyper från listan och skriver eventuellt en kommentar till kunden och en intern kommentar.<br>5. Teknikern sparar med det föreslagna beslutet. Systemet sätter status *Inspekterad* med tidpunkt, och kunden ser beslut, skadeklass och skadetyp.<br>6. Senare flyttar teknikern lagret vidare: *Under arbete*, sedan *Skickad tillbaka*. Ett lager med beslutet *Skrota* går från *Inspekterad* till *Skrotad*. |
| **Alternativa flöden** | 2a. Teknikern har redan en påbörjad inspektion: den visas överst under *Mina påbörjade* och öppnas med *Fortsätt*.<br>5a. Teknikern väljer ett annat beslut än det föreslagna och skriver en motivering. Systemet sparar beslutet och motiveringen.<br>6a. Teknikern hittar ny skada under arbetet: hon ändrar beslutet med en motivering, till exempel till *Skrota*. Det gamla beslutet sparas i historiken, och kunden ser att beslutet har ändrats. |
| **Felflöden** | 2b. Lagret ägs redan av en annan tekniker: systemet visar vem, och teknikern kan inte ändra det (403).<br>5b. Skadeklass saknas: systemet visar "Välj skadeklass" (400).<br>5c. *Skrota* eller *Reparera* utan skadetyp: systemet visar "Välj minst en skadetyp" (400).<br>5d. Ett annat beslut än det föreslagna utan motivering: systemet visar "Skriv varför du avviker" (400).<br>6b. Beslutet ändras efter att lagret är *Skickat tillbaka* eller *Skrotat*: systemet nekar (409).<br>6c. Statusen hoppar över ett steg, till exempel från *Mottagen* till *Skickad tillbaka*: systemet nekar (409). |
| **User stories** | US-2.2, US-2.3, US-2.4, US-2.6 |
| **Vy** | 5 Arbetskö, 8 Inspektion |

## UC-4: Följa order och lager

| | |
|---|---|
| **Aktör** | Kund (Jonas) |
| **Förvillkor** | Kunden är inloggad. Kundföretaget har minst en order. |
| **Huvudflöde** | 1. Kunden loggar in och landar på orderlistan.<br>2. Systemet visar företagets ordrar, med en sammanfattning per order ("3 klara · 1 skrotas · 2 inspekteras") och en markering på ordrar med något nytt.<br>3. Kunden öppnar en order och ser dess lager med status och beslut.<br>4. Kunden öppnar ett lager och ser beslut, skadeklass, skadetyp, kommentaren till kunden och en tidslinje över stegen.<br>5. Kunden ser hur många kilo stål företagets renoverade lager har sparat. |
| **Alternativa flöden** | 2a. Företaget har inga ordrar: systemet visar "Inga ordrar än" och knappen *Skapa din första*.<br>4a. Beslutet har ändrats: kunden ser det nya beslutet och att det ändrats, men inte det gamla eller motiveringen (US-2.3, MB-2). |
| **Felflöden** | 2b. Ordrarna kan inte hämtas: systemet visar "Kunde inte hämta ordrar" och *Försök igen*.<br>3a. Kunden försöker öppna en annan kunds order, till exempel genom att ändra id i adressen: systemet svarar som om ordern inte finns (404). |
| **User stories** | US-1.2, US-1.3, US-1.4, US-1.6, US-3.3 |
| **Vy** | 2 Orderlista, 3 Ordervy, 4 Lagrets detaljvy |

## UC-5: Följa upp centret

| | |
|---|---|
| **Aktör** | Centrumchef (Mika) |
| **Förvillkor** | Centrumchefen är inloggad. |
| **Huvudflöde** | 1. Centrumchefen loggar in och landar på översikten.<br>2. Systemet visar för de senaste 30 dagarna: medianledtid från *Mottagen* till *Inspekterad*, medianen till *Skickad tillbaka*, andelen lager som renoveras. Under dem sparat stål i kilo per kund och månad för de senaste tolv månaderna.<br>3. Systemet visar lager som har legat längre än 5 arbetsdagar utan beslut, äldst först, med ägaren.<br>4. Centrumchefen öppnar ett lager i listan och ser dess detaljer. |
| **Alternativa flöden** | 2a. Centrumchefen väljer en annan period, till exempel 90 dagar.<br>4a. Lagret har fastnat hos en tekniker: centrumchefen flyttar det till en annan tekniker. Systemet byter ägare och sparar flytten i historiken. |
| **Felflöden** | 2b. Det finns för få beslut för att räkna en median: systemet visar "För lite data" i stället för en siffra.<br>1a. En kund eller tekniker försöker öppna översikten: systemet nekar (403).<br>4b. En tekniker försöker flytta ett lager: systemet nekar (403).<br>4c. Lagret flyttas till en användare som inte är tekniker: systemet nekar (400).<br>4d. Lagret är redan *Skickat tillbaka* eller *Skrotat*: flytten nekas (409). |
| **User stories** | US-3.1, US-3.2, US-3.3, US-3.4, US-3.5 |
| **Vy** | 6 Översikt |

## UC-6: Logga in

| | |
|---|---|
| **Aktör** | Kund, tekniker, centrumchef |
| **Förvillkor** | Användaren har ett konto. |
| **Huvudflöde** | 1. Användaren anger e-post och lösenord.<br>2. Systemet kontrollerar uppgifterna och skapar en session.<br>3. Användaren landar på sin rolls startvy: kunden på orderlistan, teknikern på arbetskön och centrumchefen på översikten. |
| **Alternativa flöden** | 3a. Sessionen förnyas automatiskt i bakgrunden så länge användaren är aktiv, högst 7 dagar.<br>3b. Användaren loggar ut: sessionen avslutas och användaren kommer till inloggningen. |
| **Felflöden** | 2a. Fel e-post eller lösenord: systemet visar "Fel e-post eller lösenord" och säger inte vilket (401).<br>2b. För många försök: systemet ber användaren vänta (429).<br>2c. Kontot är låst efter fem fel i rad: samma meddelande som 2a (401). |
| **User stories** | US-4.1, US-4.2, US-4.3 |
| **Vy** | 1 Inloggning |
