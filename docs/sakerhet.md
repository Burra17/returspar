# Säkerhetsgranskning av den driftsatta appen

Granskning av Returspår i drift med curl, enligt metoden från vecka 3 ([#51](https://github.com/Burra17/returspar/issues/51)). Varje missbruksberättelse (MB-1 till MB-7 i [docs/04](04-user-stories.md)) och grundskyddet prövades mot den riktiga adressen, inte mot en lokal kopia.

## Metod

| | |
|---|---|
| Datum | 11 december 2026 |
| API | `https://returspar-api.onrender.com` |
| Frontend | `https://returspar-web.onrender.com` |
| Version vid granskningen | `9170aee` (main efter [#82](https://github.com/Burra17/returspar/pull/82)) |
| Version vid omkörningen | `0770b7e` (main efter [#85](https://github.com/Burra17/returspar/pull/85)) |
| Testdata | De påhittade demoordrarna och testkontona i [README](../README.md#testkonton) |

- Anropen kördes för hand med `curl.exe` i PowerShell. Lösenordet lästes in i terminalen och lämnade den aldrig: det står inte i kommandona nedan, i loggar eller i repot.
- Varje anrop har ett förväntat svar som skrevs ner innan det kördes. Resultatet jämfördes sedan mot det.
- Kontroller av data efteråt (till exempel att ett beslut är oförändrat) gjordes med samma API, som rätt roll.
- Varje missbruksberättelse har också integrationstester som körs i CI vid varje PR. De står i sista kolumnen.

Två anrop ändrade data i drift med avsikt: MB-5 skapade ordern `SAKERHET-MB5` med lagret `SAK-1` hos Nordverk, och MB-7 startade lagret `NV-D201` som tekniker1.

## Missbruksberättelser

Id:n för demodatan: Nordverks order `DEMO-1002` = 3 med det skrotade lagret `NV-D204` = 8, `NV-D201` = 5 och `NV-D202` = 6. Bergsbrukets order `DEMO-2001` = 5 med lagret 15.

### MB-1 Kunden når ett annat företags order eller lager

| Anrop | Förväntat | Fick | | Test |
|---|---|---|---|---|
| Bergsbruket: `GET /api/orders/3` (Nordverks order) | 404 | 404 | ✅ | `OrderDetailTests.MB1_ett_annat_foretags_order_ger_404` |
| Bergsbruket: `GET /api/orders/3/bearings/8` (Nordverks lager) | 404 | 404 | ✅ | `CustomerBearingTests.MB1_ett_annat_foretags_lager_ger_404` |
| Nordverk: `GET /api/orders/3/bearings/15` (Bergsbrukets lager via egen order) | 404 | 404 | ✅ | samma |
| Nordverk: `GET /api/orders/5/bearings/15` (Bergsbrukets lager via deras order) | 404 | 404 | ✅ | samma |
| Nordverk: en order som inte finns | 404, samma som ovan | 404 | ✅ | |
| Nordverk: `GET /api/bearings/8` (teknikerns adress) | 403 | 403 | ✅ | `CustomerBearingTests.MB1_kunden_far_403_pa_teknikerns_adress_for_lagret` |
| Kontroll: Nordverk läser sin egen order | 200 | 200 | ✅ | |
| Bergsbruket: `GET /api/orders` | bara `DEMO-2001` | bara `DEMO-2001` | ✅ | |
| Bergsbruket: `GET /api/saved-steel` | bara Bergsbruket AB | bara Bergsbruket AB | ✅ | `SavedSteelTests` |

### MB-2 Kunden ser interna uppgifter

| Anrop | Förväntat | Fick | | Test |
|---|---|---|---|---|
| Kund: lagret i sin order, vilka fält | inga interna fält | `bearingTypeName, decision, decisionChanged, id, orderNumber, serialNumber, size, status, timeline` | ✅ | `CustomerBearingTests.MB2_svaret_saknar_intern_kommentar_motivering_och_tekniker` |
| Kund: beslutet, vilka fält | utan intern kommentar och avvikelsemotivering | `customerComment, damageClass, damageTypes, decidedAt, outcome` | ✅ | samma |
| Kund: lagren i ordern, vilka fält | inga interna fält | `bearingTypeName, id, outcome, serialNumber, size, status, unannounced` | ✅ | `OrderDetailTests.MB2_svaret_har_inga_interna_falt` |
| Jämförelse: tekniker på samma lager | interna fält finns | bland annat `ownerEmail`, `receiptComment`, `internalComment`, `deviationReason` | ✅ | |
| Kund och tekniker: `GET /api/dashboard` | 403 | 403 och 403 | ✅ | `DashboardTests.MB2_kund_och_tekniker_far_403` |

### MB-3 En tekniker ändrar en kollegas inspektion

Lagret `NV-D202` (6) är *Under arbete*, ägs av tekniker1 och har beslutet *Renovera*.

| Anrop | Förväntat | Fick | | Test |
|---|---|---|---|---|
| Tekniker2: nytt beslut på lagret | 403 | 403 "Lagret ägs av tekniker1@…" | ✅ | `RecordDecisionTests.MB3_en_kollegas_lager_med_beslut_ger_403_och_beslutet_ar_oforandrat` |
| Tekniker2: flytta lagret | 403 | 403 | ✅ | `MoveBearingTests.MB3_en_kollegas_lager_ger_403_och_ar_oforandrat` |
| Efteråt | beslut och status oförändrade | oförändrade | ✅ | |

### MB-4 Historiken skrivs över

Lagret `NV-D204` (8) är *Skrotat* och ägs av tekniker1.

| Anrop | Förväntat | Fick | | Test |
|---|---|---|---|---|
| Tekniker1: nytt beslut | 409 | 409 "har redan status Scrapped" | ✅ | `HistoryTests.MB4_ett_avslutat_lager_ger_409_vid_nytt_beslut_och_ar_oforandrat` |
| `DELETE` på beslut och på status | 405 | 405 och 405 | ✅ | `HistoryTests.MB4_det_finns_ingen_adress_for_att_ta_bort_historiken` |
| Efteråt | oförändrat | oförändrat | ✅ | |

### MB-5 Kunden sätter eget beslut eller företag

| Anrop | Förväntat | Fick | | Test |
|---|---|---|---|---|
| Nordverk: `POST /api/orders` med `customerId: 999` och egen status, beslut och ägare på lagret | 201, men fälten ignoreras | 201 | ✅ | `CreateOrderTests.MB5_ordern_hor_till_mitt_foretag_och_lagren_ar_registrerade_oavsett_anropet` |
| Nordverks lista efteråt | ordern hos Nordverk, lagret *Registrerat* utan beslut | `{"Registered":1}`, inget beslut | ✅ | samma |
| Kund och centrumchef: fatta beslut | 403 | 403 och 403 | ✅ | `RecordDecisionTests.MB5_bara_tekniker_far_fatta_beslut` |

### MB-6 Gissa lösenord

| Anrop | Förväntat | Fick | | Test |
|---|---|---|---|---|
| Sex inloggningar på en minut med en e-post som inte finns | 401 ×5, sedan 429 | **401 ×6** | ❌ F4 | |
| Fem fel lösenord för kund2 | 401 ×5 | 401 ×5 | ✅ | `LockoutTests.Efter_fem_fel_losenord_ar_kontot_last_och_svaret_detsamma` |
| Rätt lösenord direkt efter | 401 med samma text, kontot låst | 401 "Fel e-post eller lösenord" | ✅ | samma |
| **Omkörning efter F4:** sex inloggningar på en minut | 401 ×5, sedan 429 | 401 ×5, 429 | ✅ | `RateLimitTests.Sjatte_inloggningen_inom_en_minut_svarar_429_med_Retry_After`, `RateLimitTests.Taket_galler_aven_nar_anropen_gar_genom_olika_lastbalanserare` |
| **Omkörning:** ny påhittad `CF-Connecting-IP`, `True-Client-IP` och `X-Forwarded-For` i varje anrop | inget nytt tak | 403 ×6, Cloudflare stoppar rubriken redan i kanten | ✅ | |
| **Omkörning:** ny påhittad `True-Client-IP` och `X-Forwarded-For` i varje anrop | 401 ×5, sedan 429 | 401 ×5, 429 | ✅ | `RateLimitTests.Adresser_som_klienten_sjalv_skickar_raknas_inte` |

### MB-7 En tekniker tar en kollegas lager

Lagret `NV-D201` (5) är *Mottaget* och ingen äger det.

| Anrop | Förväntat | Fick | | Test |
|---|---|---|---|---|
| Tekniker1: starta | 200 | 200 | ✅ | |
| Tekniker2: starta samma lager | 403 | 403 "Lagret ägs av tekniker1@…" | ✅ | `WorkQueueTests.MB7_en_kollegas_lager_ger_403_med_vem_som_ager_det_och_agaren_ar_oforandrad` |
| Kund och centrumchef: starta | 403 | 403 och 403 | ✅ | `WorkQueueTests.MB7_bara_tekniker_ser_kon_och_far_starta` |
| Kund: `GET /api/bearings/queue` | 403 | 403 | ✅ | samma |
| Efteråt | ägaren är tekniker1 | tekniker1 | ✅ | |

## Grundskydd

| | Anrop | Förväntat | Fick | | Test |
|---|---|---|---|---|---|
| G1 | `GET /api/orders` utan token | 401 | 401 | ✅ | `LoginTests.Skyddat_api_utan_token_svarar_401` |
| G2 | Token där rollen ändrats till *Centrumchef*, gamla signaturen | 401 | 401 | ✅ | |
| G3 | Token med `alg: none` | 401 | 401 | ✅ | |
| G4 | Centrumchefens riktiga token på översikten | 200 | 200 | ✅ | |
| G5 | `http://` i stället för `https://` | omdirigering | 301 | ✅ | |
| G6 | `GET /health` | bara status | `{"status":"ok"}` | ✅ | |
| G7 | CORS från `https://evil.example` | ingen `Access-Control-Allow-Origin` | 204 utan rubriken | ✅ | |
| G8 | CORS från frontendens adress | rubriken med frontendens adress | `https://returspar-web.onrender.com` | ✅ | |
| G9 | API:ts headers | `nosniff`, `X-Frame-Options` med flera (docs/06) | inga | ❌ F1 | |
| G10 | Frontendens headers | skydd mot inramning | HSTS och `nosniff`, men inte `X-Frame-Options` eller CSP | ⚠️ F2 | |
| G11a | Förnya med refresh token | nya tokens | nya tokens | ✅ | |
| G11b | Förnya igen med den gamla refresh token | 401 | 401 | ✅ | `RefreshTokenTests.Anvand_refresh_token_nekas_och_hela_kedjan_aterkallas` |
| G11c | Förnya med den nya token efter återanvändningen | 401, hela kedjan återkallad | 401 | ✅ | samma |
| G9 omkörning | API:ts headers | fyra headers, ingen `Kestrel` | `nosniff`, `DENY`, `no-referrer`, CSP, `x-render-origin-server: Render` | ✅ | `SecurityHeadersTests.Svaret_har_sakerhetsheaders` |
| G10 omkörning | Frontendens headers | skydd mot inramning | `x-frame-options: DENY`, `frame-ancestors 'none'` | ✅ | |

## Fynd och hur de lagades

| | Fynd | Allvar | Orsak | Fix | PR |
|---|---|---|---|---|---|
| F1 | API:t skickade inga säkerhetsheaders, fast docs/06 lovade det | Låg | Aldrig byggt | `SecurityHeadersSetup` sätter `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer` och CSP `default-src 'none'; frame-ancestors 'none'` på alla svar, även 429 och fel | [#85](https://github.com/Burra17/returspar/pull/85) |
| F2 | Frontenden kunde ramas in av en annan sida (clickjacking) | Låg | Renders standard sätter bara HSTS och `nosniff` | `headers` i `render.yaml`, samma i `nginx.conf` för compose | [#85](https://github.com/Burra17/returspar/pull/85) |
| F3 | `x-render-origin-server: Kestrel` avslöjade webbservern | Låg | Kestrels standard | `AddServerHeader = false`, och `server_tokens off` i nginx | [#85](https://github.com/Burra17/returspar/pull/85) |
| F4 | Taket för inloggningsförsök slog aldrig till. Alla bakom samma lastbalanserare delade dessutom tak, så en angripare kunde stänga ute andra | **Hög** | Taket räknades på den sista adressen i `X-Forwarded-For`. På Render är det en av Renders interna lastbalanserare, som byts mellan anropen. Det visade en tillfällig diagnoslogg ([#84](https://github.com/Burra17/returspar/pull/84)) | Adressen läses från `CF-Connecting-IP`, som Cloudflare sätter och inte låter klienten skicka. Saknas den delar anropen ett tak och en varning loggas. IPv6 räknas per /64-nät | [#85](https://github.com/Burra17/returspar/pull/85) |
| F5 | En merge som bara ändrade backend eller bara frontend driftsattes aldrig. Upptäcktes när diagnosloggen inte syntes på Render | Medel | GitHub hoppar över jobb längre ner i kedjan när ett jobb hoppats över, om villkoret saknar `!cancelled()` | `if: ${{ !cancelled() && needs.ci-ok.result == 'success' && … }}` på deploy-jobbet. Bekräftat när #85 driftsattes | [#85](https://github.com/Burra17/returspar/pull/85) |

Integrationstesterna för MB-6 var gröna hela tiden, eftersom de skickade en enda adress i `X-Forwarded-For`. De antog hur Renders proxy fungerar i stället för att efterlikna den. Nu är testerna byggda på rubrikerna som diagnosloggen visade, och anslutningen kommer från olika påhittade lastbalanserare.

## Vad som inte prövades

- **Att nå API:t förbi Cloudflare.** Skyddet mot förfalskning förutsätter att alla anrop går genom Cloudflare. Render ger ingen annan publik väg till tjänsten, men det är Renders löfte och inget vi kunnat pröva.
- **Överbelastning.** Bara taket för inloggning och förnyelse prövades, inte hur API:t klarar många anrop. Gratisnivån somnar efter en stunds tystnad och är inte byggd för det.
- **Beroenden och bilden.** Inga sårbarhetsskanningar av NuGet- eller npm-paket eller av Docker-bilden.
- **XSS i frontenden.** React escapar text, och ingen `dangerouslySetInnerHTML` finns, men inga skadliga indata prövades i webbläsaren.
- **Lösenordsåterställning och registrering**, som inte finns i appen.
