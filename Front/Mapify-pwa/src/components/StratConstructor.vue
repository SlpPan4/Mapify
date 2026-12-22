<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import SketchCanvas from '@shared/SketchCanvas.vue'
import { createSketchDocument, resolveAssetUrl, type CanvasPoint, type SketchOperatorRole } from '@shared/sketch.js'
import { useDraftStore } from '@/stores/draft'
import { useReferenceStore } from '@/stores/reference'
import { SIDES, type Operator, type Side } from '@/types'

const emit = defineEmits<{
  done: []
}>()

const draft = useDraftStore()
const reference = useReferenceStore()
const step = ref(draft.mapId === null ? 1 : draft.bombsiteId === null ? 2 : 3)
const steps = ['Map', 'Bombsite', 'Sketch']
const selectedMap = computed(() => reference.mapById(draft.mapId))
const layout = computed(() => selectedMap.value?.activeLayout ?? null)
const bombsites = computed(() => selectedMap.value?.bombsites ?? [])
const canvasSketch = computed(() =>
  draft.sketch ?? (layout.value ? createSketchDocument(layout.value) : null),
)

type Tool = { type: 'operator'; operatorId: number } | { type: 'note' } | null
const selectedTool = ref<Tool>(null)
const selectedRole = ref<SketchOperatorRole>('friendly')
const selectedElementId = ref<string | null>(null)
const pendingNote = ref<{ x: number; y: number; text: string } | null>(null)
const layoutError = ref(false)
const selectedElement = computed(() =>
  draft.sketch?.elements.find((element) => element.id === selectedElementId.value) ?? null,
)
const selectedElementName = computed(() => {
  const element = selectedElement.value
  if (!element) return ''
  return element.type === 'operator'
    ? reference.operators.find((operator) => operator.id === element.operatorId)?.name ?? 'Operator'
    : 'Note'
})

watch(() => draft.mapId, () => {
  selectedTool.value = null
  selectedElementId.value = null
  pendingNote.value = null
  layoutError.value = false
})

function pickMap(mapId: number) {
  draft.setMap(mapId)
  step.value = 2
}

function pickBombsite(bombsiteId: number) {
  draft.setBombsite(bombsiteId)
  step.value = 3
}

function pickSide(side: Side) {
  draft.setSide(side)
}

function pickOperator(operator: Operator) {
  selectedElementId.value = null
  selectedTool.value =
    selectedTool.value?.type === 'operator' && selectedTool.value.operatorId === operator.id
      ? null
      : { type: 'operator', operatorId: operator.id }
}

function pickNoteTool() {
  selectedElementId.value = null
  selectedTool.value = selectedTool.value?.type === 'note' ? null : { type: 'note' }
}

function initials(name: string): string {
  return name
    .split(/\s+/)
    .map((part) => part[0] ?? '')
    .join('')
    .slice(0, 2)
    .toUpperCase()
}

function onCanvasPoint(point: CanvasPoint) {
  if (!selectedTool.value || !draft.side) return
  selectedElementId.value = null
  if (selectedTool.value.type === 'operator') {
    const tool = selectedTool.value
    const operator = reference.operators.find((item) => item.id === tool.operatorId)
    if (operator && draft.placeOperator(operator, point.x, point.y, selectedRole.value)) {
      selectedElementId.value = draft.sketch?.elements.at(-1)?.id ?? null
    }
  } else {
    pendingNote.value = { ...point, text: '' }
  }
}

function commitNote() {
  if (!pendingNote.value) return
  const text = pendingNote.value.text.trim()
  if (text && draft.placeNote(text, pendingNote.value.x, pendingNote.value.y)) {
    selectedElementId.value = draft.sketch?.elements.at(-1)?.id ?? null
  }
  pendingNote.value = null
}

function selectElement(id: string) {
  selectedTool.value = null
  pendingNote.value = null
  selectedElementId.value = id
}

