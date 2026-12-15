<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import NotificationConsent from '@/components/NotificationConsent.vue'
import { useDraftStore } from '@/stores/draft'
import { useOfflineStore } from '@/stores/offline'
import { useReferenceStore } from '@/stores/reference'
import { useStratsStore } from '@/stores/strats'

const route = useRoute()
const offline = useOfflineStore()
const reference = useReferenceStore()
const strats = useStratsStore()
const draft = useDraftStore()

const menuOpen = ref(false)
const menuRoot = ref<HTMLElement | null>(null)

function closeMenu() {
  menuOpen.value = false
}

function onDocumentPointerDown(event: PointerEvent) {
  if (menuRoot.value && !menuRoot.value.contains(event.target as Node)) closeMenu()
}

function onDocumentKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape') closeMenu()
}

watch(() => route.fullPath, closeMenu)

onMounted(() => {
  document.addEventListener('pointerdown', onDocumentPointerDown)
  document.addEventListener('keydown', onDocumentKeydown)
  offline.init()
  // Restore the persisted draft, then keep persisting every change to it.
  draft.restore()
  draft.$subscribe(() => draft.persist())
  // Preload the library and reference data so narrowing is instant (Rule 6.2).
  // Once reference data is available, drop draft ids that no longer exist.
  void reference.load().then(() => draft.pruneInvalid())
  void strats.load()
})

onBeforeUnmount(() => {
  document.removeEventListener('pointerdown', onDocumentPointerDown)
  document.removeEventListener('keydown', onDocumentKeydown)
})
</script>

<template>
  <header class="app-header">
    <div class="app-header-inner">
      <router-link to="/" class="brand">Map<span class="brand-accent">ify</span></router-link>
      <nav class="nav" aria-label="Main navigation">
        <router-link to="/" class="nav-link">Home</router-link>
        <router-link to="/strats" class="nav-link">Library</router-link>
        <router-link to="/submit" class="nav-link">Submit</router-link>
        <div ref="menuRoot" class="nav-menu">
          <button
            type="button"
            class="nav-menu-button"
            :aria-expanded="menuOpen"
            aria-haspopup="true"
            aria-controls="nav-menu-panel"
            @click="menuOpen = !menuOpen"
          >
            <svg width="16" height="16" viewBox="0 0 16 16" fill="none" aria-hidden="true">
              <path
                d="M2 4h12M2 8h12M2 12h12"
                stroke="currentColor"
                stroke-width="1.6"
                stroke-linecap="square"
              />
            </svg>
            <span>Menu</span>
          </button>
          <div v-if="menuOpen" id="nav-menu-panel" class="nav-menu-panel">
            <router-link to="/offline" class="nav-menu-link" @click="closeMenu">
              Offline
            </router-link>
            <router-link to="/constructor" class="nav-menu-link" @click="closeMenu">
              Constructor
            </router-link>
          </div>
        </div>
      </nav>
    </div>
    <div v-if="!offline.isOnline" class="banner-offline">
      You are offline — only strategies saved on this device are fully available.
    </div>
  </header>

  <main style="flex: 1">
    <RouterView />
  </main>

  <NotificationConsent />
</template>
