import { test, expect } from './fixtures.js'

const uploadFile = {
  name: 'artwork.png',
  mimeType: 'image/png',
  buffer: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=', 'base64'),
}

test('strategy and pending lists and published detail use the explicit backend side', async ({ page }) => {
  await page.goto('/strats')
  const row = page.locator('tbody tr').filter({ hasText: 'Published setup' })
  await expect(row).toContainText('DEFENSE')
  await row.getByRole('button', { name: 'View', exact: true }).click()
  const heading = page.getByRole('heading', { name: 'Published setup', exact: true })
  await expect(heading).toBeVisible()
  await expect(heading.locator('..')).toContainText('DEFENSE')

  await page.goto('/pending')
  const pending = page.locator('tbody tr').filter({ hasText: 'Pending setup' })
  await expect(pending).toContainText('DEFENSE')
})

test('strategy editing sends explicit side and matching relations in one request', async ({ page }) => {
  await page.goto('/strats/1')
  await page.getByRole('button', { name: 'Edit', exact: true }).click()
  await page.getByRole('button', { name: '⚔ Attack', exact: true }).click()
  await page.getByRole('button', { name: 'Rush', exact: true }).click()
  await page.locator('form').getByRole('button', { name: 'Ash', exact: true }).click()
  await page.getByRole('button', { name: 'Save Changes', exact: true }).click()
  await expect(page.getByText('Strat updated', { exact: true })).toBeVisible()
  expect(page.apiState.captured.patches).toEqual([{
    name: 'Published setup',
    videoUrl: 'https://www.youtube.com/watch?v=dQw4w9WgXx4',
    startSec: null,
    endSec: null,
    mapName: 'Oregon',
    bombsiteId: 101,
    description: 'Published plan',
    side: 'Attack',
    categoryIds: [1],
    operatorIds: [1],
  }])
})

test('pending sketch moderation supports cancel, move, note editing, and individual deletion', async ({ page }) => {
  await page.goto('/pending')
  await page.locator('tbody tr').filter({ hasText: 'Pending setup' }).getByRole('button', { name: 'View', exact: true }).click()
  await page.getByRole('button', { name: 'Edit sketch', exact: true }).click()
  await page.getByRole('button', { name: 'Hold balcony', exact: true }).click()
  await page.getByRole('button', { name: 'Delete selected element' }).click()
  await page.getByRole('button', { name: 'Cancel', exact: true }).click()
  await expect(page.locator('[data-element-id="note-good"]')).toBeVisible()
  expect(page.apiState.captured.pendingSketches).toHaveLength(0)

  await page.getByRole('button', { name: 'Edit sketch', exact: true }).click()
  const operator = page.locator('[data-element-id="operator-1"]')
  const initialX = Number(await operator.getAttribute('data-x'))
  await page.getByRole('button', { name: 'Zoom in', exact: true }).click()
  await expect(page.locator('.shared-sketch')).toHaveAttribute('data-zoom', '1.25')
  const rect = await operator.boundingBox()
  await page.mouse.move(rect.x + rect.width / 2, rect.y + rect.height / 2)
  await page.mouse.down()
  await page.mouse.move(rect.x + rect.width / 2 + 50, rect.y + rect.height / 2 + 20, { steps: 5 })
  await page.mouse.up()
  expect(Number(await operator.getAttribute('data-x'))).not.toBe(initialX)
  await page.getByLabel('Selected operator size').evaluate((input) => {
    input.value = '1.8'
    input.dispatchEvent(new Event('input', { bubbles: true }))
  })
  await expect(operator).toHaveAttribute('style', /scale\(1\.8\)/)

  await page.getByRole('button', { name: 'Inappropriate note', exact: true }).click()
  await page.getByRole('button', { name: 'Delete selected element' }).click()
  await page.getByRole('button', { name: 'Hold balcony', exact: true }).click()
  await page.getByLabel('Note text').fill('Hold the safe balcony')
  await page.getByRole('button', { name: 'Save sketch', exact: true }).click()
  await expect(page.getByText('Pending sketch updated', { exact: true })).toBeVisible()

  expect(page.apiState.captured.pendingSketches).toHaveLength(1)
  const saved = page.apiState.captured.pendingSketches[0].sketch
  expect(saved.elements.some((element) => element.id === 'note-bad')).toBe(false)
  expect(saved.elements.find((element) => element.id === 'note-good').text).toBe('Hold the safe balcony')
  expect(saved.elements.find((element) => element.id === 'operator-1').x).not.toBe(initialX)
  expect(saved.elements.find((element) => element.id === 'operator-1').scale).toBe(1.8)
})

test('published sketch editing clears only after explicit confirmation and save', async ({ page }) => {
  await page.goto('/strats/1')
  await expect(page.locator('[data-element-id="note-bad"]')).toBeVisible()
  await page.getByRole('button', { name: 'Edit sketch', exact: true }).click()
  await page.getByRole('button', { name: 'Clear whole sketch', exact: true }).click()
  await page.getByRole('button', { name: 'Keep sketch', exact: true }).click()
  await expect(page.locator('[data-element-id="note-bad"]')).toBeVisible()
  expect(page.apiState.captured.publishedSketches).toHaveLength(0)

  await page.getByRole('button', { name: 'Clear whole sketch', exact: true }).click()
  await page.getByRole('button', { name: 'Yes, clear sketch', exact: true }).click()
  await page.getByRole('button', { name: 'Save sketch', exact: true }).click()
  await expect(page.getByText('Published sketch updated', { exact: true })).toBeVisible()
  expect(page.apiState.captured.publishedSketches).toEqual([{ sketch: null }])
  await expect(page.getByText('No sketch was submitted.', { exact: true })).toBeVisible()
})

