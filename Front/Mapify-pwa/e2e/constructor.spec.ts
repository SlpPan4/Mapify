import { test, expect } from './fixtures.js'
import type { Page } from '@playwright/test'

async function openCoastlineConstructor(page: Page, side: 'Attack' | 'Defense' = 'Attack') {
  await page.goto('/constructor')
  await page.locator('.map-tile', { hasText: 'Coastline' }).click()
  await page.locator('.map-tile', { hasText: '2F Hookah Lounge' }).click()
  await page.getByRole('button', { name: side, exact: true }).click()
  await expect(page.locator('.shared-sketch')).toBeVisible()
}

test('the wizard requires an official map, bombsite, and explicit side', async ({ page }) => {
  await page.goto('/constructor')
  await expect(page.locator('.map-tile')).toHaveCount(5)
  await expect(page.locator('.shared-sketch')).toHaveCount(0)

  await page.locator('.map-tile', { hasText: 'Coastline' }).click()
  await expect(page.locator('.wizard-step.current')).toHaveText('2. Bombsite')
  await page.locator('.map-tile', { hasText: '2F Hookah Lounge' }).click()
  await expect(page.locator('.shared-sketch')).toHaveCount(0)
  await page.getByRole('button', { name: 'Attack', exact: true }).click()
  await expect(page.locator('.shared-sketch')).toBeVisible()
})

test('layout and operator artwork come from reference asset URLs', async ({ page }) => {
  await openCoastlineConstructor(page)
  await expect(page.locator('.shared-sketch-layout')).toHaveAttribute('src', '/api/assets/1005/content')
  await expect(page.locator('.palette [title="Ash"] img')).toHaveAttribute('src', '/api/assets/201/content')
  await expect(page.locator('img[src^="/maps/"]')).toHaveCount(0)
})

test('a missing layout blocks drawing but keeps sketch-less submission available', async ({ page }) => {
  await page.goto('/constructor')
  await page.locator('.map-tile', { hasText: 'Consulate' }).click()
  await page.locator('.map-tile', { hasText: '2F Meeting Room' }).click()
  await page.getByRole('button', { name: 'Defense', exact: true }).click()

  await expect(page.getByTestId('missing-layout')).toContainText('Layout for this map is not available yet')
  await expect(page.locator('.shared-sketch')).toHaveCount(0)
  await page.getByRole('button', { name: 'Continue to submission' }).click()
  await expect(page.locator('#sub-side')).toHaveValue('Defense')
  await expect(page.locator('.submission-preview')).toContainText('No sketch will be submitted')
})

test('missing operator artwork places initials with friendly, enemy, and neutral roles', async ({ page, api }) => {
  await openCoastlineConstructor(page, 'Defense')
  const doc = page.getByRole('button', { name: 'Place Doc' })
  await expect(doc).toContainText('D')
  await expect(doc).toBeEnabled()
  await doc.click()
  const canvas = page.locator('.shared-sketch')

  await canvas.click({ position: { x: 100, y: 80 } })
  await page.getByRole('button', { name: 'enemy', exact: true }).click()
  await canvas.click({ position: { x: 160, y: 100 } })
  await page.getByRole('button', { name: 'neutral', exact: true }).click()
  await canvas.click({ position: { x: 220, y: 120 } })

  const operators = page.locator('[data-element-type="operator"]')
  await expect(operators).toHaveCount(3)
  for (const [index, role] of ['friendly', 'enemy', 'neutral'].entries()) {
    const operator = operators.nth(index)
    await expect(operator).toHaveClass(new RegExp(`role-${role}`))
    await expect(operator).toHaveAttribute('aria-label', 'Doc')
    await expect(operator).toContainText('D')
    await expect(operator.locator('img')).toHaveCount(0)
  }

  await page.getByRole('button', { name: 'Continue to submission' }).click()
  await page.locator('#sub-name').fill('Placeholder roles')
  await page.locator('#sub-video').fill('https://www.youtube.com/watch?v=dQw4w9WgXx4')
  await page.getByRole('button', { name: 'Submit strategy for review' }).click()
  const submitted = api.strats[0]!
  expect(submitted.side).toBe('Defense')
  expect(submitted.operatorIds).toEqual([])
  const sketch = submitted.sketch as { elements: Array<{ role?: string; assetId?: number | null }> }
  expect(sketch.elements.map((element) => [element.role, element.assetId])).toEqual([
    ['friendly', null],
    ['enemy', null],
    ['neutral', null],
  ])
})

test('the palette supports either-side sketch operators independently of the strategy side', async ({ page }) => {
  await openCoastlineConstructor(page, 'Attack')
  await expect(page.getByRole('button', { name: 'Place Ash' })).toBeEnabled()
  await expect(page.getByRole('button', { name: 'Place Lesion' })).toBeEnabled()

  await page.getByRole('button', { name: 'enemy', exact: true }).click()
  await page.getByRole('button', { name: 'Place Lesion' }).click()
  await page.locator('.shared-sketch').click({ position: { x: 150, y: 100 } })
  await expect(page.locator('[data-element-type="operator"].role-enemy')).toHaveAttribute('aria-label', 'Lesion')
})

