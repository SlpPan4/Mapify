import { defineStore } from 'pinia'
import {
  clamp,
  cloneSketchDocument,
  createNoteElement,
  createOperatorElement,
  createSketchDocument,
  isSketchDocument,
  type MapLayout,
  type SketchDocument,
  type SketchOperatorRole,
} from '@shared/sketch.js'
import { useReferenceStore } from '@/stores/reference'
import { SIDES, type Operator, type Side } from '@/types'

const STORAGE_KEY = 'mapify.draft'
const DRAFT_VERSION = 2

function asId(value: unknown): number | null {
  return typeof value === 'number' && Number.isInteger(value) && value > 0 ? value : null
}

function asSide(value: unknown): Side | null {
  return SIDES.includes(value as Side) ? (value as Side) : null
}

function asText(value: unknown): string {
  return typeof value === 'string' ? value : ''
}

function asIdList(value: unknown): number[] {
  if (!Array.isArray(value)) return []
  return value.filter((v): v is number => typeof v === 'number' && Number.isInteger(v))
}

export const useDraftStore = defineStore('draft', {
  state: () => ({
    mapId: null as number | null,
    bombsiteId: null as number | null,
    side: null as Side | null,
    sketch: null as SketchDocument | null,
    name: '',
    videoUrl: '',
    description: '',
    categoryIds: [] as number[],
    operatorIds: [] as number[],
    restored: false,
  }),
  actions: {
    persist() {
      try {
        localStorage.setItem(
          STORAGE_KEY,
          JSON.stringify({
            version: DRAFT_VERSION,
            mapId: this.mapId,
            bombsiteId: this.bombsiteId,
            side: this.side,
            sketch: this.sketch,
            name: this.name,
            videoUrl: this.videoUrl,
            description: this.description,
            categoryIds: this.categoryIds,
            operatorIds: this.operatorIds,
          }),
        )
      } catch {
        // Persistence is best-effort when storage is unavailable.
      }
    },
    restore() {
      if (this.restored) return
      this.restored = true
      try {
        const raw = localStorage.getItem(STORAGE_KEY)
        if (!raw) return
        const data = JSON.parse(raw) as Record<string, unknown>
        this.mapId = asId(data.mapId)
        this.bombsiteId = asId(data.bombsiteId)
        this.side = asSide(data.side)
        // Legacy percentage-based operator/note arrays are deliberately discarded.
        this.sketch = isSketchDocument(data.sketch) ? cloneSketchDocument(data.sketch) : null
        this.name = asText(data.name)
        this.videoUrl = asText(data.videoUrl)
        this.description = asText(data.description)
        this.categoryIds = asIdList(data.categoryIds)
        this.operatorIds = asIdList(data.operatorIds)
      } catch {
        // Corrupted draft data is ignored without preventing the app from starting.
      }
    },
    pruneInvalid() {
      const reference = useReferenceStore()
      if (!reference.loaded) return
      const map = reference.mapById(this.mapId)
      if (this.mapId !== null && !map) {
        this.mapId = null
        this.bombsiteId = null
        this.sketch = null
      }
      if (this.bombsiteId !== null && !map?.bombsites.some((b) => b.id === this.bombsiteId)) {
        this.bombsiteId = null
      }
      if (
        this.sketch &&
        (!map?.activeLayout ||
          map.activeLayout.id !== this.sketch.layoutId ||
          map.activeLayout.width !== this.sketch.canvas.width ||
          map.activeLayout.height !== this.sketch.canvas.height)
      ) {
        this.sketch = null
      }
      const sideOfOperator = (id: number) =>
        reference.operators.find((o) => o.id === id)?.side ?? null
      const sideOfCategory = (id: number) =>
        reference.categories.find((c) => c.id === id)?.side ?? null
      const matchesSide = (side: Side | null) =>
        side !== null && (this.side === null || side === this.side)
      this.operatorIds = this.operatorIds.filter((id) => matchesSide(sideOfOperator(id)))
      this.categoryIds = this.categoryIds.filter((id) => matchesSide(sideOfCategory(id)))
      if (this.sketch) {
        const knownOperatorIds = new Set(reference.operators.map((operator) => operator.id))
        this.sketch.elements = this.sketch.elements.filter(
          (element) => element.type !== 'operator' || knownOperatorIds.has(element.operatorId),
        )
      }
      this.persist()
    },
    setMap(mapId: number | null) {
      if (this.mapId !== mapId) {
        this.mapId = mapId
        this.bombsiteId = null
        this.sketch = null
      }
      this.persist()
    },
    setBombsite(bombsiteId: number | null) {
      this.bombsiteId = bombsiteId
      this.persist()
    },
    setSide(side: Side | null) {
      if (this.side === side) return
      this.side = side
      if (side) {
        const reference = useReferenceStore()
        const sideOfOperator = (id: number) =>
          reference.operators.find((o) => o.id === id)?.side ?? null
        const sideOfCategory = (id: number) =>
          reference.categories.find((c) => c.id === id)?.side ?? null
        this.operatorIds = this.operatorIds.filter((id) => sideOfOperator(id) === side)
        this.categoryIds = this.categoryIds.filter((id) => sideOfCategory(id) === side)
      }
      this.persist()
    },
    ensureSketch(layout: MapLayout): SketchDocument {
      if (
        !this.sketch ||
        this.sketch.layoutId !== layout.id ||
        this.sketch.canvas.width !== layout.width ||
        this.sketch.canvas.height !== layout.height
      ) {
        this.sketch = createSketchDocument(layout)
      }
      return this.sketch
    },
    placeOperator(operator: Operator, x: number, y: number, role: SketchOperatorRole) {
      const layout = useReferenceStore().mapById(this.mapId)?.activeLayout
      if (!layout) return false
      const sketch = this.ensureSketch(layout)
      sketch.elements.push(
        createOperatorElement(
          {
            operatorId: operator.id,
            assetId: operator.iconAssetId,
            role,
            x,
            y,
            scale: 1,
            rotation: 0,
          },
          sketch.canvas,
        ),
      )
      this.persist()
      return true
    },
    placeNote(text: string, x: number, y: number) {
      const layout = useReferenceStore().mapById(this.mapId)?.activeLayout
      if (!layout) return false
      const sketch = this.ensureSketch(layout)
      sketch.elements.push(createNoteElement({ text, x, y }, sketch.canvas))
      this.persist()
      return true
    },
    moveSketchElement(id: string, x: number, y: number) {
      const element = this.sketch?.elements.find((item) => item.id === id)
      if (!element || !this.sketch || !Number.isFinite(x) || !Number.isFinite(y)) return
      element.x = clamp(x, 0, this.sketch.canvas.width)
      element.y = clamp(y, 0, this.sketch.canvas.height)
      this.persist()
    },
    setSketchElementScale(id: string, scale: number) {
      const element = this.sketch?.elements.find((item) => item.id === id)
      if (element?.type !== 'operator' || !Number.isFinite(scale)) return
      element.scale = clamp(scale, 0.1, 10)
      this.persist()
    },
    removeSketchElement(id: string) {
      if (!this.sketch) return
      this.sketch.elements = this.sketch.elements.filter((element) => element.id !== id)
      this.persist()
    },
    reset() {
      this.mapId = null
      this.bombsiteId = null
      this.side = null
      this.sketch = null
      this.name = ''
      this.videoUrl = ''
      this.description = ''
      this.categoryIds = []
      this.operatorIds = []
      try {
        localStorage.removeItem(STORAGE_KEY)
      } catch {
        // Best-effort cleanup.
      }
    },
  },
})
