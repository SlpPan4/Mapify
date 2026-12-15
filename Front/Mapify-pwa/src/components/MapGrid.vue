<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useFiltersStore } from '@/stores/filters'
import { useReferenceStore } from '@/stores/reference'
import { useStratsStore } from '@/stores/strats'
import { useVibration } from '@/composables/useVibration'
import type { MapWithBombsites } from '@/types'

const emit = defineEmits<{
  selected: [mapId: number]
}>()

const filters = useFiltersStore()
const reference = useReferenceStore()
const strats = useStratsStore()
const { pulse } = useVibration()

// Only meaningful while a map is selected; Clear all sets mapId to null,
// which reveals the full grid again automatically.
const gridExpanded = ref(false)

const selectedMap = computed(() => reference.mapById(filters.mapId))

const countsByMapId = computed(() => {
  const counts = new Map<number, number>()
  for (const strat of strats.summaries) {
    counts.set(strat.map.id, (counts.get(strat.map.id) ?? 0) + 1)
  }
  return counts
})

// Until summaries finish loading, keep the neutral alphabetical order and hide
// counts rather than flashing "0 strategies" and re-sorting empty maps first.
const orderedMaps = computed<MapWithBombsites[]>(() => {
  const maps = [...reference.maps]
  if (!strats.loaded) {
    return maps.sort((a, b) => a.name.localeCompare(b.name))
  }
  return maps.sort((a, b) => {
    const aEmpty = (countsByMapId.value.get(a.id) ?? 0) === 0 ? 1 : 0
    const bEmpty = (countsByMapId.value.get(b.id) ?? 0) === 0 ? 1 : 0
    return aEmpty - bEmpty || a.name.localeCompare(b.name)
  })
})

function countFor(mapId: number): number {
  return countsByMapId.value.get(mapId) ?? 0
}

function formatStratCount(count: number): string {
  return count === 1 ? '1 strategy' : `${count} strategies`
}

watch(
  () => filters.mapId,
  (mapId) => {
    if (mapId === null) gridExpanded.value = false
  },
)

function pickMap(mapId: number) {
  pulse()
  const nextId = filters.mapId === mapId ? null : mapId
  filters.setMap(nextId)
  gridExpanded.value = false
  if (nextId !== null) emit('selected', nextId)
}
</script>

<template>
  <div v-if="selectedMap && !gridExpanded" class="map-selected">
    <div class="map-selected-info">
      <span class="map-selected-name">{{ selectedMap.name }}</span>
      <span v-if="strats.loaded" class="map-selected-count">
        {{ formatStratCount(countFor(selectedMap.id)) }}
      </span>
    </div>
    <button type="button" class="btn" @click="gridExpanded = true">Change map</button>
  </div>

  <div v-else class="map-grid">
    <button
      v-for="map in orderedMaps"
      :key="map.id"
      type="button"
      class="map-tile"
      :class="{ active: filters.mapId === map.id }"
      @click="pickMap(map.id)"
    >
      <span class="map-tile-name">{{ map.name }}</span>
      <span v-if="strats.loaded" class="map-tile-count" :class="{ empty: countFor(map.id) === 0 }">
        {{ formatStratCount(countFor(map.id)) }}
      </span>
    </button>
  </div>
</template>
