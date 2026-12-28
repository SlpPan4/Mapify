import { test, expect } from './fixtures.js'

async function openCreateForm(page) {
  await page.goto('/strats')
  await page.getByRole('button', { name: 'Add New Strat' }).click()
  await expect(page.getByRole('heading', { name: 'Create Strat' })).toBeVisible()
}

async function fillRequiredFields(page) {
  await page.getByPlaceholder('e.g. Clubhouse Garage Double Breach').fill('Test strategy')
  await page.getByPlaceholder('Describe the strategy…').fill('Written plan')
}

test('create form accepts an empty video URL and sends null', async ({ page }) => {
  await openCreateForm(page)
  await fillRequiredFields(page)
  await expect(page.getByRole('button', { name: 'Save & add another from this link' })).toBeDisabled()
  await page.getByRole('button', { name: 'Create', exact: true }).click()

  await expect(page.getByRole('heading', { name: 'Create Strat' })).toHaveCount(0)
  expect(page.apiState.captured.creates).toHaveLength(1)
  expect(page.apiState.captured.creates[0]).toMatchObject({
    name: 'Test strategy',
    description: 'Written plan',
    videoUrl: null,
    startSec: null,
    endSec: null,
  })
})

test('create form still rejects a malformed non-empty video URL', async ({ page }) => {
  await openCreateForm(page)
  await fillRequiredFields(page)
  await page.getByPlaceholder('https://www.youtube.com/watch?v=example').fill('ftp://x')
  await page.getByRole('button', { name: 'Create', exact: true }).click()

  await expect(page.getByText('Enter a complete video URL starting with http:// or https://.')).toBeVisible()
  expect(page.apiState.captured.creates).toHaveLength(0)
})

test('create form shows backend validation errors inline', async ({ page }) => {
  await page.route('**/api/strats', (route) => route.fulfill({
    status: 400,
    contentType: 'application/json',
    body: JSON.stringify({
      status: 400,
      data: null,
      message: null,
      error: 'Provide a video URL, a sketch, or a non-empty description.',
    }),
  }))
  await openCreateForm(page)
  await page.getByPlaceholder('e.g. Clubhouse Garage Double Breach').fill('Empty strategy')
  await page.getByRole('button', { name: 'Create', exact: true }).click()

  await expect(page.getByRole('alert')).toHaveText('Provide a video URL, a sketch, or a non-empty description.')
  await expect(page.getByRole('heading', { name: 'Create Strat' })).toBeVisible()
})

test('timecodes preview, validate, submit, and reset for another angle from the same link', async ({ page }) => {
  await openCreateForm(page)
  await fillRequiredFields(page)
  const videoUrl = 'https://www.tiktok.com/@user/video/7291234567890123456'
  await page.getByPlaceholder('https://www.youtube.com/watch?v=example').fill(videoUrl)
  await page.getByPlaceholder('0:12', { exact: true }).fill('0:27')
  await page.getByPlaceholder('0:27', { exact: true }).fill('0:12')
  await page.getByRole('button', { name: 'Create', exact: true }).click()
  await expect(page.getByText('End must be greater than Start.')).toBeVisible()
  expect(page.apiState.captured.creates).toHaveLength(0)

  await page.getByPlaceholder('0:12', { exact: true }).fill('0:12')
  await page.getByPlaceholder('0:27', { exact: true }).fill('0:27')
  await expect(page.locator('.fragment-label')).toHaveText('Fragment 0:12–0:27')
  await expect(page.locator('iframe')).toHaveAttribute(
    'src',
    'https://www.tiktok.com/player/v1/7291234567890123456?loop=0&autoplay=0&rel=0&controls=1',
  )
  await page.getByRole('button', { name: 'Save & add another from this link' }).click()

  await expect(page.getByRole('heading', { name: 'Create Strat' })).toBeVisible()
  await expect.poll(() => page.apiState.captured.creates.length).toBe(1)
  expect(page.apiState.captured.creates[0]).toMatchObject({
    videoUrl,
    startSec: 12,
    endSec: 27,
  })
  await expect(page.getByPlaceholder('e.g. Clubhouse Garage Double Breach')).toHaveValue('')
  await expect(page.getByPlaceholder('Describe the strategy…')).toHaveValue('')
  await expect(page.getByPlaceholder('https://www.youtube.com/watch?v=example')).toHaveValue(videoUrl)
  await expect(page.getByPlaceholder('0:12', { exact: true })).toHaveValue('')
  await expect(page.getByPlaceholder('0:27', { exact: true })).toHaveValue('')
})
