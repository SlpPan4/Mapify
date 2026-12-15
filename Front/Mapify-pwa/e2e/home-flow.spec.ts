import { test, expect } from './fixtures.js'

/**
 * beta-home-flow: two-request startup, map strat counts, collapsed map picker,
 * step-by-step mobile scrolling, More filters, compact navigation menu,
 * non-scrolling context restore, and the unchanged Library filter bar.
 */

const stratCard = (page: import('@playwright/test').Page, name: string) =>
  page.locator('a.strat-card', { hasText: name })

const mobileViewport = { width: 393, height: 852 }

// 1. Initial load fetches /api/reference + /api/strats/summary only, with no
// per-map /api/maps/{id} requests.
test('initial load uses /api/reference and /api/strats/summary without per-map requests', async ({
  page,
  api,
}) => {
  await page.goto('/')
  await expect(page.locator('.map-tile')).toHaveCount(5)
  await expect(page.locator('a.strat-card')).toHaveCount(5)

  expect(api.requests).toContain('GET /api/reference')
  expect(api.requests).toContain('GET /api/strats/summary')
  expect(api.requests.filter((r) => /^GET \/api\/maps\/\d+/.test(r))).toHaveLength(0)
  expect(api.requests.filter((r) => r.startsWith('GET '))).toHaveLength(2)
})

// 2 & 3. Map tiles show singular/plural strat counts and non-empty maps sort
// alphabetically ahead of empty maps.
test('map tiles show strat counts and order maps with strategies first', async ({ page }) => {
  await page.goto('/')
  await expect(page.locator('.map-tile')).toHaveCount(5)

  await expect(page.locator('.map-tile-name')).toHaveText([
    'Clubhouse',
    'Coastline',
    'Consulate',
    'Oregon',
    'Border',
  ])
  await expect(page.locator('.map-tile', { hasText: 'Oregon' })).toContainText('2 strategies')
  await expect(page.locator('.map-tile', { hasText: 'Coastline' })).toContainText('1 strategy')
  await expect(page.locator('.map-tile', { hasText: 'Consulate' })).toContainText('1 strategy')
  await expect(page.locator('.map-tile', { hasText: 'Clubhouse' })).toContainText('1 strategy')
  await expect(page.locator('.map-tile', { hasText: 'Border' })).toContainText('0 strategies')
})

// While summaries are still loading, tiles must not flash "0 strategies".
test('map tiles do not show false zero counts while summaries are loading', async ({ page }) => {
  let releaseSummary: (() => void) | undefined
  const summaryGate = new Promise<void>((resolve) => {
    releaseSummary = resolve
  })
  await page.context().route('**/api/strats/summary', async (route) => {
    await summaryGate
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ status: 200, data: [], message: null, error: null }),
    })
  })

  await page.goto('/')
  await expect(page.locator('.map-tile')).toHaveCount(5)
  await expect(page.locator('.map-tile-count')).toHaveCount(0)

  releaseSummary?.()
  await expect(page.locator('.map-tile', { hasText: 'Border' })).toContainText('0 strategies')
})

