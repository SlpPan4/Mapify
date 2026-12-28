import type { MapLayout, SketchDocument } from '@shared/sketch.js'

export type { MapLayout, SketchDocument } from '@shared/sketch.js'
export type {
  NoteSketchElement,
  OperatorSketchElement,
  SketchElement,
  SketchOperatorRole,
} from '@shared/sketch.js'

export type Side = 'Attack' | 'Defense'

export const SIDES: Side[] = ['Attack', 'Defense']

export interface GameMap {
  id: number
  name: string
}

export interface Bombsite {
  id: number
  mapId: number
  name: string
}

export interface MapWithBombsites extends GameMap {
  bombsites: Bombsite[]
  activeLayout: MapLayout | null
}

export interface ReferenceData {
  maps: MapWithBombsites[]
  categories: Category[]
  operators: Operator[]
}

export interface Category {
  id: number
  name: string
  side: Side
}

export interface Operator {
  id: number
  name: string
  side: Side
  iconAssetId: number | null
  gadgetAssetId: number | null
  iconUrl: string | null
  gadgetIconUrl: string | null
}

export interface StratSummary {
  id: number
  name: string
  videoUrl: string | null
  startSec?: number | null
  endSec?: number | null
  description: string
  map: GameMap
  bombsite: Bombsite | null
  side: Side | null
  sketch?: SketchDocument | null
  categories: Category[]
  operators: Operator[]
}

export interface StratDetail {
  id: number
  name: string
  videoUrl: string | null
  startSec?: number | null
  endSec?: number | null
  description: string
  map: GameMap
  bombsite: Bombsite | null
  side: Side | null
  sketch: SketchDocument | null
  categories: Category[]
  operators: Operator[]
}

export interface ApiResponse<T> {
  status: number
  data: T | null
  message: string | null
  error: string | null
}

export interface StratSubmissionPayload {
  name: string
  videoUrl: string | null
  mapId: number
  bombsiteId: number | null
  description: string
  side: Side
  categoryIds: number[]
  operatorIds: number[]
  sketch: SketchDocument | null
}

export interface CategorySubmissionPayload {
  name: string
  side: Side
}
