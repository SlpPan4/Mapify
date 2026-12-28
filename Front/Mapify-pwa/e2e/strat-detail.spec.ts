import { test, expect } from './fixtures.js'
import type { Page } from '@playwright/test'

async function mockVideoStrategy(
  page: Page,
  id: number,
  videoUrl: string | null,
  startSec: number | null = null,
  endSec: number | null = null,
) {
  await page.context().route(`**/api/strats/${id}`, (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        status: 200,
        message: null,
        error: null,
        data: {
          id,
          name: 'Timed test strategy',
          videoUrl,
          startSec,
          endSec,
          description: 'Written plan remains visible',
          map: { id: 1, name: 'Oregon' },
          bombsite: null,
          side: 'Attack',
          sketch: null,
          categories: [],
          operators: [],
        },
      }),
    }),
  )
}

/**
 * Story 7: viewing one strategy — the embedded video, the written plan,
 * and the map / side / categories / operators metadata.
 */

// Rule 7.1 — a YouTube link plays inside the strategy view.
test('a YouTube strategy embeds its video', async ({ page }) => {
  await page.goto('/strats/1')
  await expect(page.locator('h1.page-title')).toHaveText('Cool Ash Rush')
  await expect(page.locator('.video-wrapper iframe')).toHaveAttribute(
    'src',
    /youtube\.com\/embed\/dQw4w9WgXx4$/,
  )
})

// Rule 7.1 — a TikTok link plays inside the strategy view.
test('a TikTok strategy embeds its video', async ({ page }) => {
  await page.goto('/strats/2')
  await expect(page.locator('h1.page-title')).toHaveText('Thermite breach')
  await expect(page.locator('.video-wrapper iframe')).toHaveAttribute(
    'src',
    /tiktok\.com\/embed\/v2\/7291234567890123456$/,
  )
})

// A direct video file is played with a native <video> element.
test('a direct video file renders a native player', async ({ page }) => {
  await page.goto('/strats/3')
  await expect(page.locator('.video-wrapper video')).toHaveAttribute('src', /lesion-setup\.mp4$/)
})

// Rule 7.2 — an unsupported platform shows an external link, everything
// else (plan, metadata) stays visible.
test('an unsupported video platform falls back to an external link', async ({ page }) => {
  await page.goto('/strats/4')
  await expect(page.locator('.video-fallback')).toContainText('Video hosted on vimeo.com')
  await expect(
    page.locator('.video-fallback a', { hasText: 'Watch externally' }),
  ).toHaveAttribute('href', /vimeo\.com/)

  // The rest of the information remains visible.
  await expect(page.locator('.detail-meta')).toContainText('Oregon')
  await expect(page.locator('.detail-meta')).toContainText('B Laundry Room / B Supply Room')
  await expect(page.locator('.detail-meta')).toContainText('Anchoring')
  await expect(page.locator('.detail-meta .badge')).toHaveText('Defense')
  await expect(page.locator('.detail-meta .op-badge[title="Doc"]')).toBeVisible()
  await expect(page.locator('.card')).toContainText('Doc anchors Laundry with the team')
})

// Rule 7.2 — map, side, categories, operators and the written plan are
// shown alongside the video.
test('the strategy metadata and the plan are shown next to the video', async ({ page }) => {
  await page.goto('/strats/1')
  await expect(page.locator('.detail-meta')).toContainText('Coastline')
  await expect(page.locator('.detail-meta')).toContainText('2F Hookah Lounge / 2F Billiards Room')
  await expect(page.locator('.detail-meta')).toContainText('Rush')
  await expect(page.locator('.detail-meta .badge')).toHaveText('Attack')
  await expect(page.locator('.detail-meta .op-badge[title="Ash"]')).toBeVisible()
  await expect(page.locator('.card').filter({ hasText: 'The plan' })).toContainText('Ash rushes Hookah Lounge')
})

