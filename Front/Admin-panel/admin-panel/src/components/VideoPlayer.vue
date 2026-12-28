<script setup>
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import {
  createTikTokFragmentHandler,
  fragmentLabel,
  getVideoEmbed,
  isTimedVideo,
  normalizeStart,
  TIKTOK_ORIGIN,
} from '@shared/video.js'

const props = defineProps({
  url: {
    type: String,
    required: true,
  },
  startSec: {
    type: Number,
    default: null,
  },
  endSec: {
    type: Number,
    default: null,
  },
})

const tiktokIframe = ref(null)
const directVideo = ref(null)
const fragmentMode = ref(true)
const embed = computed(() => getVideoEmbed(props.url, props.startSec, props.endSec))
const timed = computed(() => isTimedVideo(props.startSec, props.endSec))
const label = computed(() => fragmentLabel(props.startSec, props.endSec))
const canToggle = computed(() =>
  timed.value && (embed.value.platform === 'tiktok' || embed.value.platform === 'direct'),
)

let tiktokHandler = null
let directAnimationFrame = null

function sendTikTokCommand(command) {
  tiktokIframe.value?.contentWindow?.postMessage(command, TIKTOK_ORIGIN)
}

function onTikTokMessage(event) {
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
</script>

<template>
  <div class="w-full rounded overflow-hidden border border-[#2A2A2E] bg-[#0B0B0C]">
    <div v-if="canToggle" class="flex items-center justify-between gap-3 px-3 py-2 text-xs text-[#9CA3AF]">
      <span v-if="fragmentMode" class="fragment-label">{{ label }}</span>
      <button
        type="button"
        class="ml-auto px-2.5 py-1 rounded border border-[#2A2A2E] hover:text-white hover:border-[#DC2626]"
        @click="toggleFragmentMode"
      >
        {{ fragmentMode ? 'Full video' : 'Fragment' }}
      </button>
    </div>
    <div
      v-else-if="timed && (embed.platform === 'youtube' || embed.platform === 'instagram')"
      class="flex items-center justify-between gap-3 px-3 py-2 text-xs text-[#9CA3AF]"
    >
      <span class="fragment-label">
        {{ label }}<template v-if="embed.platform === 'instagram'"> — seek manually in Instagram</template>
      </span>
      <a
        v-if="embed.platform === 'youtube'"
        :href="url"
        target="_blank"
        rel="noopener noreferrer"
        class="text-[#60A5FA] hover:text-blue-300"
      >
        Full video
      </a>
    </div>

    <div v-if="embed.kind === 'iframe' && embed.platform === 'youtube'" class="relative w-full aspect-video">
      <iframe
        :src="embed.src"
        class="absolute inset-0 w-full h-full"
        frameborder="0"
        allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture"
        allowfullscreen
      ></iframe>
    </div>

    <div v-else-if="embed.kind === 'iframe' && embed.platform === 'tiktok'" class="relative w-full min-h-[500px]">
      <iframe
        ref="tiktokIframe"
        :src="embed.src"
        class="absolute inset-0 w-full h-full"
        frameborder="0"
        allow="fullscreen"
        scrolling="no"
      ></iframe>
    </div>

    <div v-else-if="embed.kind === 'iframe' && embed.platform === 'instagram'" class="relative w-full min-h-[500px]">
      <iframe
        :src="embed.src"
        class="absolute inset-0 w-full h-full"
        frameborder="0"
        scrolling="no"
        allowtransparency="true"
      ></iframe>
    </div>

    <div v-else-if="embed.kind === 'video'" class="relative w-full aspect-video">
      <video
        ref="directVideo"
        :src="embed.src"
        controls
        preload="metadata"
        class="absolute inset-0 w-full h-full"
        @loadedmetadata="onDirectMetadata"
      ></video>
    </div>

    <div v-else class="flex flex-col items-center justify-center py-12 px-4 text-center gap-3">
      <span v-if="timed" class="fragment-label text-sm text-[#9CA3AF]">{{ label }}</span>
      <div class="w-12 h-12 rounded-full bg-[rgba(220,38,38,0.15)] flex items-center justify-center">
        <svg class="w-6 h-6 text-[#DC2626]" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
          <path stroke-linecap="round" stroke-linejoin="round" d="M15 10l4.553-2.276A1 1 0 0121 8.618v6.764a1 1 0 01-1.447.894L15 14M3 8a2 2 0 012-2h8a2 2 0 012 2v8a2 2 0 01-2 2H5a2 2 0 01-2-2V8z" />
        </svg>
      </div>
      <p class="text-[#9CA3AF] text-sm">Unsupported video URL</p>
      <a
        :href="url"
        target="_blank"
        rel="noopener noreferrer"
        class="text-[#60A5FA] text-xs hover:text-blue-300 transition-colors truncate max-w-full"
      >
        {{ url }}
      </a>
    </div>
  </div>
</template>
