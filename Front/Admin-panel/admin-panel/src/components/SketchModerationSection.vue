<script setup>
import { computed, ref, watch } from 'vue'
import SketchCanvas from '@shared/SketchCanvas.vue'
import { API_BASE_URL } from '../api/client.js'
import SketchEditor from './SketchEditor.vue'

const props = defineProps({
  sketch: Object,
  map: Object,
  operators: {
    type: Array,
    default: () => [],
  },
  saveSketch: {
    type: Function,
    required: true,
  },
})

const editing = ref(false)
const saving = ref(false)
const error = ref('')

const layout = computed(() => {
  if (!props.sketch) return null
  const active = props.map?.activeLayout
  return active?.id === props.sketch.layoutId
    ? active
    : { id: props.sketch.layoutId, ...props.sketch.canvas }
})

watch(() => props.sketch, () => {
  editing.value = false
  error.value = ''
})

async function save(sketch) {
  saving.value = true
  error.value = ''
  try {
    await props.saveSketch(sketch)
    editing.value = false
  } catch (reason) {
    error.value = reason instanceof Error ? reason.message : 'Failed to save sketch'
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <section class="space-y-3" aria-label="Sketch moderation">
    <div class="flex items-center justify-between gap-3">
      <div class="text-[10px] font-mono text-[#9CA3AF] uppercase tracking-widest">Sketch</div>
      <button
        v-if="sketch && !editing"
        type="button"
        class="px-3 py-1.5 border border-[#2A2A2E] text-white rounded text-xs hover:border-[#DC2626]"
        @click="editing = true"
      >
        Edit sketch
      </button>
    </div>
    <p v-if="error" class="text-sm text-[#EF4444]" role="alert">{{ error }}</p>
    <template v-if="sketch">
      <SketchEditor
        v-if="editing"
        :sketch="sketch"
        :layout="layout"
        :operators="operators"
        :saving="saving"
        @save="save"
        @cancel="editing = false"
      />
      <SketchCanvas
        v-else
        :sketch="sketch"
        :layout="layout"
        :operators="operators"
        :asset-origin="API_BASE_URL"
      />
      <p class="text-xs text-[#9CA3AF]">
        {{ sketch.elements.length }} element{{ sketch.elements.length === 1 ? '' : 's' }} · Layout {{ sketch.layoutId }} ·
        {{ sketch.canvas.width }}×{{ sketch.canvas.height }} px
      </p>
    </template>
    <p v-else class="text-sm text-[#9CA3AF]">No sketch was submitted.</p>
  </section>
</template>
