<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import OfflineNotice from '@/components/OfflineNotice.vue'
import { useOfflineStore } from '@/stores/offline'
import {
  createTikTokFragmentHandler,
  fragmentLabel,
  getVideoEmbed,
  isTimedVideo,
  normalizeStart,
  TIKTOK_ORIGIN,
  type TikTokFragmentHandler,
  type TikTokPlayerCommand,
} from '@shared/video.js'

const props = defineProps<{
  url: string
  startSec?: number | null
  endSec?: number | null
}>()

const offline = useOfflineStore()
const tiktokIframe = ref<HTMLIFrameElement | null>(null)
const directVideo = ref<HTMLVideoElement | null>(null)
const fragmentMode = ref(true)
const embed = computed(() => getVideoEmbed(props.url, props.startSec, props.endSec))
const timed = computed(() => isTimedVideo(props.startSec, props.endSec))
const label = computed(() => fragmentLabel(props.startSec, props.endSec))
const canToggle = computed(() =>
  timed.value && (embed.value.platform === 'tiktok' || embed.value.platform === 'direct'),
)

let tiktokHandler: TikTokFragmentHandler | null = null
let directAnimationFrame: number | null = null

function sendTikTokCommand(command: TikTokPlayerCommand) {
  tiktokIframe.value?.contentWindow?.postMessage(command, TIKTOK_ORIGIN)
}

function onTikTokMessage(event: MessageEvent) {
  tiktokHandler?.handleMessage(event)
}

function stopDirectLoop() {
  if (directAnimationFrame !== null) cancelAnimationFrame(directAnimationFrame)
  directAnimationFrame = null
}

function runDirectLoop() {
  directAnimationFrame = null
  const video = directVideo.value
  if (!video || !timed.value || !fragmentMode.value || embed.value.platform !== 'direct') return

  if (props.endSec != null && video.currentTime >= props.endSec) {
    video.currentTime = normalizeStart(props.startSec)
  } else if (props.endSec == null && video.ended) {
    video.currentTime = normalizeStart(props.startSec)
    void video.play().catch(() => {})
  }
  directAnimationFrame = requestAnimationFrame(runDirectLoop)
}

function syncDirectLoop() {
  stopDirectLoop()
  if (timed.value && fragmentMode.value && embed.value.platform === 'direct') {
    directAnimationFrame = requestAnimationFrame(runDirectLoop)
  }
}

function onDirectMetadata() {
  if (timed.value && fragmentMode.value && directVideo.value) {
    directVideo.value.currentTime = normalizeStart(props.startSec)
  }
  syncDirectLoop()
}

function toggleFragmentMode() {
  fragmentMode.value = !fragmentMode.value
  tiktokHandler?.setFragmentMode(fragmentMode.value)
  if (embed.value.platform === 'direct') {
    if (fragmentMode.value && directVideo.value) {
      directVideo.value.currentTime = normalizeStart(props.startSec)
    }
    syncDirectLoop()
  }
}

function cleanupTikTok() {
  window.removeEventListener('message', onTikTokMessage)
  tiktokHandler?.dispose()
  tiktokHandler = null
}

watch(
  () => [props.url, props.startSec, props.endSec],
  () => {
    cleanupTikTok()
    stopDirectLoop()
    fragmentMode.value = true
    if (timed.value && embed.value.platform === 'tiktok') {
      tiktokHandler = createTikTokFragmentHandler({
        startSec: props.startSec,
        endSec: props.endSec,
        send: sendTikTokCommand,
      })
      window.addEventListener('message', onTikTokMessage)
    }
    void nextTick(syncDirectLoop)
  },
  { immediate: true, flush: 'post' },
)

onBeforeUnmount(() => {
  cleanupTikTok()
  stopDirectLoop()
})

function withProtocol(url: string): string {
  return /^https?:\/\//i.test(url) ? url : `https://${url}`
}

const host = computed(() => {
  try {
    return new URL(withProtocol(props.url.trim())).hostname.replace(/^www\./, '')
  } catch {
    return 'an external site'
  }
})
</script>

<template>
  <OfflineNotice
    v-if="!offline.isOnline"
    message="The video demonstration needs an internet connection. The written plan below remains available."
  />
  <template v-else>
    <div v-if="canToggle" class="fragment-controls">
      <span v-if="fragmentMode" class="fragment-label">{{ label }}</span>
      <button type="button" class="btn" @click="toggleFragmentMode">
        {{ fragmentMode ? 'Full video' : 'Fragment' }}
      </button>
    </div>
    <div
      v-else-if="timed && (embed.platform === 'youtube' || embed.platform === 'instagram')"
      class="fragment-controls"
    >
      <span class="fragment-label">
        {{ label }}<template v-if="embed.platform === 'instagram'"> — seek manually in Instagram</template>
      </span>
      <a
        v-if="embed.platform === 'youtube'"
        :href="withProtocol(props.url)"
        target="_blank"
        rel="noopener noreferrer"
      >
        Full video
      </a>
    </div>

    <div v-if="embed.kind === 'iframe'" class="video-wrapper">
      <iframe
        :ref="embed.platform === 'tiktok' ? 'tiktokIframe' : undefined"
        :src="embed.src ?? undefined"
        title="Strategy video"
        referrerpolicy="strict-origin-when-cross-origin"
        allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture"
        allowfullscreen
      ></iframe>
    </div>
    <div v-else-if="embed.kind === 'video'" class="video-wrapper">
      <video
        ref="directVideo"
        :src="embed.src ?? undefined"
        controls
        preload="metadata"
        @loadedmetadata="onDirectMetadata"
      ></video>
    </div>
    <div v-else class="video-fallback">
      <span v-if="timed" class="fragment-label">{{ label }}</span>
      <span class="muted">Video hosted on {{ host }}</span>
      <a :href="withProtocol(props.url)" target="_blank" rel="noopener noreferrer" class="btn">
        Watch externally
      </a>
    </div>
  </template>
</template>

<style scoped>
.fragment-controls {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  margin: 12px 0 8px;
  font-size: 0.875rem;
}

.fragment-label {
  color: var(--muted, #a7abb3);
}

.fragment-controls a {
  color: inherit;
}
</style>
