<script setup>
const props = defineProps({
  open: Boolean,
  category: Object,
  strats: {
    type: Array,
    default: () => [],
  },
  maps: {
    type: Array,
    default: () => [],
  },
  loading: Boolean,
  error: {
    type: String,
    default: '',
  },
})

defineEmits(['close'])

function mapName(mapId) {
  return props.maps.find((map) => map.id === mapId)?.name || `Map ${mapId}`
}
</script>

<template>
  <div v-if="open">
    <div class="fixed inset-0 z-[100] bg-black/75 backdrop-blur-[2px]" @click="$emit('close')"></div>
    <div class="fixed inset-0 z-[110] flex items-center justify-center p-6 pointer-events-none">
      <section
        role="dialog"
        aria-modal="true"
        aria-labelledby="category-strats-title"
        class="bg-[#141416] border border-[#2A2A2E] rounded shadow-2xl w-full max-w-[760px] max-h-[85vh] flex flex-col animate-slide-up pointer-events-auto"
        @click.stop
      >
        <div class="px-6 py-4 border-b border-[#2A2A2E] flex items-center justify-between shrink-0">
          <div>
            <h2 id="category-strats-title" class="text-white font-bold text-base">Strats using {{ category?.name }}</h2>
            <p class="text-[#9CA3AF] text-xs mt-1">Public strategies assigned to this category</p>
          </div>
          <button
            type="button"
            title="Close"
            aria-label="Close"
            @click="$emit('close')"
            class="w-7 h-7 flex items-center justify-center rounded text-[#9CA3AF] hover:text-white hover:bg-[#1C1C1F] transition-colors"
          >
            <svg class="w-4 h-4" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2.5">
              <path stroke-linecap="round" stroke-linejoin="round" d="M6 18L18 6M6 6l12 12" />
            </svg>
          </button>
        </div>

        <div class="flex-1 min-h-0 overflow-y-auto p-6">
          <div v-if="loading" class="py-12 text-center text-[#9CA3AF]">Loading strats…</div>
          <div v-else-if="error" class="py-12 text-center text-[#EF4444] text-sm">{{ error }}</div>
          <div v-else-if="strats.length === 0" class="py-12 text-center text-[#9CA3AF] text-sm">
            No public strats use this category.
          </div>
          <table v-else class="w-full">
            <thead>
              <tr class="border-b border-[#2A2A2E]">
                <th v-for="heading in ['ID', 'Name', 'Map', 'Actions']" :key="heading" class="text-left text-[10px] text-[#9CA3AF] font-mono tracking-widest uppercase px-3 py-2.5">
                  {{ heading }}
                </th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="strat in strats" :key="strat.id" class="border-b border-[#2A2A2E] last:border-b-0">
                <td class="px-3 py-3 text-[#9CA3AF] text-xs font-mono whitespace-nowrap">STR-{{ strat.id }}</td>
                <td class="px-3 py-3 text-white text-sm font-medium">{{ strat.name }}</td>
                <td class="px-3 py-3 text-[#9CA3AF] text-sm whitespace-nowrap">{{ mapName(strat.mapId) }}</td>
                <td class="px-3 py-3 text-right">
                  <router-link
                    :to="{ name: 'Strat Detail', params: { id: strat.id }, state: { stratName: strat.name } }"
                    class="inline-flex px-3 py-1.5 bg-[#1C1C1F] hover:bg-[#242428] text-[#9CA3AF] hover:text-white text-xs rounded border border-[#2A2A2E] transition-colors"
                    @click="$emit('close')"
                  >
                    View
                  </router-link>
                </td>
              </tr>
            </tbody>
          </table>
        </div>

        <div class="px-6 py-4 border-t border-[#2A2A2E] flex items-center justify-between shrink-0">
          <span class="text-[#9CA3AF] text-xs">{{ strats.length }} {{ strats.length === 1 ? 'strat' : 'strats' }}</span>
          <button
            type="button"
            @click="$emit('close')"
            class="px-4 py-2 bg-[#1C1C1F] hover:bg-[#242428] text-[#9CA3AF] hover:text-white text-sm rounded border border-[#2A2A2E] transition-colors"
          >
            Close
          </button>
        </div>
      </section>
    </div>
  </div>
</template>