// Story: a strategy can be handed to a teammate as a QR code.
test('the saved public sketch renders roles, notes, scale, and rotation read-only', async ({ page }) => {
  await page.goto('/strats/1')
  const sketch = page.locator('.sketch-public-card')
  await expect(sketch.locator('.shared-sketch-layout')).toHaveAttribute('src', '/api/assets/1005/content')
  await expect(sketch.locator('[data-element-id="operator-friendly"]')).toHaveClass(/role-friendly/)
  await expect(sketch.locator('[data-element-id="operator-friendly"]')).toHaveAttribute('style', /rotate\(15deg\) scale\(1.25\)/)
  await expect(sketch.locator('[data-element-id="operator-enemy"]')).toHaveClass(/role-enemy/)
  await expect(sketch.locator('[data-element-id="note-safe"]')).toHaveText('<b>Balcony</b> & hold')
  await expect(sketch.locator('b')).toHaveCount(0)
  await expect(sketch.locator('button[data-element-id]')).toHaveCount(3)
})

test('missing sketch media produces a readable fallback', async ({ page }) => {
  await page.context().route('**/api/assets/1005/content', (route) => route.abort())
  await page.context().route('**/api/assets/201/content', (route) => route.abort())
  await page.goto('/strats/1')
  const sketch = page.locator('.sketch-public-card')
  await expect(sketch.locator('.shared-sketch-asset-fallback')).toContainText('Layout image unavailable')
  await expect(sketch.locator('[data-element-id="operator-friendly"]')).toContainText('A')
  await expect(sketch.locator('[data-element-id="note-safe"]')).toContainText('<b>Balcony</b>')
})

test('the strategy view offers QR sharing of its link', async ({ page }) => {
  await page.goto('/strats/1')
  await page.getByRole('button', { name: 'Share this strategy' }).click()
  const dialog = page.getByRole('dialog', { name: 'Share via QR code' })
  await expect(dialog).toBeVisible()
  await expect(dialog.locator('canvas')).toBeVisible()
  await expect(dialog).toContainText('/strats/1')
})

test('a timed TikTok uses the Embed Player and allows switching to the full video', async ({ page }) => {
  await mockVideoStrategy(
    page,
    99,
    'https://www.tiktok.com/@user/video/7291234567890123456',
    12,
    27,
  )
  await page.goto('/strats/99')

  await expect(page.locator('.video-wrapper iframe')).toHaveAttribute(
    'src',
    'https://www.tiktok.com/player/v1/7291234567890123456?loop=0&autoplay=0&rel=0&controls=1',
  )
  await expect(page.locator('.fragment-label')).toHaveText('Fragment 0:12–0:27')
  await page.getByRole('button', { name: 'Full video' }).click()
  await expect(page.locator('.fragment-label')).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Fragment', exact: true })).toBeVisible()
})

test('a timed YouTube embed uses native start and end parameters', async ({ page }) => {
  await mockVideoStrategy(page, 100, 'https://www.youtube.com/watch?v=dQw4w9WgXx4', 12.4, 27.1)
  await page.goto('/strats/100')

  await expect(page.locator('.video-wrapper iframe')).toHaveAttribute(
    'src',
    'https://www.youtube.com/embed/dQw4w9WgXx4?start=12&rel=0&end=28',
  )
  await expect(page.locator('.fragment-label')).toHaveText('Fragment 0:12–0:27')
  await expect(page.getByRole('link', { name: 'Full video' })).toHaveAttribute(
    'href',
    'https://www.youtube.com/watch?v=dQw4w9WgXx4',
  )
})

test('a strategy without video renders its plan without a player or console errors', async ({ page }) => {
  const consoleErrors: string[] = []
  page.on('console', (message) => {
    if (message.type() === 'error') consoleErrors.push(message.text())
  })
  await mockVideoStrategy(page, 101, null)
  await page.goto('/strats/101')

  await expect(page.locator('.card').filter({ hasText: 'The plan' })).toContainText(
    'Written plan remains visible',
  )
  await expect(page.locator('.video-wrapper')).toHaveCount(0)
  await expect(page.locator('.video-fallback')).toHaveCount(0)
  expect(consoleErrors).toEqual([])
})
