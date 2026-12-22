<script setup>
import { computed, ref, watch } from 'vue'
import SketchCanvas from '@shared/SketchCanvas.vue'
import { cloneSketchDocument, createNoteElement, createOperatorElement } from '@shared/sketch.js'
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
const addMenuOpen = ref(false)
const addCategory = ref('operator')
const operatorQuery = ref('')
const newOperatorRole = ref('friendly')
const newNoteText = ref('')

const selectedElement = computed(() =>
  working.value?.elements.find((element) => element.id === selectedId.value) || null,
)

const operatorGroups = computed(() => {
  const query = operatorQuery.value.trim().toLowerCase()
  const matching = props.operators
    .filter((operator) => operator.name.toLowerCase().includes(query))
    .sort((left, right) => left.name.localeCompare(right.name))
  return ['Attack', 'Defense']
    .map((side) => ({ side, operators: matching.filter((operator) => operator.side === side) }))
    .filter((group) => group.operators.length > 0)
})

watch(
  () => props.sketch,
  (sketch) => {
    working.value = cloneSketchDocument(sketch)
    selectedId.value = null
    clearConfirm.value = false
    closeAddMenu()
  },
  { deep: true },
)

function closeAddMenu() {
  addMenuOpen.value = false
  operatorQuery.value = ''
  newNoteText.value = ''
}

function nextPosition() {
  const index = working.value.elements.length
  return {
    x: working.value.canvas.width / 2 + (index % 5) * 32,
    y: working.value.canvas.height / 2 + (Math.floor(index / 5) % 3) * 32,
  }
}

function addOperator(operator) {
  if (!working.value || working.value.elements.length >= 200) return
  const element = createOperatorElement({
    operatorId: operator.id,
    assetId: operator.iconAssetId,
    role: newOperatorRole.value,
    ...nextPosition(),
  }, working.value.canvas)
  working.value.elements.push(element)
  selectedId.value = element.id
  closeAddMenu()
}

function addNote() {
  const text = newNoteText.value.trim()
  if (!working.value || !text || working.value.elements.length >= 200) return
  const element = createNoteElement({ text, ...nextPosition() }, working.value.canvas)
  working.value.elements.push(element)
  selectedId.value = element.id
  closeAddMenu()
}

function moveElement({ id, x, y }) {
  const element = working.value?.elements.find((item) => item.id === id)
  if (element) {
    element.x = x
    element.y = y
  }
}