function moveElement({ id, x, y }: CanvasPoint & { id: string }) {
  draft.moveSketchElement(id, x, y)
}

function scaleSelected(event: Event) {
  if (!selectedElementId.value) return
  const scale = Number((event.target as HTMLInputElement).value)
  draft.setSketchElementScale(selectedElementId.value, scale)
}

function deleteSelected() {
  if (!selectedElementId.value) return
  draft.removeSketchElement(selectedElementId.value)
  selectedElementId.value = null
}
</script>

<template>
  <div>
    <div class="wizard-steps">
      <span
        v-for="(label, index) in steps"
        :key="label"
        class="wizard-step"
        :class="{ current: step === index + 1 }"
      >
        {{ index + 1 }}. {{ label }}
      </span>
    </div>

    <div v-if="step === 1">
      <p class="muted">Pick the official map your strategy is played on.</p>
      <div class="map-grid">
        <button
          v-for="map in reference.maps"
          :key="map.id"
          type="button"
          class="map-tile"
          :class="{ active: draft.mapId === map.id }"
          @click="pickMap(map.id)"
        >
          {{ map.name }}
        </button>
      </div>
    </div>

    <div v-else-if="step === 2">
      <p class="muted">
        Pick the bombsite on <strong>{{ selectedMap?.name }}</strong> the strategy applies to.
      </p>
      <div class="map-grid">
        <button
          v-for="site in bombsites"
          :key="site.id"
          type="button"
          class="map-tile"
          @click="pickBombsite(site.id)"
        >
          {{ site.name }}
        </button>
      </div>
      <button type="button" class="btn btn-ghost" @click="step = 1">Back to maps</button>
    </div>

    <div v-else>
      <p class="muted">
        Sketch on <strong>{{ selectedMap?.name }}</strong> —
        <strong>{{ selectedMap?.bombsites.find((s) => s.id === draft.bombsiteId)?.name }}</strong>.
        Choose the strategy side, then select a tool and tap the layout. Select a placed item to drag,
        resize, or delete it. Mouse-wheel zoom follows the pointer; zoom buttons use the last map point.
        Drag the background with the left mouse button to pan while zoomed.
      </p>

      <div class="filter-group" style="max-width: 260px; margin-bottom: 12px">
        <label id="draft-side-label">Strategy side</label>
        <div class="side-toggle" role="group" aria-labelledby="draft-side-label">
          <button
            v-for="side in SIDES"
            :key="side"
            type="button"
            :class="draft.side === side ? `active-${side.toLowerCase()}` : ''"
            @click="pickSide(side)"
          >
            {{ side }}
          </button>
        </div>
      </div>

      <template v-if="draft.side">
        <div v-if="!layout" class="empty-state" data-testid="missing-layout">
          Layout for this map is not available yet. You can continue with a sketch-less submission.
        </div>
        <template v-else>
          <p class="muted sketch-help">
            Sketch operators are visual elements only. They can belong to either side and never change
            the strategy's filter operators.
          </p>
          <div class="palette" aria-label="Sketch operators">
            <button
              v-for="operator in reference.operators"
              :key="operator.id"
              type="button"
              class="op-badge palette-operator"
              :class="[
                operator.side.toLowerCase(),
                {
                  selected:
                    selectedTool?.type === 'operator' && selectedTool.operatorId === operator.id,
                },
              ]"
              :title="operator.name"
              :aria-label="`Place ${operator.name}`"
              @click="pickOperator(operator)"
            >
              <img
                v-if="operator.iconUrl"
                :src="resolveAssetUrl(operator.iconUrl)!"
                :alt="operator.name"
                class="palette-icon"
              />
              <span v-else>{{ initials(operator.name) }}</span>
            </button>
            <button
              type="button"
              class="btn"
              :class="{ selected: selectedTool?.type === 'note' }"
              style="padding: 2px 12px; font-size: 0.8rem"
              @click="pickNoteTool"
            >
              + Note
            </button>
          </div>

          <div class="filter-group" style="max-width: 360px; margin-bottom: 12px">
            <label id="sketch-role-label">Operator role on the sketch</label>
            <div class="side-toggle" role="group" aria-labelledby="sketch-role-label">
              <button
                v-for="role in ['friendly', 'enemy', 'neutral'] as const"
                :key="role"
                type="button"
                :class="{ selected: selectedRole === role }"
                :aria-pressed="selectedRole === role"
                @click="selectedRole = role"
              >
                {{ role }}
              </button>
            </div>
          </div>

          <div v-if="layoutError" class="form-error">
            The layout image could not be loaded. Drawing is disabled; you can continue without a sketch.
          </div>
          <SketchCanvas
            v-if="canvasSketch"
            :sketch="canvasSketch"
            :layout="layout"
            :operators="reference.operators"
            :selected-id="selectedElementId"
            interactive
            editable
            zoomable
            @canvas-point="onCanvasPoint"
            @element-click="selectElement"
            @move="moveElement"
            @layout-error="layoutError = true"
          />

          <div v-if="selectedElement" class="selected-element-panel" data-testid="selected-sketch-element">
            <div class="selected-element-header">
              <div>
                <strong>Selected: {{ selectedElementName }}</strong>
                <p class="muted">Drag the element on the map to change its position.</p>
              </div>
              <button type="button" class="btn btn-ghost delete-selected-button" @click="deleteSelected">
                Delete selected element
              </button>
            </div>
            <div v-if="selectedElement.type === 'operator'" class="selected-element-scale">
              <label for="selected-operator-scale">
                Operator size: {{ Math.round((selectedElement.scale ?? 1) * 100) }}%
              </label>
              <input
                id="selected-operator-scale"
                type="range"
                min="0.5"
                max="3"
                step="0.1"
                :value="selectedElement.scale ?? 1"
                aria-label="Selected operator size"
                @input="scaleSelected"
              />
            </div>
            <p v-else class="selected-note-text">{{ selectedElement.text }}</p>
          </div>

          <div v-if="pendingNote" class="form-field" style="margin-top: 12px">
            <label for="note-text">Note text</label>
            <input
              id="note-text"
              v-model="pendingNote.text"
              class="input"
              type="text"
              maxlength="500"
              placeholder="e.g. rush through balcony"
              @keyup.enter="commitNote"
            />
            <div style="margin-top: 8px; display: flex; gap: 8px">
              <button type="button" class="btn btn-primary" @click="commitNote">Place note</button>
              <button type="button" class="btn btn-ghost" @click="pendingNote = null">Cancel</button>
            </div>
          </div>
        </template>

        <div style="margin-top: 16px; display: flex; gap: 10px; flex-wrap: wrap">
          <button type="button" class="btn btn-ghost" @click="step = 2">Back to bombsites</button>
          <button type="button" class="btn btn-primary" @click="emit('done')">
            Continue to submission
          </button>
        </div>
      </template>
      <p v-else class="muted">Pick a side to unlock the constructor.</p>
    </div>
  </div>
</template>

<style scoped>
.selected-element-panel {
  margin-top: 12px;
  padding: 12px;
  border: 1px solid var(--border-strong);
  border-radius: var(--radius-lg);
  background: var(--surface);
}

.selected-element-header {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
}

.selected-element-header p {
  margin: 4px 0 0;
  font-size: 0.8rem;
}

.delete-selected-button {
  flex-shrink: 0;
  border-color: var(--accent);
  color: var(--accent-hover);
}

.selected-element-scale {
  display: grid;
  gap: 8px;
  margin-top: 12px;
}

.selected-element-scale input {
  width: 100%;
  accent-color: var(--accent);
}

.selected-note-text {
  margin: 12px 0 0;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}

@media (max-width: 560px) {
  .selected-element-header {
    flex-direction: column;
  }
}
</style>