test('operators and notes have stable IDs and can be removed individually', async ({ page }) => {
  await openCoastlineConstructor(page)
  await page.getByRole('button', { name: 'Place Ash' }).click()
  await page.locator('.shared-sketch').click({ position: { x: 100, y: 80 } })
  const firstElement = page.locator('[data-element-type="operator"]')
  await expect(firstElement).toHaveAttribute('data-element-id', /.+/)
  const firstId = await firstElement.getAttribute('data-element-id')

  await page.getByRole('button', { name: '+ Note' }).click()
  await page.locator('.shared-sketch').click({ position: { x: 180, y: 120 } })
  await page.locator('#note-text').fill('rush through balcony')
  await page.getByRole('button', { name: 'Place note' }).click()
  const note = page.locator('[data-element-type="note"]')
  await expect(note).toHaveAttribute('data-element-id', /.+/)
  await expect(note).not.toHaveAttribute('data-element-id', firstId!)
  await expect(page.locator('[data-element-type="operator"]')).toHaveAttribute('data-element-id', firstId!)

  await page.locator('[data-element-type="operator"]').click()
  await expect(page.locator('[data-element-type="operator"]')).toHaveCount(1)
  await page.getByRole('button', { name: 'Delete selected element' }).click()
  await expect(page.locator('[data-element-type="operator"]')).toHaveCount(0)
  await expect(page.locator('[data-element-type="note"]')).toContainText('rush through balcony')
  await page.locator('[data-element-type="note"]').click()
  await page.getByRole('button', { name: 'Delete selected element' }).click()
  await expect(page.locator('[data-element-type="note"]')).toHaveCount(0)
})

for (const viewport of [{ width: 1100, height: 900 }, { width: 390, height: 844 }]) {
  test(`pointer placement uses source pixels at ${viewport.width}px`, async ({ page }) => {
    await page.setViewportSize(viewport)
    await openCoastlineConstructor(page)
    const canvas = page.locator('.shared-sketch')
    const rect = await canvas.boundingBox()
    const imageRect = await canvas.locator('.shared-sketch-layout').boundingBox()
    expect(rect).not.toBeNull()
    expect(imageRect).not.toBeNull()
    await page.getByRole('button', { name: 'Place Ash' }).click()
    const pointerX = Math.round(imageRect!.x + imageRect!.width / 4)
    const pointerY = Math.round(imageRect!.y + imageRect!.height / 3)
    await page.mouse.click(pointerX, pointerY)

    const operator = page.locator('[data-element-type="operator"]')
    await expect(operator).toHaveAttribute('data-x', String((pointerX - imageRect!.x) * 1280 / imageRect!.width))
    await expect(operator).toHaveAttribute('data-y', String((pointerY - imageRect!.y) * 840 / imageRect!.height))
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)
    expect(overflow).toBe(false)
  })
}

for (const viewport of [{ width: 1100, height: 900 }, { width: 390, height: 844 }]) {
  test(`zoom preserves dragging and operator scale at ${viewport.width}px without page overflow`, async ({ page }) => {
    await page.setViewportSize(viewport)
    await openCoastlineConstructor(page)
    await page.getByRole('button', { name: 'Place Ash' }).click()
    const canvas = page.locator('.shared-sketch')
    await canvas.click({ position: { x: 100, y: 80 } })
    const operator = page.locator('[data-element-type="operator"]')
    const elementId = await operator.getAttribute('data-element-id')
    const initialWidth = (await canvas.locator('.shared-sketch-layout').boundingBox())!.width

    await page.getByRole('button', { name: 'Zoom in', exact: true }).click()
    await page.getByRole('button', { name: 'Zoom in', exact: true }).click()
    await expect(canvas).toHaveAttribute('data-zoom', '1.5')
    const imageRect = await canvas.locator('.shared-sketch-layout').boundingBox()
    expect(Math.abs(imageRect!.width - initialWidth * 1.5)).toBeLessThanOrEqual(2)

    const initialX = Number(await operator.getAttribute('data-x'))
    const elementRect = await operator.boundingBox()
    await page.mouse.move(elementRect!.x + elementRect!.width / 2, elementRect!.y + elementRect!.height / 2)
    await page.mouse.down()
    await page.mouse.move(elementRect!.x + elementRect!.width / 2 + 60, elementRect!.y + elementRect!.height / 2 + 30, { steps: 5 })
    await page.mouse.up()
    const movedX = Number(await operator.getAttribute('data-x'))
    expect(movedX - initialX).toBeCloseTo(60 * 1280 / imageRect!.width, 0)

    await page.getByLabel('Selected operator size').evaluate((input: HTMLInputElement) => {
      input.value = '1.8'
      input.dispatchEvent(new Event('input', { bubbles: true }))
    })
    await expect(operator).toHaveAttribute('style', /scale\(1\.8\)/)
    const saved = await page.evaluate(() => JSON.parse(localStorage.getItem('mapify.draft') || '{}'))
    expect(saved.sketch.elements[0]).toMatchObject({ id: elementId, scale: 1.8 })

    await page.getByRole('button', { name: 'Reset map zoom', exact: true }).click()
    await expect(canvas).toHaveAttribute('data-zoom', '1')
    await expect(operator).toHaveAttribute('data-element-id', elementId!)
    expect(await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)).toBe(false)
  })
}

