<script setup>
import { computed, ref, watch } from 'vue'
import { resolveApiAssetUrl } from '../api/client.js'

const props = defineProps({
  label: {
    type: String,
    required: true,
  },
  currentUrl: String,
  fallback: {
    type: String,
    default: 'No artwork',
  },
  upload: {
    type: Function,
    required: true,
  },
})

const emit = defineEmits(['uploaded'])
const uploading = ref(false)
const progress = ref(0)
const error = ref('')
const success = ref('')
const imageFailed = ref(false)
const input = ref(null)
const resolvedUrl = computed(() => resolveApiAssetUrl(props.currentUrl))

watch(resolvedUrl, () => {
  imageFailed.value = false
})

async function uploadFile(event) {
  const file = event.target.files?.[0]
  if (!file || uploading.value) return
  uploading.value = true
  progress.value = 0
  error.value = ''
  success.value = ''
  try {
    const result = await props.upload(file, (value) => {
      progress.value = value
    })
    progress.value = 100
    success.value = 'Upload complete.'
    emit('uploaded', result)
  } catch (reason) {
    error.value = reason instanceof Error ? reason.message : 'Upload failed.'
  } finally {
    uploading.value = false
    if (input.value) input.value.value = ''
  }
}
</script>

<template>
  <div class="asset-upload-field space-y-2">
    <div v-if="currentUrl" class="flex items-center gap-3">
      <img
        v-if="resolvedUrl && !imageFailed"
        :src="resolvedUrl"
        :alt="label"
        class="w-16 h-12 object-contain bg-[#0B0B0C] border border-[#2A2A2E] rounded"
        @error="imageFailed = true"
      />
      <span v-else class="text-xs text-[#9CA3AF]">{{ fallback }}</span>
    </div>
    <div>
      <label class="block text-[10px] font-mono text-[#9CA3AF] uppercase tracking-widest mb-1">{{ label }}</label>
      <input
        ref="input"
        type="file"
        accept="image/png,image/jpeg,image/webp"
        :aria-label="label"
        :disabled="uploading"
        class="block w-full max-w-xs text-xs text-[#9CA3AF] file:mr-3 file:px-3 file:py-1.5 file:bg-[#1C1C1F] file:border file:border-[#2A2A2E] file:rounded file:text-white"
        @change="uploadFile"
      />
    </div>
    <div v-if="uploading" class="flex items-center gap-2" role="status">
      <progress class="w-32 h-2" max="100" :value="progress"></progress>
      <span class="text-xs text-[#9CA3AF]">Uploading… {{ progress }}%</span>
    </div>
    <p v-if="success" class="text-xs text-[#4ADE80]" role="status">{{ success }}</p>
    <p v-if="error" class="text-xs text-[#EF4444]" role="alert">{{ error }}</p>
  </div>
</template>
