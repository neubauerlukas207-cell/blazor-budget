# Rozpočet (blazor-budget)

[![CI](https://github.com/neubauerlukas207-cell/blazor-budget/actions/workflows/ci.yml/badge.svg)](https://github.com/neubauerlukas207-cell/blazor-budget/actions/workflows/ci.yml)

Osobní rozpočet jako **Blazor WebAssembly** aplikace v .NET 8. Transakce, kategorie, měsíční limity s upozorněním na překročení, opakované platby, grafy kreslené vlastními SVG komponentami a import/export CSV. Běží celá v prohlížeči, data ukládá do `localStorage`.

**Živé demo: <https://neubauerlukas207-cell.github.io/blazor-budget/>** (při prvním spuštění se načtou ukázková data)

![Přehled měsíce: souhrn, upozornění na překročený rozpočet, prstencový graf výdajů a čerpání rozpočtů](docs/screenshot.png)

## Co umí

- **Transakce** – přidání, úprava, mazání, filtr podle typu a kategorie, hledání v poznámce, přepínání měsíců.
- **Měsíční rozpočty** – limit pro výdajovou kategorii; od 80 % čerpání upozornění, po překročení varování. Přehled navíc započítá opakované platby, které v měsíci ještě přijdou, a dopředu upozorní, že rozpočet přeteče.
- **Opakované platby** – týdně, měsíčně, ročně s intervalem a volitelným koncem. V den splatnosti se samy zapíšou jako transakce. Platba 31. připadne v únoru na 28. (29.) a v březnu zase na 31. Smazaná vygenerovaná transakce se znovu neobjeví.
- **Grafy** – prstencový graf výdajů podle kategorií a sloupcový graf příjmů a výdajů za 6 měsíců, obojí jako vlastní Razor komponenty generující SVG (žádná knihovna grafů).
- **CSV** – export pro český Excel (středník, `dd.MM.yyyy`, desetinná čárka, UTF-8 s BOM) a import s náhledem: chybné řádky se přeskočí s číslem řádku a důvodem, chybějící kategorie se založí.
- **Česká lokalizace** – `cs-CZ` formát měny (`1 234,50 Kč`), dat (`2. 12. 2026`) a názvů měsíců, nezávisle na jazyku prohlížeče.

## Architektura

```
 Budget.Core (class library, bez závislostí)        Budget.Web (Blazor WebAssembly)
 ┌─────────────────────────────────────────┐       ┌────────────────────────────────────────────┐
 │ Model: Category, Transaction,           │       │ Pages: Přehled, Transakce, Rozpočty,       │
 │        MonthlyBudget, RecurringPayment  │◄──────│        Opakované platby, Kategorie, Data   │
 │ BudgetBook     – operace + validace     │       │ Charts: DonutChart, BarChart (SVG)         │
 │ Recurrence     – termíny plateb         │       │         ChartGeometry – výpočet cest       │
 │ BudgetCalculator – čerpání, souhrny     │       │ BudgetState – sdílený stav, ukládání       │
 │ Csv/           – RFC 4180 + import      │       │ LocalStorageBudgetStorage ── JS interop ──►│ localStorage
 │ BudgetSerializer – JSON (source gen.)   │       │ Format – cs-CZ                             │
 └─────────────────────────────────────────┘       └────────────────────────────────────────────┘
```

- **Doména bez UI.** Veškerá logika je v `Budget.Core` a testuje se obyčejným xUnitem. Všechny změny jdou přes `BudgetBook`, která hlídá konzistenci: kladné částky, existující kategorie, typ transakce podle kategorie, unikátní názvy.
- **Termíny opakovaných plateb** se počítají vždy od začátku (`n`-tý termín = začátek + `n` intervalů s oříznutím dne na konec měsíce), ne přičítáním k minulému termínu. Jinak by platba z 31. ledna po únoru navždy sklouzla na 28.
- **Stav a ukládání.** `BudgetState` drží data a vybraný měsíc pro všechny stránky. Každá změna jde přes `UpdateAsync`: provede operaci, uloží JSON do `localStorage` a oznámí změnu. Když operace selže na validaci, data se vrátí do původního stavu, takže se nic neuloží napůl.
- **JSON přes source generator** (`JsonSerializerContext`) funguje i s trimováním ve WebAssembly. Poškozená nebo neznámá data aplikace nepoloží: načtou se ukázková data a ukáže se upozornění.
- **SVG a česká kultura.** Aplikace běží v `cs-CZ`, takže `12.5.ToString()` dá `12,5` – v atributu `d` by to rozbilo celý obrázek. Geometrie grafů proto formátuje čísla invariantně a test to ověřuje přímo pod českou kulturou.

### Nasazení na GitHub Pages

`tools/prepare-pages.sh` upraví publikovanou aplikaci pro běh v podadresáři:

1. `<base href="/">` → `<base href="/blazor-budget/">`, aby se načetl `_framework` a router znal kořen,
2. `404.html` jako kopie `index.html` – hluboký odkaz (`/blazor-budget/rozpocty`) vrátí aplikaci a router stránku najde,
3. `.nojekyll`, jinak by Jekyll zahodil složku `_framework`.

## Spuštění

Potřeba je .NET 8 SDK (verze v `global.json`). Workload `wasm-tools` není nutný.

```bash
dotnet run --project src/Budget.Web          # vývojový server, adresa se vypíše v konzoli
dotnet publish src/Budget.Web -c Release -o publish
```

## Testy

```bash
dotnet test                                   # 139 testů: 101 xUnit (doména) + 38 bUnit/xUnit (web)
dotnet format --verify-no-changes
```

- **Opakované platby** – konec měsíce (31. → 28./29. → 31.), přestupné roky, přechod přes konec roku, intervaly, týdenní a roční platby, konec platby, rychlé hledání ve vzdáleném intervalu porovnané s výčtem hrubou silou, idempotentní zápis transakcí a nevracení smazaných.
- **Rozpočty** – hranice stavů (79,99 % / 80 % / 100 % / 100,01 %), počítání jen výdajů daného měsíce, plánované platby a předpověď překročení, souhrny přes konec roku.
- **CSV** – oddělovač, konec řádku a zdvojené uvozovky uvnitř uvozovek, čísla řádků u víceřádkových polí, CRLF/CR/BOM, detekce oddělovače, neukončené uvozovky, 300 náhodných tabulek zapsaných a znovu přečtených beze změny, částky v různých zápisech (`1 234,50`, `1.234,50`, `1,234.50`, `−99,9`, `150,-`), chybné řádky s důvodem, export → import zpět.
- **bUnit** – grafy (počet výsečí, poměr výšek sloupců, popisky os), stavy čerpání rozpočtu, přehled se souhrnem a varováním, přidání/úprava/smazání transakce včetně uložení, filtr a hledání, nastavení limitu, import souboru přes `InputFile` s náhledem chyb, export přes JS interop, první spuštění s `localStorage` přes JS interop a poškozená data.

Testy hned našly dvě skutečné chyby: zápis CSV nedával do uvozovek pole začínající tabulátorem (při čtení by se ořízl) a částka `12abc` prošla jako 12. Že testy hlídají, jsem ověřil i schválně zanesenými chybami (`>=` místo `>` u překročení, zrušené oříznutí dne, formátování SVG podle kultury, nezapamatovaný poslední vygenerovaný termín) – vždy selhaly.

CI (GitHub Actions) spouští `dotnet format`, build, testy, publish a **smoke test v Chromiu** (`tools/browser/smoke.mjs`): načte publikovanou aplikaci pod `/blazor-budget/` z prohlížeče v angličtině, ověří české formátování, grafy, přidání transakce a její přežití po znovunačtení. Po pushi do `main` aplikaci nasadí na GitHub Pages a zkontroluje živé demo včetně hlubokého odkazu. Screenshot v README je ze stejného skriptu: `cd tools/browser && npm ci && npm run screenshot`.

## Omezení a další kroky

- Jedna měna (Kč) a jeden uživatel; data jsou jen v prohlížeči, bez synchronizace mezi zařízeními.
- Rozpočet má stejný limit pro každý měsíc – další krok by byly limity pro konkrétní měsíce a převod nevyčerpané částky.
- Velikost: první načtení stáhne runtime .NET (~10 MB, s kompresí GitHub Pages méně). AOT nebo trimming navíc by vyžadovaly workload `wasm-tools`.
- Import neřeší duplicity – opakovaný import stejného souboru transakce zdvojí.
