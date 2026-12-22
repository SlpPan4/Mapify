<script setup lang="ts">
import { onMounted } from 'vue'
import SubmissionForm from '@/components/SubmissionForm.vue'
import { useReferenceStore } from '@/stores/reference'

const reference = useReferenceStore()

onMounted(() => {
  void reference.load()
})
</script>

<template>
  <div class="container">
    <h1 class="page-title">Submit for review</h1>
    <p class="page-subtitle">
      Share a strategy or propose a category. Submissions appear publicly after moderator
      approval.
    </p>

    <section class="card">
      <h2 style="margin-top: 0">Need a tactical sketch?</h2>
      <p class="muted">
        Place operator icons and notes on an official map layout before submitting your strategy.
      </p>
      <router-link to="/constructor" class="btn btn-primary">Open strategy constructor</router-link>
    </section>

    <div v-if="reference.error" class="form-error">
      {{ reference.error }}
      <button type="button" class="btn" style="margin-left: 10px" @click="reference.load(true)">
        Retry
      </button>
    </div>

    <SubmissionForm v-else mode="both" />
  </div>
</template>
