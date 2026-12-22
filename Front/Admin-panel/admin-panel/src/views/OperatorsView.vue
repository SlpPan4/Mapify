<script setup>
import { ref, onMounted } from 'vue'
import SideBadge from '../components/SideBadge.vue'
import OperatorFormModal from '../components/OperatorFormModal.vue'
import { useToast } from '../composables/useToast.js'
import { getOperators, createOperator, updateOperator, deleteOperator } from '../api/operators.js'

const { addToast } = useToast()
const operators = ref([])
const loading = ref(false)
const loadError = ref('')
const saving = ref(false)
const modal = ref({ open: false, mode: 'create', operator: null })

async function loadOperators() {
  loading.value = true
  loadError.value = ''
  try {
    operators.value = await getOperators() || []
  } catch (error) {
    loadError.value = error.message || 'Failed to load operators'
    addToast(loadError.value, 'error')
  } finally {
    loading.value = false
  }
}

async function handleSave(form) {
  saving.value = true
  try {
    if (modal.value.mode === 'create') {
      await createOperator(form)
      addToast('Operator created', 'success')
    } else {
      await updateOperator(modal.value.operator.id, form)
      addToast('Operator updated', 'success')
    }
    modal.value = { open: false, mode: 'create', operator: null }
    await loadOperators()
  } catch (error) {
    addToast(error.message || 'Failed to save operator', 'error')
  } finally {
    saving.value = false
  }
}

async function handleDelete(operator) {
  if (!confirm(`Are you sure you want to delete ${operator.name}?`)) return
  try {
    await deleteOperator(operator.id)
    addToast('Operator deleted', 'success')
    await loadOperators()
  } catch (error) {
    addToast(error.message || 'Failed to delete operator', 'error')
  }
}

async function handleAssetUploaded() {
  const operatorId = modal.value.operator?.id
  await loadOperators()
  if (operatorId) {
    modal.value.operator = operators.value.find((operator) => operator.id === operatorId) || modal.value.operator
  }
  addToast('Operator artwork uploaded', 'success')
}

onMounted(loadOperators)
</script>

<template>
  <div class="animate-fade-in space-y-5">
    <div class="flex items-center justify-between gap-3">
      <p class="text-[#9CA3AF] text-sm">Manage operators available for strategy and submission assignments.</p>
      <button
        @click="modal = { open: true, mode: 'create', operator: null }"
        class="flex items-center gap-2 px-4 py-2 bg-[#DC2626] hover:bg-[#EF4444] text-white text-sm font-semibold rounded transition-colors"
      >
        <svg class="w-3.5 h-3.5" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2.5">
          <path stroke-linecap="round" stroke-linejoin="round" d="M12 4v16m8-8H4" />
        </svg>
        Add Operator
      </button>
    </div>

    <div class="bg-[#1C1C1F] border border-[#2A2A2E] rounded overflow-hidden">
      <div v-if="loading" class="py-16 text-center text-[#9CA3AF]">Loading…</div>
      <div v-else-if="loadError" class="py-16 text-center space-y-4">
        <p class="text-[#EF4444] text-sm">{{ loadError }}</p>
        <button @click="loadOperators" class="px-4 py-2 bg-[#141416] border border-[#2A2A2E] rounded text-white text-sm hover:border-[#DC2626]">Retry</button>
      </div>
      <div v-else-if="operators.length === 0" class="py-16 text-center text-[#9CA3AF] text-sm">No operators found</div>
      <table v-else class="w-full">
        <thead>
          <tr class="border-b border-[#2A2A2E]">
            <th v-for="h in ['ID', 'Name', 'Side', 'Actions']" :key="h" class="text-left text-[10px] text-[#9CA3AF] font-mono tracking-widest uppercase px-5 py-2.5 whitespace-nowrap">
              {{ h }}
            </th>
          </tr>
        </thead>
        <tbody>
          <tr
            v-for="(row, i) in operators"
            :key="row.id"
            class="table-row-hover border-b border-[#2A2A2E] last:border-b-0 transition-colors"
            :class="i % 2 !== 0 ? 'bg-[rgba(255,255,255,0.01)]' : ''"
          >
            <td class="px-5 py-3.5"><span class="text-[#9CA3AF] text-xs font-mono">OP-{{ row.id }}</span></td>
            <td class="px-5 py-3.5"><span class="text-white text-sm font-semibold">{{ row.name }}</span></td>
            <td class="px-5 py-3.5"><SideBadge :side="row.side" /></td>
            <td class="px-5 py-3.5">
              <div class="flex items-center gap-1.5">
                <button
                  @click="modal = { open: true, mode: 'edit', operator: row }"
                  class="w-7 h-7 flex items-center justify-center rounded text-[#9CA3AF] hover:text-white hover:bg-[#141416] border border-transparent hover:border-[#2A2A2E] transition-all"
                  title="Edit"
                >
                  <svg class="w-3.5 h-3.5" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                    <path stroke-linecap="round" stroke-linejoin="round" d="M11 5H6a2 2 0 00-2 2v11a2 2 0 002 2h11a2 2 0 002-2v-5m-1.414-9.414a2 2 0 112.828 2.828L11.828 15H9v-2.828l8.586-8.586z" />
                  </svg>
                </button>
                <button
                  @click="handleDelete(row)"
                  class="w-7 h-7 flex items-center justify-center rounded text-[#DC2626] hover:text-white hover:bg-[#DC2626] border border-transparent hover:border-[#DC2626] transition-all"
                  title="Delete"
                >
                  <svg class="w-3.5 h-3.5" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                    <path stroke-linecap="round" stroke-linejoin="round" d="M19 7l-.867 12.142A2 2 0 0116.138 21H7.862a2 2 0 01-1.995-1.858L5 7m5 4v6m4-6v6m1-10V4a1 1 0 00-1-1h-4a1 1 0 00-1 1v3M4 7h16" />
                  </svg>
                </button>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <OperatorFormModal
      :open="modal.open"
      :mode="modal.mode"
      :operator="modal.operator"
      :saving="saving"
      @close="modal = { open: false, mode: 'create', operator: null }"
      @save="handleSave"
      @asset-uploaded="handleAssetUploaded"
    />
  </div>
</template>
