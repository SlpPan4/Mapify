<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import {
  assetContentUrl,
  canvasToScreen,
  pointerToCanvas,
  resolveAssetUrl,
  type CanvasPoint,
  type MapLayout,
  type OperatorSketchElement,
  type SketchDocument,
  type SketchElement,
} from './sketch.js'

interface OperatorMetadata {
  id: number
  name: string
}

const props = withDefaults(
  defineProps<{
    sketch: SketchDocument
    layout?: Partial<MapLayout> | null
    operators?: OperatorMetadata[]
    assetOrigin?: string
    interactive?: boolean
    editable?: boolean
    selectedId?: string | null
    zoomable?: boolean
  }>(),
  {
    layout: null,
    operators: () => [],
    assetOrigin: '',
    interactive: false,
    editable: false,
    selectedId: null,
    zoomable: false,
  },
)

const emit = defineEmits<{
  'canvas-point': [point: CanvasPoint]
  'element-click': [id: string]
  move: [value: { id: string; x: number; y: number }]
  'layout-error': []
}>()

const stage = ref<HTMLElement | null>(null)
const layoutImage = ref<HTMLImageElement | null>(null)
const renderedSize = ref({ width: props.sketch.canvas.width, height: props.sketch.canvas.height })
const zoom = ref(1)
const layoutFailed = ref(false)
const failedAssets = ref(new Set<number>())
let resizeObserver: ResizeObserver | null = null
let dragging: { id: string; pointerId: number } | null = null

const canvas = computed(() => props.sketch.canvas)
const layoutUrl = computed(() => resolveAssetUrl(props.layout?.contentUrl, props.assetOrigin))
const canPlace = computed(() => props.interactive && Boolean(layoutUrl.value) && !layoutFailed.value)
const stageStyle = computed(() => ({
  aspectRatio: `${canvas.value.width} / ${canvas.value.height}`,
  width: `${zoom.value * 100}%`,
}))
const screenRatio = computed(() => renderedSize.value.width / canvas.value.width)

watch(layoutUrl, () => {
  layoutFailed.value = false
  nextTick(updateRenderedSize)
})

watch(zoom, () => nextTick(updateRenderedSize))

onMounted(() => {
  if (stage.value) {
    resizeObserver = new ResizeObserver(updateRenderedSize)
    resizeObserver.observe(stage.value)
  }
  updateRenderedSize()
})

onBeforeUnmount(() => resizeObserver?.disconnect())

function updateRenderedSize() {
  const rect = (layoutImage.value ?? stage.value)?.getBoundingClientRect()
  if (rect && rect.width > 0 && rect.height > 0) {
    renderedSize.value = { width: rect.width, height: rect.height }
  }
}

function operatorById(id: number) {
  return props.operators.find((operator) => operator.id === id)
}

function initials(name: string) {
  return name
    .split(/\s+/)
    .map((part) => part[0] ?? '')
    .join('')
    .slice(0, 2)
    .toUpperCase()
}

function elementStyle(element: SketchElement) {
  const point = canvasToScreen(
    element.x,
    element.y,
    renderedSize.value.width,
    renderedSize.value.height,
    canvas.value,
  )
  const scale = element.type === 'operator' ? (element.scale ?? 1) : 1
  const rotation = element.type === 'operator' ? (element.rotation ?? 0) : 0
  return {
    left: `${point.x}px`,
    top: `${point.y}px`,
    transform: `translate(-50%, -50%) rotate(${rotation}deg) scale(${scale})`,
  }
}

function operatorStyle() {
  return {
    width: `${Math.max(30, 48 * screenRatio.value)}px`,
    height: `${Math.max(30, 48 * screenRatio.value)}px`,
  }
}

function noteStyle() {
  return { fontSize: `${Math.max(10, 14 * screenRatio.value)}px` }
}

function operatorUrl(element: OperatorSketchElement) {
  return assetContentUrl(element.assetId, props.assetOrigin)
}

function showOperatorImage(element: OperatorSketchElement) {
  return Boolean(operatorUrl(element)) && element.assetId != null && !failedAssets.value.has(element.assetId)
}

function onAssetError(assetId: number | null | undefined) {
  if (assetId == null) return
  const next = new Set(failedAssets.value)
  next.add(assetId)
  failedAssets.value = next
}

