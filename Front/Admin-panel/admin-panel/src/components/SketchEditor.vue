<script setup>
import { computed, ref, watch } from 'vue'
import SketchCanvas from '@shared/SketchCanvas.vue'
import { cloneSketchDocument } from '@shared/sketch.js'
import { API_BASE_URL } from '../api/client.js'

const props = defineProps({
  sketch: Object,
  layout: Object,
  operators: {
    type: Array,
    default: () => [],
  },
  saving: Boolean,
})

const emit = defineEmits(['save', 'cancel'])
const working = ref(cloneSketchDocument(props.sketch))
const selectedId = ref(null)
const clearConfirm = ref(false)

const selectedElement = computed(() =>
  working.value?.elements.find((element) => element.id === selectedId.value) || null,
)

watch(
  () => props.sketch,
  (sketch) => {
    working.value = cloneSketchDocument(sketch)
    selectedId.value = null
    clearConfirm.value = false
  },
  { deep: true },
)

function moveElement({ id, x, y }) {
  const element = working.value?.elements.find((item) => item.id === id)
  if (element) {
    element.x = x
    element.y = y
  }
}

function deleteSelected() {
  if (!working.value || !selectedId.value) return
  working.value.elements = working.value.elements.filter((element) => element.id !== selectedId.value)
  selectedId.value = null
}

function clearSketch() {
  working.value = null
  selectedId.value = null
  clearConfirm.value = false
}

function cancel() {
  working.value = cloneSketchDocument(props.sketch)
  selectedId.value = null
  clearConfirm.value = false
  emit('cancel')
}

function save() {
  emit('save', cloneSketchDocument(working.value))
}
</script>

<template>
  <div class="space-y-4" data-testid="sketch-editor">
    <template v-if="working">
      <p class="text-xs text-[#9CA3AF]">
        Select an element to edit or delete it. Drag elements to move them in source-layout pixels.
      </p>
      <SketchCanvas
        :sketch="working"
        :layout="layout"
        :operators="operators"
        :asset-origin="API_BASE_URL"
        :selected-id="selectedId"
        interactive
        editable
        @element-click="selectedId = $event"
        @move="moveElement"
      />

      <div class="flex flex-wrap gap-2" aria-label="Sketch elements">
        <button
          v-for="element in working.elements"
          :key="element.id"
          type="button"
          class="px-2.5 py-1 rounded border text-xs"
          :class="selectedId === element.id
            ? 'border-[#DC2626] text-white bg-[rgba(220,38,38,0.12)]'
            : 'border-[#2A2A2E] text-[#9CA3AF] hover:text-white'"
          @click="selectedId = element.id"
        >
          {{ element.type === 'note' ? element.text : operators.find((operator) => operator.id === element.operatorId)?.name || 'Operator' }}
        </button>
      </div>

      <div v-if="selectedElement" class="p-4 bg-[#0B0B0C] border border-[#2A2A2E] rounded space-y-3">
        <p class="text-xs text-[#9CA3AF] font-mono">Selected {{ selectedElement.type }} · {{ selectedElement.id }}</p>
        <template v-if="selectedElement.type === 'note'">
          <label :for="`moderation-note-${selectedElement.id}`" class="block text-xs text-white mb-2">Note text</label>
          <textarea
            :id="`moderation-note-${selectedElement.id}`"
            v-model="selectedElement.text"
            rows="3"
            maxlength="500"
            class="w-full bg-[#141416] border border-[#2A2A2E] rounded text-sm text-white px-3 py-2"
          ></textarea>
        </template>
        <p v-else class="text-xs text-[#9CA3AF]">
          Position: {{ Math.round(selectedElement.x) }}, {{ Math.round(selectedElement.y) }} ·
          Scale {{ selectedElement.scale ?? 1 }} · Rotation {{ selectedElement.rotation ?? 0 }}°
        </p>
        <button
          type="button"
          class="px-3 py-2 bg-[rgba(220,38,38,0.12)] border border-[#DC2626] text-[#EF4444] rounded text-xs font-semibold"
          @click="deleteSelected"
        >
          Delete selected element
        </button>
      </div>

      <div v-if="clearConfirm" class="p-3 border border-[#DC2626] rounded bg-[rgba(220,38,38,0.08)]">
        <p class="text-sm text-white mb-3">Clear the whole sketch? This removes every element when saved.</p>
        <div class="flex gap-2">
          <button type="button" class="px-3 py-2 bg-[#DC2626] text-white rounded text-xs" @click="clearSketch">Yes, clear sketch</button>
          <button type="button" class="px-3 py-2 bg-[#1C1C1F] text-[#9CA3AF] rounded text-xs" @click="clearConfirm = false">Keep sketch</button>
        </div>
      </div>
      <button
        v-else
        type="button"
        class="px-3 py-2 border border-[#DC2626] text-[#EF4444] rounded text-xs font-semibold"
        @click="clearConfirm = true"
      >
        Clear whole sketch
      </button>
    </template>

    <div v-else class="p-4 border border-dashed border-[#2A2A2E] rounded text-sm text-[#9CA3AF]">
      The sketch will be cleared when you save.
    </div>

    <div class="flex justify-end gap-2">
      <button
        type="button"
        :disabled="saving"
        class="px-4 py-2 bg-[#1C1C1F] text-[#9CA3AF] rounded text-sm"
        @click="cancel"
      >
        Cancel
      </button>
      <button
        type="button"
        :disabled="saving || (working && working.elements.some((element) => element.type === 'note' && !element.text.trim()))"
        class="px-4 py-2 bg-[#DC2626] text-white rounded text-sm font-semibold disabled:opacity-50"
        @click="save"
      >
        {{ saving ? 'Saving…' : 'Save sketch' }}
      </button>
    </div>
  </div>
</template>