// 4 & 5. Picking a map on a phone collapses the grid, brings "Pick your side"
// into view, and "Change map" expands the grid again.
test.describe('mobile map picker', () => {
  test.use({ viewport: mobileViewport })

  test('selecting a map collapses the grid and reveals the side step', async ({ page }) => {
    await page.goto('/')
    await expect(page.locator('.map-tile')).toHaveCount(5)

    await page.locator('.map-tile', { hasText: 'Oregon' }).click()

    await expect(page.locator('.map-grid')).toHaveCount(0)
    await expect(page.locator('.map-selected-name')).toHaveText('Oregon')
    await expect(page.locator('.map-selected-count')).toHaveText('2 strategies')
    await expect(
      page.getByRole('heading', { name: /Pick your side/ }),
    ).toBeInViewport()

    await page.getByRole('button', { name: 'Change map' }).click()
    await expect(page.locator('.map-selected')).toHaveCount(0)
    await expect(page.locator('.map-tile')).toHaveCount(5)

    await page.locator('.map-tile', { hasText: 'Clubhouse' }).click()
    await expect(page.locator('.map-selected-name')).toHaveText('Clubhouse')
    await expect(page.locator('.map-selected-count')).toHaveText('1 strategy')
  })

  // 6. Picking a side on mobile narrows the results and scrolls them into view.
  test('picking a side on mobile filters results and scrolls to them', async ({ page }) => {
    await page.goto('/')
    await expect(page.locator('.map-tile')).toHaveCount(5)

    await page.locator('.map-tile', { hasText: 'Oregon' }).click()
    await page.getByRole('button', { name: 'Attack', exact: true }).click()

    await expect(stratCard(page, 'Dorms default')).toBeVisible()
    await expect(stratCard(page, 'Basement anchor setup')).toHaveCount(0)
    await expect(stratCard(page, 'Cool Ash Rush')).toHaveCount(0)
    await expect(page.locator('a.strat-card')).toHaveCount(1)
    await expect(stratCard(page, 'Dorms default')).toBeInViewport()
  })

  // 8. Restoring a remembered map/side collapses the grid without auto-scrolling.
  test('restoring remembered context does not scroll the page unexpectedly', async ({ page }) => {
    await page.addInitScript(() => {
      localStorage.setItem('mapify.context', JSON.stringify({ mapId: 1, side: 'Attack' }))
    })
    await page.goto('/')
    await expect(page.locator('.map-selected-name')).toHaveText('Oregon')
    await expect(stratCard(page, 'Dorms default')).toBeVisible()
    expect(await page.evaluate(() => window.scrollY)).toBe(0)
  })

  // 8. Restoring filters from a shared query URL also stays at the top.
  test('restoring query params does not scroll the page unexpectedly', async ({ page }) => {
    await page.goto('/?map=1&side=Attack')
    await expect(page.locator('.map-selected-name')).toHaveText('Oregon')
    await expect(stratCard(page, 'Dorms default')).toBeVisible()
    expect(await page.evaluate(() => window.scrollY)).toBe(0)
  })

  // With reduced motion enabled, picking a map still jumps straight to the side step.
  test('prefers-reduced-motion still brings the side step into view', async ({ page }) => {
    await page.emulateMedia({ reducedMotion: 'reduce' })
    await page.goto('/')
    await expect(page.locator('.map-tile')).toHaveCount(5)

    await page.locator('.map-tile', { hasText: 'Oregon' }).click()
    await expect(page.locator('.map-selected-name')).toHaveText('Oregon')
    await expect(page.getByRole('heading', { name: /Pick your side/ })).toBeInViewport()
  })

  // Mobile header stays a single compact row.
  test('main navigation stays on a single compact row on a phone', async ({ page }) => {
    await page.goto('/')
    const box = await page.locator('.app-header-inner').boundingBox()
    expect(box).not.toBeNull()
    expect(box!.height).toBeLessThanOrEqual(56)
  })
})

// 7. Shared query URLs restore the full filter state without losing shareability.
test('shared query links restore map, side and optional filters', async ({ page }) => {
  await page.goto('/?map=1&side=Defense&site=104&operator=5')
  await expect(page.locator('.map-selected-name')).toHaveText('Oregon')
  await expect(page.getByRole('button', { name: 'Defense', exact: true })).toHaveClass(
    /active-defense/,
  )
  await expect(stratCard(page, 'Basement anchor setup')).toBeVisible()
  await expect(page.locator('a.strat-card')).toHaveCount(1)

  await page.getByRole('button', { name: 'More filters' }).click()
  await expect(page.getByLabel('Bombsite')).toHaveValue('104')
  await expect(page.getByLabel('Operator')).toHaveValue('5')
  await expect(page).toHaveURL(/[?&]map=1/)
})

