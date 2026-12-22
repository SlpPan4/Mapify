import test from 'node:test'
import assert from 'node:assert/strict'
import {
  assetContentUrl,
  canvasToScreen,
  createElementId,
  createNoteElement,
  createOperatorElement,
  createSketchDocument,
  isSketchDocument,
  pointerToCanvas,
  resolveAssetUrl,
  screenToCanvas,
} from './sketch.js'

const canvas = { width: 1280, height: 840 }
const layout = { id: 7, ...canvas }

test('screen and canvas coordinates round-trip at multiple rendered sizes', () => {
  for (const [width, height] of [[1280, 840], [640, 420], [337, 221.5], [1920, 1260]]) {
    const point = screenToCanvas(width * 0.25, height * 0.75, width, height, canvas)
    assert.deepEqual(point, { x: 320, y: 630 })
    const screen = canvasToScreen(point.x, point.y, width, height, canvas)
    assert.ok(Math.abs(screen.x - width * 0.25) < 0.000001)
    assert.ok(Math.abs(screen.y - height * 0.75) < 0.000001)
  }
})

test('pointer conversion uses the actual image rectangle and clamps points', () => {
  const image = {
    getBoundingClientRect: () => ({ left: 40, top: 90, width: 640, height: 420 }),
  }
  assert.deepEqual(pointerToCanvas({ clientX: 200, clientY: 195 }, image, canvas), { x: 320, y: 210 })
  assert.deepEqual(pointerToCanvas({ clientX: -20, clientY: 900 }, image, canvas), { x: 0, y: 840 })
})

test('schema 1 uses a discriminated elements union and rejects legacy percentage drafts', () => {
  const sketch = createSketchDocument(layout)
  sketch.elements.push(
    createOperatorElement({ operatorId: 1, assetId: 20, role: 'enemy', x: 100, y: 120, scale: 1.4, rotation: 30 }, canvas),
    createNoteElement({ text: 'Hold <b>plain text</b>', x: 300, y: 320 }, canvas),
  )
  assert.equal(isSketchDocument(sketch), true)
  assert.equal(sketch.elements[0].type, 'operator')
  assert.equal(sketch.elements[1].type, 'note')
  assert.equal(isSketchDocument({ operators: [], notes: [] }), false)
  assert.equal(isSketchDocument({ ...sketch, schemaVersion: 2 }), false)
  assert.equal(isSketchDocument({ ...sketch, elements: [sketch.elements[0], { ...sketch.elements[1], id: sketch.elements[0].id }] }), false)
})

test('schema 1 operator placeholders retain roles without icon assets', () => {
  const sketch = createSketchDocument(layout)
  const placeholder = createOperatorElement({ operatorId: 5, role: 'neutral', x: 100, y: 120 }, canvas)
  sketch.elements.push(placeholder)
  assert.equal(placeholder.assetId, null)
  assert.equal(isSketchDocument(sketch), true)
  assert.equal(isSketchDocument({ ...sketch, elements: [{ ...placeholder, assetId: 0 }] }), false)
  assert.equal(assetContentUrl(placeholder.assetId), null)
})

test('generated element IDs are stable document identifiers and unique across creations', () => {
  const first = createElementId('operator')
  const second = createElementId('operator')
  assert.notEqual(first, second)
  assert.ok(first.length <= 64)
  const element = createNoteElement({ text: 'A', x: 1, y: 2 }, canvas)
  const copy = { ...element, x: 100 }
  assert.equal(copy.id, element.id)
})

test('relative assets resolve against the separately hosted admin backend', () => {
  assert.equal(resolveAssetUrl('/api/assets/9/content'), '/api/assets/9/content')
  assert.equal(resolveAssetUrl('/api/assets/9/content', 'https://mapify.example'), 'https://mapify.example/api/assets/9/content')
  assert.equal(assetContentUrl(9, 'https://mapify.example/'), 'https://mapify.example/api/assets/9/content')
  assert.equal(resolveAssetUrl(null, 'https://mapify.example'), null)
})