function changeZoom(delta: number) {
  zoom.value = Math.min(4, Math.max(1, Number((zoom.value + delta).toFixed(2))))
}

function pointFromEvent(event: PointerEvent) {
  const target = layoutImage.value ?? stage.value
  return target ? pointerToCanvas(event, target, canvas.value) : null
}

function onStagePointerDown(event: PointerEvent) {
  if (
    !canPlace.value ||
    event.button !== 0 ||
    dragging ||
    (event.target as HTMLElement).closest('.shared-sketch-element')
  ) return
  const point = pointFromEvent(event)
  if (point) emit('canvas-point', point)
}

function onElementClick(element: SketchElement) {
  if (!props.interactive) return
  emit('element-click', element.id)
}

function startMove(event: PointerEvent, element: SketchElement) {
  if (!props.editable || event.button !== 0) return
  event.preventDefault()
  event.stopPropagation()
  emit('element-click', element.id)
  dragging = { id: element.id, pointerId: event.pointerId }
  ;(event.currentTarget as HTMLElement).setPointerCapture(event.pointerId)
}

function moveElement(event: PointerEvent) {
  if (!dragging || dragging.pointerId !== event.pointerId) return
  const point = pointFromEvent(event)
  if (point) emit('move', { id: dragging.id, ...point })
}

function stopMove(event: PointerEvent) {
  if (dragging?.pointerId === event.pointerId) dragging = null
}
</script>

<template>
  <div class="shared-sketch-shell">
    <div v-if="zoomable" class="shared-sketch-toolbar" aria-label="Map zoom controls">
      <span>Map zoom</span>
      <div class="shared-sketch-zoom-controls">
        <button
          type="button"
          class="shared-sketch-zoom-button"
          aria-label="Zoom out"
          :disabled="zoom <= 1"
          @click="changeZoom(-0.25)"
        >
          −
        </button>
        <output class="shared-sketch-zoom-value" aria-label="Current map zoom">
          {{ Math.round(zoom * 100) }}%
        </output>
        <button
          type="button"
          class="shared-sketch-zoom-button"
          aria-label="Zoom in"
          :disabled="zoom >= 4"
          @click="changeZoom(0.25)"
        >
          +
        </button>
        <button
          type="button"
          class="shared-sketch-zoom-button shared-sketch-zoom-reset"
          aria-label="Reset map zoom"
          :disabled="zoom === 1"
          @click="zoom = 1"
        >
          Reset
        </button>
      </div>
    </div>

    <div class="shared-sketch-viewport">
      <div
        ref="stage"
        class="shared-sketch"
        :class="{ interactive, 'layout-missing': !layoutUrl || layoutFailed }"
        :style="stageStyle"
        :data-canvas-width="canvas.width"
        :data-canvas-height="canvas.height"
        :data-zoom="zoom"
        @pointerdown="onStagePointerDown"
      >
        <img
          v-if="layoutUrl && !layoutFailed"
          ref="layoutImage"
          class="shared-sketch-layout"
          :src="layoutUrl"
          alt="Map layout"
          draggable="false"
          @load="updateRenderedSize"
          @error="layoutFailed = true; emit('layout-error')"
        />
        <div v-else class="shared-sketch-asset-fallback">
          <strong>Layout image unavailable.</strong>
          <span>Saved element positions remain readable on the original canvas.</span>
        </div>

        <button
          v-for="element in sketch.elements"
          :key="element.id"
          type="button"
          class="shared-sketch-element"
          :class="[
            `shared-sketch-${element.type}`,
            element.type === 'operator' ? `role-${element.role ?? 'neutral'}` : '',
            { selected: selectedId === element.id, draggable: editable },
          ]"
          :style="elementStyle(element)"
          :data-element-id="element.id"
          :data-element-type="element.type"
          :data-x="element.x"
          :data-y="element.y"
          :tabindex="interactive ? 0 : -1"
          :aria-label="element.type === 'operator' ? operatorById(element.operatorId)?.name ?? 'Operator' : `Note: ${element.text}`"
          @click.stop="onElementClick(element)"
          @pointerdown="startMove($event, element)"
          @pointermove="moveElement"
          @pointerup="stopMove"
          @pointercancel="stopMove"
        >
          <span
            v-if="element.type === 'operator'"
            class="shared-sketch-operator-token"
            :style="operatorStyle()"
          >
            <img
              v-if="showOperatorImage(element)"
              :src="operatorUrl(element)!"
              :alt="operatorById(element.operatorId)?.name ?? 'Operator'"
              draggable="false"
              @error="onAssetError(element.assetId)"
            />
            <span v-else>{{ initials(operatorById(element.operatorId)?.name ?? '?') }}</span>
          </span>
          <span v-else class="shared-sketch-note-text" :style="noteStyle()">{{ element.text }}</span>
        </button>
      </div>
    </div>
  </div>
