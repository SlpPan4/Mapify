import { test as base, expect } from '@playwright/test'

const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=', 'base64')
const envelope = (data, status = 200) => ({ status, data, message: null, error: null })

const layout = {
  id: 11,
  mapId: 1,
  version: 1,
  assetId: 100,
  width: 1280,
  height: 840,
  isActive: true,
  createdAt: '2026-12-22T00:00:00Z',
  contentUrl: '/api/assets/100/content',
}

const sketch = {
  schemaVersion: 1,
  layoutId: 11,
  canvas: { width: 1280, height: 840 },
  elements: [
    { id: 'operator-1', type: 'operator', operatorId: 1, assetId: 201, role: 'enemy', x: 320, y: 210, scale: 1, rotation: 0 },
    { id: 'note-bad', type: 'note', x: 500, y: 300, text: 'Inappropriate note' },
    { id: 'note-good', type: 'note', x: 700, y: 400, text: 'Hold balcony' },
  ],
}

function initialState() {
  return {
    maps: [{ id: 1, name: 'Oregon', activeLayout: { ...layout } }],
    categories: [{ id: 1, name: 'Rush', side: 'Attack' }, { id: 2, name: 'Anchoring', side: 'Defense' }],
    operators: [
      { id: 1, name: 'Ash', side: 'Attack', iconAssetId: 201, gadgetAssetId: 202, iconUrl: '/api/assets/201/content', gadgetIconUrl: '/api/assets/202/content' },
      { id: 2, name: 'Doc', side: 'Defense', iconAssetId: null, gadgetAssetId: null, iconUrl: null, gadgetIconUrl: null },
    ],
    strat: {
      id: 1,
      name: 'Published setup',
      videoUrl: 'https://www.youtube.com/watch?v=dQw4w9WgXx4',
      description: 'Published plan',
      map: { id: 1, name: 'Oregon' },
      bombsite: { id: 101, mapId: 1, name: 'Site A' },
      side: 'Defense',
      sketch: structuredClone(sketch),
      categories: [{ id: 2, name: 'Anchoring', side: 'Defense' }],
      operators: [{ id: 2, name: 'Doc', side: 'Defense' }],
    },
    pending: [{
      id: 7,
      name: 'Pending setup',
      videoUrl: 'https://www.youtube.com/watch?v=dQw4w9WgXx4',
      mapId: 1,
      bombsiteId: 101,
      description: 'Pending plan',
      side: 'Defense',
      sketch: structuredClone(sketch),
      submittedAt: '2026-12-22T10:00:00Z',
      categoryIds: [],
      operatorIds: [],
    }],
    captured: { pendingSketches: [], publishedSketches: [], uploads: [], patches: [], creates: [] },
  }
}

async function installMock(page, state) {
  await page.context().route('**/api/**', async (route) => {
    const request = route.request()
    const url = new URL(request.url())
    const path = url.pathname
    if (!path.startsWith('/api/')) return route.fallback()
    const respond = (data, status = 200) => route.fulfill({ status, contentType: 'application/json', body: JSON.stringify(envelope(data, status)) })
    const fail = (error, status = 400) => route.fulfill({ status, contentType: 'application/json', body: JSON.stringify({ status, data: null, message: null, error }) })

    if (request.method() === 'GET' && /^\/api\/assets\/\d+\/content$/.test(path)) {
      return route.fulfill({ status: 200, contentType: 'image/png', body: png })
    }
    if (path === '/api/reference') {
      return respond({
        maps: state.maps.map((map) => ({ ...map, bombsites: [{ id: 101, mapId: 1, name: 'Site A' }] })),
        categories: state.categories,
        operators: state.operators,
      })
    }
    if (path === '/api/categories') return respond(state.categories)
    if (path === '/api/operators') return respond(state.operators)
    if (path === '/api/maps') return respond(state.maps.map(({ activeLayout, ...map }) => map))
    if (path === '/api/maps/1') return respond({ ...state.maps[0], bombsites: [{ id: 101, mapId: 1, name: 'Site A' }] })
    if (path === '/api/strats/summary') return respond([state.strat])
    if (path === '/api/strats' && request.method() === 'POST') {
      const body = request.postDataJSON()
      state.captured.creates.push(body)
      return respond({ stratId: 2 }, 201)
    }
    if (path === '/api/strats/1' && request.method() === 'GET') return respond(state.strat)
    if (path === '/api/strats/1' && request.method() === 'PATCH') {
      const body = request.postDataJSON()
      state.captured.patches.push(body)
      return respond(null)
    }
    if (path === '/api/submissions/admin/strats' && request.method() === 'GET') return respond(state.pending)
    if (path === '/api/submissions/admin/categories' && request.method() === 'GET') return respond([])
    if (path === '/api/submissions/admin/strats/7' && request.method() === 'GET') return respond(state.pending[0])
    if (path === '/api/submissions/admin/strats/7/sketch' && request.method() === 'PUT') {
      const body = request.postDataJSON()
      state.captured.pendingSketches.push(body)
      state.pending[0].sketch = body.sketch
      return respond(null)
    }
    if (path === '/api/strats/1/sketch' && request.method() === 'PUT') {
      const body = request.postDataJSON()
      state.captured.publishedSketches.push(body)
      state.strat.sketch = body.sketch
      return respond(null)
    }
    if (path === '/api/submissions/admin/strats/7/approve') return respond({ stratId: 1 })
    if (path === '/api/admin/maps/1/layout' && request.method() === 'POST') {
      state.captured.uploads.push({ path, body: request.postData() })
      state.maps[0].activeLayout = { ...layout, id: 12, version: 2, assetId: 101, contentUrl: '/api/assets/101/content' }
      return respond({ asset: {}, layout: state.maps[0].activeLayout }, 201)
    }
    if (path === '/api/admin/operators/1/icon' && request.method() === 'POST') {
      state.captured.uploads.push({ path, body: request.postData() })
      return respond({ id: 203, contentUrl: '/api/assets/203/content' })
    }
    if (path === '/api/admin/operators/1/gadget-icon' && request.method() === 'POST') {
      state.captured.uploads.push({ path, body: request.postData() })
      return respond({ id: 204, contentUrl: '/api/assets/204/content' })
    }
    return respond(null)
  })
}

export const test = base.extend({
  page: async ({ page }, use) => {
    const state = initialState()
    await installMock(page, state)
    page.apiState = state
    await use(page)
  },
})

export { expect }
