// Smoke test publikované Blazor aplikace v Chromiu: načte se WebAssembly, vykreslí přehled
// s českým formátováním a jde přejít na další stránku. Volitelně uloží screenshot.
//   node smoke.mjs <url> [screenshot.png]
import { chromium } from 'playwright'

const [url, screenshot] = process.argv.slice(2)
if (!url) {
  console.error('použití: node smoke.mjs <url> [screenshot.png]')
  process.exit(2)
}

const browser = await chromium.launch()
// prohlížeč v angličtině – aplikace musí formátovat česky sama
const page = await browser.newPage({ viewport: { width: 1280, height: 860 }, locale: 'en-US' })
const errors = []
page.on('console', (msg) => msg.type() === 'error' && errors.push(msg.text()))
page.on('pageerror', (err) => errors.push(err.message))

const check = (condition, message) => {
  if (!condition) throw new Error(message)
}

try {
  await page.goto(url)
  await page.getByRole('heading', { name: 'Přehled', exact: true }).waitFor({ timeout: 60_000 })

  // cs-CZ: mezera jako oddělovač tisíců (nezlomitelná), desetinná čárka, „Kč“ za částkou
  const income = (await page.textContent('[data-testid=income]')).trim().replace(/[\u00a0\u202f]/g, ' ')
  check(/^\d{1,3}( \d{3})*,\d{2} Kč$/.test(income), `příjmy nejsou ve formátu cs-CZ: "${income}"`)
  check((await page.locator('path.segment').count()) > 0, 'prstencový graf nemá žádnou výseč')
  check((await page.locator('rect.bar').count()) === 12, 'sloupcový graf nemá 12 sloupců')

  await page.getByRole('link', { name: 'Transakce' }).click()
  await page.getByRole('heading', { name: 'Transakce', exact: true }).waitFor()
  check((await page.locator('table.transactions tbody tr').count()) > 0, 'tabulka transakcí je prázdná')

  // data přežijí znovunačtení (localStorage)
  await page.fill('#tx-amount', '123,45')
  await page.fill('#tx-note', 'Smoke test')
  await page.getByRole('button', { name: 'Přidat' }).click()
  await page.getByText('Smoke test').waitFor()
  await page.goto(url)
  await page.getByRole('link', { name: 'Transakce' }).click()
  await page.getByText('Smoke test').waitFor({ timeout: 60_000 })

  if (screenshot) {
    // čistá ukázková data a minulý měsíc, který je celý vyplněný
    await page.evaluate(() => localStorage.clear())
    await page.goto(url)
    await page.getByRole('heading', { name: 'Přehled', exact: true }).waitFor({ timeout: 60_000 })
    await page.getByRole('button', { name: 'Předchozí měsíc' }).click()
    await page.waitForTimeout(500)
    await page.screenshot({ path: screenshot })
    console.log(`screenshot: ${screenshot}`)
  }

  check(errors.length === 0, `chyby v konzoli: ${errors.join(' | ')}`)
  console.log(`OK: ${url}`)
} catch (err) {
  console.error(`SELHALO: ${err.message}`)
  process.exitCode = 1
} finally {
  await browser.close()
}