function scaleSelected(event) {
  if (selectedElement.value?.type !== 'operator') return
  const scale = Number(event.target.value)
  if (Number.isFinite(scale)) selectedElement.value.scale = Math.min(10, Math.max(0.1, scale))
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
  closeAddMenu()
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
        Select an element to edit, resize, or delete it. Drag elements to move them in source-layout pixels.
        Use the zoom controls to inspect details. Mouse-wheel zoom follows the pointer; buttons use the
        last map point or the viewport center. Drag the background with the left mouse button to pan,
        or scroll the enlarged map to inspect other areas.
      </p>

      <div class="relative">
        <button
          type="button"
          class="px-3 py-2 border border-[#2A2A2E] text-white rounded text-xs font-semibold hover:border-[#DC2626] disabled:opacity-50"
          :disabled="working.elements.length >= 200"
          :aria-expanded="addMenuOpen"
          aria-controls="add-sketch-element-menu"
          @click="addMenuOpen ? closeAddMenu() : (addMenuOpen = true)"
        >
          + Add element
        </button>
        <div
          v-if="addMenuOpen"
          id="add-sketch-element-menu"
          class="absolute left-0 top-[calc(100%+0.5rem)] z-20 w-full max-w-sm p-3 bg-[#141416] border border-[#2A2A2E] rounded shadow-xl space-y-3"
        >
          <div class="grid grid-cols-2 gap-1 p-1 bg-[#0B0B0C] rounded" aria-label="Element categories">
            <button
              v-for="category in [{ id: 'operator', label: 'Operators' }, { id: 'note', label: 'Note' }]"
              :key="category.id"
              type="button"
              class="px-3 py-1.5 rounded text-xs"
              :class="addCategory === category.id ? 'bg-[#1C1C1F] text-white' : 'text-[#9CA3AF]'"
              :aria-pressed="addCategory === category.id"
              @click="addCategory = category.id"
            >
              {{ category.label }}
            </button>
          </div>

          <template v-if="addCategory === 'operator'">
            <input
              v-model="operatorQuery"
              type="search"
              class="w-full bg-[#0B0B0C] border border-[#2A2A2E] rounded text-sm text-white px-3 py-2"
              placeholder="Filter operators"
              aria-label="Filter operators"
            />
            <div class="flex items-center gap-1" aria-label="New operator role">
              <button
                v-for="role in ['friendly', 'enemy', 'neutral']"
                :key="role"
                type="button"
                class="px-2.5 py-1 rounded border text-xs capitalize"
                :class="newOperatorRole === role ? 'border-[#DC2626] text-white' : 'border-[#2A2A2E] text-[#9CA3AF]'"
                :aria-pressed="newOperatorRole === role"
                @click="newOperatorRole = role"
              >
                {{ role }}
              </button>
            </div>
            <div class="max-h-56 overflow-y-auto space-y-3">
              <section v-for="group in operatorGroups" :key="group.side">
                <h4 class="text-[10px] font-mono text-[#9CA3AF] uppercase tracking-widest mb-1">{{ group.side }}</h4>
                <button
                  v-for="operator in group.operators"
                  :key="operator.id"
                  type="button"
                  class="w-full flex items-center justify-between px-3 py-2 rounded text-left text-sm text-white hover:bg-[#1C1C1F]"
                  @click="addOperator(operator)"
                >
                  <span>{{ operator.name }}</span>
                  <span v-if="!operator.iconAssetId" class="text-[10px] text-[#9CA3AF]">Initials</span>
                </button>
              </section>
              <p v-if="operatorGroups.length === 0" class="text-xs text-[#9CA3AF] px-1 py-2">
                No operators match this filter.
              </p>
            </div>
          </template>

          <div v-else class="space-y-2">
            <label for="new-moderation-note" class="block text-xs text-white">New note text</label>
            <textarea
              id="new-moderation-note"
              v-model="newNoteText"
              rows="2"
              maxlength="500"
              class="w-full bg-[#0B0B0C] border border-[#2A2A2E] rounded text-sm text-white px-3 py-2"
            ></textarea>
            <button
              type="button"
              class="px-3 py-2 bg-[#DC2626] text-white rounded text-xs font-semibold disabled:opacity-50"
              :disabled="!newNoteText.trim()"
              @click="addNote"
            >
              Add note
            </button>
          </div>
        </div>
      </div>

      <SketchCanvas
        :sketch="working"
        :layout="layout"
        :operators="operators"
        :asset-origin="API_BASE_URL"
        :selected-id="selectedId"
        interactive
        editable
        zoomable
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
        <div v-else class="space-y-2">
          <p class="text-xs text-[#9CA3AF]">
            Position: {{ Math.round(selectedElement.x) }}, {{ Math.round(selectedElement.y) }} ·
            Rotation {{ selectedElement.rotation ?? 0 }}°
          </p>
          <label :for="`moderation-scale-${selectedElement.id}`" class="block text-xs text-white">
            Operator size: {{ Math.round((selectedElement.scale ?? 1) * 100) }}%
          </label>
          <input
            :id="`moderation-scale-${selectedElement.id}`"
            type="range"
            min="0.5"
            max="3"
            step="0.1"
            :value="selectedElement.scale ?? 1"
            class="w-full accent-[#DC2626]"
            aria-label="Selected operator size"
            @input="scaleSelected"
          />
        </div>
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