test('pending sketch editing adds a filtered placeholder operator and a note', async ({ page }) => {
  await page.goto('/pending')
  await page.locator('tbody tr').filter({ hasText: 'Pending setup' }).getByRole('button', { name: 'View', exact: true }).click()
  await page.getByRole('button', { name: 'Edit sketch', exact: true }).click()
  await page.getByRole('button', { name: '+ Add element', exact: true }).click()
  const addMenu = page.locator('#add-sketch-element-menu')
  await page.getByLabel('Filter operators').fill('Doc')
  await expect(addMenu.getByRole('button', { name: 'Ash', exact: true })).toHaveCount(0)
  await page.getByRole('button', { name: 'enemy', exact: true }).click()
  await addMenu.getByRole('button', { name: /Doc/ }).click()

  const placeholder = page.locator('[data-element-type="operator"][aria-label="Doc"]')
  await expect(placeholder).toHaveClass(/role-enemy/)
  await expect(placeholder).toContainText('D')
  await expect(placeholder.locator('img')).toHaveCount(0)

  await page.getByRole('button', { name: '+ Add element', exact: true }).click()
  await addMenu.getByRole('button', { name: 'Note', exact: true }).click()
  await page.getByLabel('New note text').fill('Watch the cross')
  await page.getByRole('button', { name: 'Add note', exact: true }).click()
  await page.getByRole('button', { name: 'Save sketch', exact: true }).click()
  await expect(page.getByText('Pending sketch updated', { exact: true })).toBeVisible()

  const saved = page.apiState.captured.pendingSketches[0].sketch
  const operator = saved.elements.find((element) => element.type === 'operator' && element.operatorId === 2)
  expect(operator).toMatchObject({ assetId: null, role: 'enemy', scale: 1, rotation: 0 })
  expect(operator.id).toBeTruthy()
  expect(saved.elements.some((element) => element.type === 'note' && element.text === 'Watch the cross')).toBe(true)
})

test('published sketch editing adds an icon operator with the selected role', async ({ page }) => {
  await page.goto('/strats/1')
  await page.getByRole('button', { name: 'Edit sketch', exact: true }).click()
  await page.getByRole('button', { name: '+ Add element', exact: true }).click()
  await page.getByRole('button', { name: 'neutral', exact: true }).click()
  await page.locator('#add-sketch-element-menu').getByRole('button', { name: 'Ash', exact: true }).click()
  await page.getByLabel('Selected operator size').evaluate((input) => {
    input.value = '2.2'
    input.dispatchEvent(new Event('input', { bubbles: true }))
  })
  await page.getByRole('button', { name: 'Save sketch', exact: true }).click()
  await expect(page.getByText('Published sketch updated', { exact: true })).toBeVisible()

  const saved = page.apiState.captured.publishedSketches[0].sketch
  const added = saved.elements.at(-1)
  expect(added).toMatchObject({
    type: 'operator',
    operatorId: 1,
    assetId: 201,
    role: 'neutral',
    scale: 2.2,
    x: 736,
    y: 420,
  })
  expect(added.id).toBeTruthy()
})

test('map layout multipart upload activates the returned version and refreshes reference data', async ({ page }) => {
  await page.goto('/maps')
  await page.getByLabel('Upload layout for Oregon', { exact: true }).setInputFiles(uploadFile)
  await expect(page.getByText('Upload complete.', { exact: true })).toBeVisible()
  await expect(page.getByText('Version 2', { exact: true })).toBeVisible()
  expect(page.apiState.captured.uploads.map((upload) => upload.path)).toContain('/api/admin/maps/1/layout')
  expect(page.apiState.captured.uploads[0].body).toContain('name="file"')
  expect(page.apiState.captured.uploads[0].body).toContain('artwork.png')
})

test('operator and gadget icons upload as multipart files without resetting form values', async ({ page }) => {
  await page.goto('/operators')
  await page.locator('tbody tr').filter({ hasText: 'Ash' }).getByRole('button', { name: 'Edit', exact: true }).click()
  await page.getByLabel('Operator Name').fill('Ash edited')
  await page.getByLabel('Operator icon', { exact: true }).setInputFiles(uploadFile)
  await expect(page.getByText('Upload complete.', { exact: true })).toBeVisible()
  await page.getByLabel('Gadget icon', { exact: true }).setInputFiles(uploadFile)
  await expect(page.getByText('Upload complete.', { exact: true })).toHaveCount(2)
  await expect(page.getByLabel('Operator Name')).toHaveValue('Ash edited')
  expect(page.apiState.captured.uploads.map((upload) => upload.path)).toEqual([
    '/api/admin/operators/1/icon',
    '/api/admin/operators/1/gadget-icon',
  ])
})

test('upload errors are readable and preserve unrelated operator form values', async ({ page }) => {
  await page.context().route('**/api/admin/operators/1/icon', (route) => route.fulfill({
    status: 400,
    contentType: 'application/json',
    body: JSON.stringify({ status: 400, data: null, message: null, error: 'Image dimensions must be 1280×840' }),
  }))
  await page.goto('/operators')
  await page.locator('tbody tr').filter({ hasText: 'Ash' }).getByRole('button', { name: 'Edit', exact: true }).click()
  await page.getByLabel('Operator Name').fill('Keep this name')
  await page.getByLabel('Operator icon', { exact: true }).setInputFiles(uploadFile)
  await expect(page.getByRole('alert')).toContainText('Image dimensions must be 1280×840')
  await expect(page.getByLabel('Operator Name')).toHaveValue('Keep this name')
})
