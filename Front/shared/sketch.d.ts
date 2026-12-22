export const SKETCH_SCHEMA_VERSION: 1

export type SketchOperatorRole = 'friendly' | 'enemy' | 'neutral'

export interface SketchCanvasSize {
  width: number
  height: number
}

export interface MapLayout extends SketchCanvasSize {
  id: number
  mapId: number
  version: number
  assetId: number
  isActive: boolean
  createdAt: string
  contentUrl: string
}

export interface SketchElementBase {
  id: string
  x: number
  y: number
}

export interface OperatorSketchElement extends SketchElementBase {
  type: 'operator'
  operatorId: number
  assetId?: number | null
  role?: SketchOperatorRole
  scale?: number
  rotation?: number
}

export interface NoteSketchElement extends SketchElementBase {
  type: 'note'
  text: string
}

export type SketchElement = OperatorSketchElement | NoteSketchElement

export interface SketchDocument {
  schemaVersion: 1
  layoutId: number
  canvas: SketchCanvasSize
  elements: SketchElement[]
}

export interface CanvasPoint {
  x: number
  y: number
}

export function clamp(value: number, minimum: number, maximum: number): number
export function createSketchDocument(layout: MapLayout): SketchDocument
export function createElementId(prefix?: string): string
export function screenToCanvas(
  offsetX: number,
  offsetY: number,
  renderedWidth: number,
  renderedHeight: number,
  canvas: SketchCanvasSize,
): CanvasPoint
export function canvasToScreen(
  x: number,
  y: number,
  renderedWidth: number,
  renderedHeight: number,
  canvas: SketchCanvasSize,
): CanvasPoint
export function pointerToCanvas(
  event: Pick<PointerEvent, 'clientX' | 'clientY'>,
  imageElement: Element,
  canvas: SketchCanvasSize,
): CanvasPoint
export function createOperatorElement(
  value: {
    operatorId: number
    assetId?: number | null
    role?: SketchOperatorRole
    x: number
    y: number
    scale?: number
    rotation?: number
  },
  canvas: SketchCanvasSize,
): OperatorSketchElement
export function createNoteElement(
  value: { text: string; x: number; y: number },
  canvas: SketchCanvasSize,
): NoteSketchElement
export function isSketchDocument(value: unknown): value is SketchDocument
export function cloneSketchDocument(sketch: SketchDocument | null): SketchDocument | null
export function resolveAssetUrl(url: string | null | undefined, backendOrigin?: string): string | null
export function assetContentUrl(assetId: number | null | undefined, backendOrigin?: string): string | null