test('mouse-wheel zoom keeps an arbitrary source pixel under the pointer', async ({ page }) => {
  await page.setViewportSize({ width: 1100, height: 900 })
  await openCoastlineConstructor(page)
  const canvas = page.locator('.shared-sketch')
  const image = canvas.locator('.shared-sketch-layout')
  const viewport = page.locator('.shared-sketch-viewport')
  const initialRect = await image.boundingBox()
  const pointerX = initialRect!.x + initialRect!.width * 0.72
  const pointerY = initialRect!.y + initialRect!.height * 0.38
  const sourceX = (pointerX - initialRect!.x) * 1280 / initialRect!.width
  const sourceY = (pointerY - initialRect!.y) * 840 / initialRect!.height

  await page.mouse.move(pointerX, pointerY)
  await page.mouse.wheel(0, -240)
  await expect(canvas).toHaveAttribute('data-zoom', '1.25')
  await expect.poll(() => viewport.evaluate((element) => element.scrollLeft)).toBeGreaterThan(0)

  const zoomedRect = await image.boundingBox()
  const projectedX = zoomedRect!.x + sourceX * zoomedRect!.width / 1280
  const projectedY = zoomedRect!.y + sourceY * zoomedRect!.height / 840
  expect(Math.abs(projectedX - pointerX)).toBeLessThanOrEqual(2)
  expect(Math.abs(projectedY - pointerY)).toBeLessThanOrEqual(2)

  await page.mouse.wheel(0, 240)
  await expect(canvas).toHaveAttribute('data-zoom', '1')
  await expect.poll(() => viewport.evaluate((element) => element.scrollLeft)).toBe(0)
})

test('left-drag pans a zoomed background while a stationary click still places elements', async ({ page }) => {
  await openCoastlineConstructor(page)
  await page.getByRole('button', { name: 'Place Ash' }).click()
  await page.getByRole('button', { name: 'Zoom in', exact: true }).click()
  const canvas = page.locator('.shared-sketch')
  const viewport = page.locator('.shared-sketch-viewport')
  await expect(canvas).toHaveAttribute('data-zoom', '1.25')
  await expect(canvas).toHaveClass(/pannable/)

  await viewport.click({ position: { x: 80, y: 70 } })
  await expect(page.locator('[data-element-type="operator"]')).toHaveCount(1)

  const initialScrollLeft = await viewport.evaluate((element) => element.scrollLeft)
  const initialScrollTop = await viewport.evaluate((element) => element.scrollTop)
  await viewport.scrollIntoViewIfNeeded()
  const rect = await viewport.boundingBox()
  const startX = rect!.x + rect!.width * 0.75
  const startY = rect!.y + rect!.height * 0.65
  await page.mouse.move(startX, startY)
  await page.mouse.down()
  await page.mouse.move(startX - 90, startY - 60, { steps: 6 })
  await expect(canvas).toHaveClass(/panning/)
  await page.mouse.up()

  await expect(canvas).not.toHaveClass(/panning/)
  expect(await viewport.evaluate((element) => element.scrollLeft)).toBeGreaterThan(initialScrollLeft)
  expect(await viewport.evaluate((element) => element.scrollTop)).toBeGreaterThan(initialScrollTop)
  await expect(page.locator('[data-element-type="operator"]')).toHaveCount(1)

  await viewport.click({ position: { x: 50, y: 50 } })
  await expect(page.locator('[data-element-type="operator"]')).toHaveCount(2)
})

test('legacy percentage drafts are discarded without crashing', async ({ page }) => {
  await page.addInitScript(() => {
    localStorage.setItem('mapify.draft', JSON.stringify({
      mapId: 5,
      bombsiteId: 501,
      side: 'Attack',
      sketch: { operators: [{ operatorId: 1, x: 50, y: 50 }], notes: [] },
    }))
  })
  await page.goto('/constructor')
  await page.getByRole('button', { name: 'Attack', exact: true }).click()
  await expect(page.locator('.shared-sketch')).toBeVisible()
  await expect(page.locator('[data-element-type]')).toHaveCount(0)
  const restored = await page.evaluate(() => JSON.parse(localStorage.getItem('mapify.draft') || '{}'))
  expect(restored.sketch).toBeNull()
})