</template>

<style scoped>
.shared-sketch-shell {
  width: 100%;
  max-width: 100%;
}

.shared-sketch-toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  margin-bottom: 8px;
  color: var(--muted, #9ca3af);
  font-size: 0.75rem;
}

.shared-sketch-zoom-controls {
  display: flex;
  align-items: center;
  gap: 4px;
}

.shared-sketch-zoom-button {
  min-width: 32px;
  min-height: 32px;
  padding: 4px 8px;
  border: 1px solid var(--border-strong, #3a4148);
  border-radius: 4px;
  background: var(--surface, #141416);
  color: var(--text, #fff);
  cursor: pointer;
}

.shared-sketch-zoom-button:hover:not(:disabled) {
  border-color: var(--accent, #dc2626);
}

.shared-sketch-zoom-button:disabled {
  cursor: default;
  opacity: 0.45;
}

.shared-sketch-zoom-reset {
  margin-left: 4px;
  font-size: 0.75rem;
}

.shared-sketch-zoom-value {
  min-width: 48px;
  color: var(--text, #fff);
  font-variant-numeric: tabular-nums;
  text-align: center;
}

.shared-sketch-viewport {
  width: 100%;
  max-width: 100%;
  overflow: auto;
  overscroll-behavior: contain;
}

.shared-sketch {
  position: relative;
  box-sizing: border-box;
  overflow: hidden;
  border: 1px solid var(--border-strong, #3a4148);
  border-radius: var(--radius-lg, 6px);
  background: var(--surface, #141416);
  touch-action: manipulation;
  user-select: none;
}

.shared-sketch.interactive:not(.layout-missing) {
  cursor: crosshair;
}

.shared-sketch-layout {
  position: absolute;
  inset: 0;
  display: block;
  width: 100%;
  height: 100%;
  object-fit: contain;
  pointer-events: none;
}

.shared-sketch-asset-fallback {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 4px;
  padding: 16px;
  color: var(--muted, #9ca3af);
  text-align: center;
  font-size: 0.85rem;
  pointer-events: none;
}

.shared-sketch-element {
  position: absolute;
  z-index: 2;
  margin: 0;
  padding: 0;
  border: 0;
  background: transparent;
  color: inherit;
  line-height: inherit;
}

.shared-sketch-element.interactive,
.shared-sketch-element.draggable {
  cursor: pointer;
}

.shared-sketch-element.draggable {
  touch-action: none;
}

.shared-sketch-element.selected {
  z-index: 4;
  outline: 2px solid var(--accent, #dc2626);
  outline-offset: 3px;
}

.shared-sketch-operator-token {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  overflow: hidden;
  border: 2px solid #9ca3af;
  border-radius: 4px;
  background: #1b1f23;
  color: #fff;
  font-family: ui-monospace, monospace;
  font-size: 0.75rem;
  font-weight: 800;
  box-shadow: 0 1px 3px rgb(0 0 0 / 55%);
}

.role-friendly .shared-sketch-operator-token {
  border-color: #60a5fa;
}

.role-enemy .shared-sketch-operator-token {
  border-color: #ef4444;
}

.role-neutral .shared-sketch-operator-token {
  border-color: #e8c547;
}

.shared-sketch-operator-token img {
  display: block;
  width: 100%;
  height: 100%;
  object-fit: contain;
  pointer-events: none;
}

.shared-sketch-note-text {
  display: block;
  max-width: 180px;
  padding: 3px 8px;
  border-radius: 2px;
  background: var(--accent, #e8c547);
  color: var(--accent-ink, #17150a);
  font-weight: 700;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
  text-align: left;
  box-shadow: 0 1px 3px rgb(0 0 0 / 35%);
}
</style>