// 9. "More filters" is collapsed by default on Home and exposes every filter.
test('More filters expands to reveal bombsite, category, operator and search', async ({ page }) => {
  await page.goto('/')
  await expect(page.locator('.map-tile')).toHaveCount(5)

  const toggle = page.getByRole('button', { name: 'More filters' })
  await expect(toggle).toHaveAttribute('aria-expanded', 'false')
  await expect(page.getByLabel('Bombsite')).toHaveCount(0)
  await expect(page.getByLabel('Category')).toHaveCount(0)
  await expect(page.getByLabel('Operator')).toHaveCount(0)
  await expect(page.getByLabel('Search by name')).toHaveCount(0)

  await toggle.click()
  await expect(toggle).toHaveAttribute('aria-expanded', 'true')
  await expect(page.getByLabel('Bombsite')).toBeDisabled()
  await expect(page.getByLabel('Category')).toBeVisible()
  await expect(page.getByLabel('Operator')).toBeVisible()
  await expect(page.getByLabel('Search by name')).toBeVisible()

  await page.locator('.map-tile', { hasText: 'Oregon' }).click()
  await expect(page.getByLabel('Bombsite')).toBeEnabled()
  await page
    .getByLabel('Bombsite')
    .selectOption({ label: 'B Laundry Room / B Supply Room' })
  await page.getByLabel('Category').selectOption({ label: 'Anchoring' })
  await page.getByLabel('Operator').selectOption({ label: 'Doc' })
  await page.getByLabel('Search by name').fill('basement')

  await expect(stratCard(page, 'Basement anchor setup')).toBeVisible()
  await expect(page.locator('a.strat-card')).toHaveCount(1)
  await expect(page).toHaveURL(/[?&]category=4/)
  await expect(page).toHaveURL(/[?&]operator=5/)
  await expect(page).toHaveURL(/[?&]q=basement/)
})

// 10. Constructor is out of the main nav, reachable in the menu, and /constructor
// still opens directly.
test('Constructor is hidden from the main nav but /constructor works directly and via menu', async ({
  page,
}) => {
  await page.goto('/')
  await expect(page.locator('.nav > a.nav-link')).toHaveText(['Home', 'Library', 'Submit'])
  await expect(page.locator('.nav > a.nav-link', { hasText: 'Constructor' })).toHaveCount(0)

  await page.getByRole('button', { name: 'Menu' }).click()
  await page.getByRole('link', { name: 'Constructor' }).click()
  await expect(page).toHaveURL(/\/constructor$/)
  await expect(page.locator('h1.page-title')).toHaveText('Strategy constructor')
  await expect(page.locator('.map-tile')).toHaveCount(5)

  await page.goto('/constructor')
  await expect(page.locator('h1.page-title')).toHaveText('Strategy constructor')
  await expect(page.locator('.wizard-step.current')).toHaveText('1. Map')
})

// 11. Offline stays accessible through a keyboard-operable compact menu.
test('compact menu is keyboard accessible and opens Offline', async ({ page }) => {
  await page.goto('/')
  const menuButton = page.getByRole('button', { name: 'Menu' })
  await expect(menuButton).toHaveAttribute('aria-expanded', 'false')

  await menuButton.focus()
  await page.keyboard.press('Enter')
  await expect(menuButton).toHaveAttribute('aria-expanded', 'true')
  await expect(page.getByRole('link', { name: 'Offline' })).toBeVisible()

  await page.keyboard.press('Escape')
  await expect(menuButton).toHaveAttribute('aria-expanded', 'false')
  await expect(page.getByRole('link', { name: 'Offline' })).toHaveCount(0)

  await menuButton.click()
  await page.getByRole('link', { name: 'Offline' }).click()
  await expect(page).toHaveURL(/\/offline$/)
  await expect(page.locator('h1.page-title')).toHaveText('Saved on this device')
})

// 12. Library keeps every filter visible without a "More filters" toggle.
test('Library keeps the full filter bar visible and functional', async ({ page }) => {
  await page.goto('/strats')
  await expect(page.locator('h1.page-title')).toHaveText('Strategy library')
  await expect(page.getByRole('button', { name: 'More filters' })).toHaveCount(0)

  await expect(page.getByLabel('Side')).toBeVisible()
  await expect(page.getByLabel('Map')).toBeVisible()
  await expect(page.getByLabel('Bombsite')).toBeVisible()
  await expect(page.getByLabel('Category')).toBeVisible()
  await expect(page.getByLabel('Operator')).toBeVisible()
  await expect(page.getByLabel('Search by name')).toBeVisible()

  await page.getByLabel('Map').selectOption({ label: 'Oregon' })
  await expect(page.locator('section.library-group')).toHaveCount(1)
  await expect(page.locator('a.strat-card')).toHaveCount(2)

  await page.getByLabel('Bombsite').selectOption({ label: '2F Main Dorms Hall / 2F Kids Dormitory' })
  await expect(stratCard(page, 'Dorms default')).toBeVisible()
  await expect(page.locator('a.strat-card')).toHaveCount(1)
})
