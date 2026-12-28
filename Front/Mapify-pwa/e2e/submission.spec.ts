import { test, expect } from './fixtures.js'
import type { Page } from '@playwright/test'

const stratForm = (page: Page) =>
  page.locator('section.card').filter({ has: page.locator('#sub-name') })
const categoryForm = (page: Page) =>
  page.locator('section.card').filter({ has: page.locator('#cat-name') })

async function openSubmit(page: Page) {
  await page.goto('/submit')
  await expect(page.locator('#sub-map option')).toHaveCount(6)
}

async function fillValidStrategy(page: Page) {
  await page.locator('#sub-name').fill('Nokk silent push')
  await page.locator('#sub-map').selectOption({ label: 'Oregon' })
  await page.locator('#sub-bombsite').selectOption({ label: 'B Laundry Room / B Supply Room' })
  await page.locator('#sub-video').fill('https://www.youtube.com/watch?v=dQw4w9WgXx4')
  await page.locator('#sub-side').selectOption('Attack')
}

test('the submission page opens the constructor on mobile without horizontal overflow', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 })
  await openSubmit(page)
  await page.getByRole('link', { name: 'Open strategy constructor' }).click()
  await expect(page).toHaveURL(/\/constructor$/)
  await expect(page.locator('h1.page-title')).toHaveText('Strategy constructor')
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)
  expect(overflow).toBe(false)
})

test('a sketch-less submission sends explicit side and a null sketch', async ({ page, api }) => {
  await openSubmit(page)
  await fillValidStrategy(page)
  await page.getByRole('button', { name: 'Submit strategy for review' }).click()

  await expect(stratForm(page).locator('.form-success')).toContainText('submitted for review')
  expect(api.strats).toHaveLength(1)
  expect(api.strats[0]).toMatchObject({
    name: 'Nokk silent push',
    mapId: 1,
    bombsiteId: 104,
    side: 'Attack',
    sketch: null,
  })
  await expect(page.locator('#sub-name')).toHaveValue('')
  const stored = await page.evaluate(() => JSON.parse(localStorage.getItem('mapify.draft') || '{}'))
  expect(stored.name).toBe('')
  expect(stored.sketch).toBeNull()
})

test('a submission without a bombsite is blocked by native validation', async ({ page, api }) => {
  await openSubmit(page)
  await page.locator('#sub-name').fill('No site strat')
  await page.locator('#sub-map').selectOption({ label: 'Oregon' })
  await page.locator('#sub-video').fill('https://www.youtube.com/watch?v=dQw4w9WgXx4')
  await page.locator('#sub-side').selectOption('Attack')
  await page.getByRole('button', { name: 'Submit strategy for review' }).click()
  await expect(page.locator('#sub-bombsite')).toHaveJSProperty('validationMessage', 'Please select an item in the list.')
  expect(api.strats).toHaveLength(0)
})

test('a missing side has understandable validation', async ({ page, api }) => {
  await openSubmit(page)
  await fillValidStrategy(page)
  await page.locator('#sub-side').selectOption('')
  await page.getByRole('button', { name: 'Submit strategy for review' }).click()
  await expect(page.locator('#sub-side')).toHaveJSProperty('validationMessage', 'Please select an item in the list.')
  expect(api.strats).toHaveLength(0)
})

test('a description-only submission sends a null video URL', async ({ page, api }) => {
  await openSubmit(page)
  await fillValidStrategy(page)
  await page.locator('#sub-video').fill('')
  await page.locator('#sub-description').fill('Written plan without a video')
  await page.getByRole('button', { name: 'Submit strategy for review' }).click()

  await expect(stratForm(page).locator('.form-success')).toContainText('submitted for review')
  expect(api.strats).toHaveLength(1)
  expect(api.strats[0]).toMatchObject({
    videoUrl: null,
    description: 'Written plan without a video',
  })
})

test('a malformed video URL is rejected with browser validation', async ({ page, api }) => {
  await openSubmit(page)
  await fillValidStrategy(page)
  await page.locator('#sub-video').fill('youtube.com/watch?v=missing-scheme')
  await page.getByRole('button', { name: 'Submit strategy for review' }).click()
  const valid = await page.locator('#sub-video').evaluate((input: HTMLInputElement) => input.validity.typeMismatch)
  expect(valid).toBe(true)
  expect(api.strats).toHaveLength(0)
})

