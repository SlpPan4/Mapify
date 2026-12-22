export const SKETCH_SCHEMA_VERSION = 1

const ROLES = new Set(['friendly', 'enemy', 'neutral'])

export function clamp(value, minimum, maximum) {
  return Math.min(maximum, Math.max(minimum, value))
}

export function createSketchDocument(layout) {
  return {
    schemaVersion: SKETCH_SCHEMA_VERSION,
    layoutId: layout.id,
    canvas: { width: layout.width, height: layout.height },
    elements: [],
  }
}

export function createElementId(prefix = 'element') {
  const uuid = globalThis.crypto?.randomUUID?.()
  if (uuid) return `${prefix}-${uuid}`
  const random = Math.random().toString(36).slice(2)
  return `${prefix}-${Date.now().toString(36)}-${random}`.slice(0, 64)
}

export function screenToCanvas(offsetX, offsetY, renderedWidth, renderedHeight, canvas) {
  if (
    !Number.isFinite(offsetX) ||
    !Number.isFinite(offsetY) ||
    !(renderedWidth > 0) ||
    !(renderedHeight > 0) ||
    !(canvas?.width > 0) ||
    !(canvas?.height > 0)
  ) {
    throw new Error('Cannot convert coordinates with an empty canvas or image rectangle')
  }

  // Convert inside the rendered image itself, never an outer padded container.
  return {
    x: clamp((offsetX * canvas.width) / renderedWidth, 0, canvas.width),
    y: clamp((offsetY * canvas.height) / renderedHeight, 0, canvas.height),
  }
}

export function canvasToScreen(x, y, renderedWidth, renderedHeight, canvas) {
  if (!(renderedWidth > 0) || !(renderedHeight > 0) || !(canvas?.width > 0) || !(canvas?.height > 0)) {
    throw new Error('Cannot convert coordinates with an empty canvas or image rectangle')
  }
  return {
    x: (x * renderedWidth) / canvas.width,
    y: (y * renderedHeight) / canvas.height,
  }
}

export function pointerToCanvas(event, imageElement, canvas) {
  const rect = imageElement.getBoundingClientRect()
  return screenToCanvas(
    event.clientX - rect.left,
    event.clientY - rect.top,
    rect.width,
    rect.height,
    canvas,
  )
}

export function createOperatorElement({ operatorId, assetId = null, role = 'friendly', x, y, scale = 1, rotation = 0 }, canvas) {
  const point = screenToCanvas(x, y, canvas.width, canvas.height, canvas)
  return {
    id: createElementId('operator'),
    type: 'operator',
    operatorId,
    assetId,
    role,
    ...point,
    scale,
    rotation,
  }
}

export function createNoteElement({ text, x, y }, canvas) {
  const point = screenToCanvas(x, y, canvas.width, canvas.height, canvas)
  return {
    id: createElementId('note'),
    type: 'note',
    ...point,
    text,
  }
}

function isPoint(element, canvas) {
  return (
    Number.isFinite(element.x) &&
    Number.isFinite(element.y) &&
    element.x >= 0 &&
    element.x <= canvas.width &&
    element.y >= 0 &&
    element.y <= canvas.height
  )
}

export function isSketchDocument(value) {
  if (!value || typeof value !== 'object' || value.schemaVersion !== SKETCH_SCHEMA_VERSION) return false
  if (!Number.isInteger(value.layoutId) || value.layoutId <= 0) return false
  const canvas = value.canvas
  if (!canvas || !Number.isInteger(canvas.width) || !Number.isInteger(canvas.height)) return false
  if (canvas.width <= 0 || canvas.height <= 0 || !Array.isArray(value.elements) || value.elements.length > 200) {
    return false
  }

  const ids = new Set()
  for (const element of value.elements) {
    if (!element || typeof element !== 'object' || !isPoint(element, canvas)) return false
    if (typeof element.id !== 'string' || !element.id || element.id.length > 64 || ids.has(element.id)) return false
    ids.add(element.id)

    if (element.type === 'operator') {
      if (!Number.isInteger(element.operatorId) || element.operatorId <= 0) return false
      if (element.assetId != null && (!Number.isInteger(element.assetId) || element.assetId <= 0)) return false
      if (element.role !== undefined && !ROLES.has(element.role)) return false
      if (element.scale !== undefined && (!Number.isFinite(element.scale) || element.scale < 0.1 || element.scale > 10)) return false
      if (element.rotation !== undefined && (!Number.isFinite(element.rotation) || element.rotation < -360 || element.rotation > 360)) return false
    } else if (element.type === 'note') {
      if (typeof element.text !== 'string' || !element.text.trim() || element.text.length > 500) return false
    } else {
      return false
    }
  }
  return true
}

export function cloneSketchDocument(sketch) {
  return sketch ? JSON.parse(JSON.stringify(sketch)) : null
}

export function resolveAssetUrl(url, backendOrigin = '') {
  if (!url) return null
  if (!backendOrigin || /^[a-z][a-z\d+.-]*:/i.test(url)) return url
  const base = backendOrigin.endsWith('/') ? backendOrigin : `${backendOrigin}/`
  return new URL(url, base).toString()
}

export function assetContentUrl(assetId, backendOrigin = '') {
  if (!Number.isInteger(assetId) || assetId <= 0) return null
  return resolveAssetUrl(`/api/assets/${assetId}/content`, backendOrigin)
}
