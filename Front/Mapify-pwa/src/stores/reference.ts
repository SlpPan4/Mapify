import { defineStore } from 'pinia'
import { getReference } from '@/api/client'
import type { Category, MapWithBombsites, Operator, Side } from '@/types'

export const useReferenceStore = defineStore('reference', {
  state: () => ({
    maps: [] as MapWithBombsites[],
    categories: [] as Category[],
    operators: [] as Operator[],
    loading: false,
    loaded: false,
    error: null as string | null,
  }),
  getters: {
    categoriesForSide:
      (state) =>
      (side: Side | null): Category[] =>
        side ? state.categories.filter((c) => c.side === side) : state.categories,
    operatorsForSide:
      (state) =>
      (side: Side | null): Operator[] =>
        side ? state.operators.filter((o) => o.side === side) : state.operators,
    mapById:
      (state) =>
      (id: number | null): MapWithBombsites | undefined =>
        id === null ? undefined : state.maps.find((m) => m.id === id),
  },
  actions: {
    async load(force = false) {
      if (this.loading || (this.loaded && !force)) return
      this.loading = true
      this.error = null
      try {
        const reference = await getReference()
        this.maps = reference.maps
        this.categories = reference.categories
        this.operators = reference.operators
        this.loaded = true
      } catch (e) {
        this.error = e instanceof Error ? e.message : 'Failed to load reference data'
      } finally {
        this.loading = false
      }
    },
  },
})