test('the preview and payload keep sketch operators separate from filter relations', async ({ page, api }) => {
  await page.goto('/constructor')
  await page.locator('.map-tile', { hasText: 'Coastline' }).click()
  await page.locator('.map-tile', { hasText: '2F Hookah Lounge' }).click()
  await page.getByRole('button', { name: 'Attack', exact: true }).click()
  await page.getByRole('button', { name: 'Place Ash' }).click()
  await page.locator('.shared-sketch').click({ position: { x: 100, y: 80 } })
  await page.getByRole('button', { name: 'enemy', exact: true }).click()
  await page.getByRole('button', { name: 'Place Lesion' }).click()
  await page.locator('.shared-sketch').click({ position: { x: 180, y: 120 } })
  await page.getByRole('button', { name: '+ Note' }).click()
  await page.locator('.shared-sketch').click({ position: { x: 220, y: 140 } })
  await page.locator('#note-text').fill('hold balcony')
  await page.getByRole('button', { name: 'Place note' }).click()
  await page.getByRole('button', { name: 'Continue to submission' }).click()

  await page.locator('#sub-name').fill('Two-sided visual setup')
  await page.locator('#sub-video').fill('https://www.youtube.com/watch?v=dQw4w9WgXx4')
  await page.getByRole('button', { name: 'Rush (Attack)' }).click()
  await page.getByRole('button', { name: 'Ash (Attack)' }).click()
  await expect(page.locator('.submission-preview')).toContainText('Rush')
  await expect(page.locator('.preview-filters')).toContainText('Ash')
  await expect(page.locator('.preview-filters')).not.toContainText('Lesion')
  await expect(page.locator('.submission-preview [aria-label="Lesion"]')).toBeVisible()

  await page.getByRole('button', { name: 'Submit strategy for review' }).click()
  await expect(stratForm(page).locator('.form-success')).toBeVisible()
  const payload = api.strats[0]!
  expect(payload.side).toBe('Attack')
  expect(payload.operatorIds).toEqual([1])
  expect(payload.categoryIds).toEqual([1])
  expect(typeof payload.sketch).toBe('object')
  const sketch = payload.sketch as { schemaVersion: number; layoutId: number; elements: Array<{ type: string; operatorId?: number; role?: string }> }
  expect(sketch.schemaVersion).toBe(1)
  expect(sketch.layoutId).toBe(105)
  expect(sketch.elements).toHaveLength(3)
  expect(sketch.elements.filter((element) => element.type === 'operator').map((element) => element.operatorId)).toEqual([1, 6])
  expect(sketch.elements.find((element) => element.operatorId === 6)?.role).toBe('enemy')
})

test('backend validation errors are shown and the accepted-only draft reset is preserved', async ({ page }) => {
  await openSubmit(page)
  await fillValidStrategy(page)
  await page.context().route('**/api/submissions/strats', async (route) => {
    await route.fulfill({
      status: 400,
      contentType: 'application/json',
      body: JSON.stringify({ status: 400, data: null, message: null, error: 'Sketch layoutId must reference a layout belonging to the strategy map' }),
    })
  })
  await page.getByRole('button', { name: 'Submit strategy for review' }).click()
  await expect(stratForm(page).locator('.form-error')).toContainText('Sketch layoutId must reference')
  await expect(page.locator('#sub-name')).toHaveValue('Nokk silent push')
  const stored = await page.evaluate(() => JSON.parse(localStorage.getItem('mapify.draft') || '{}'))
  expect(stored.name).toBe('Nokk silent push')
})

test('a submitted strategy does not appear in the library before approval', async ({ page }) => {
  await openSubmit(page)
  await fillValidStrategy(page)
  await page.getByRole('button', { name: 'Submit strategy for review' }).click()
  await expect(stratForm(page).locator('.form-success')).toBeVisible()
  await page.goto('/strats')
  await page.getByLabel('Search by name').fill('Nokk')
  await expect(page.locator('.empty-state')).toContainText('No strategy matches your current choices')
})

test('a category proposal requires a side', async ({ page, api }) => {
  await openSubmit(page)
  await page.locator('#cat-name').fill('Shield clear')
  await page.getByRole('button', { name: 'Propose category' }).click()
  await expect(categoryForm(page).locator('.form-error')).toContainText('Please choose a side')
  expect(api.categories).toHaveLength(0)
})

test('a category proposal sends its explicit side', async ({ page, api }) => {
  await openSubmit(page)
  await page.locator('#cat-name').fill('Shield clear')
  await page.locator('#cat-side').selectOption('Attack')
  await page.getByRole('button', { name: 'Propose category' }).click()
  await expect(categoryForm(page).locator('.form-success')).toContainText('becomes selectable')
  expect(api.categories[0]).toMatchObject({ name: 'Shield clear', side: 'Attack' })
})
