<script setup>
import { computed } from 'vue'
import CoinAmount from '@/components/common/CoinAmount.vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import { useSession } from '@/stores/session'
import { formatTime } from '@/utils/format'

// Chores card for the one-day view (shown below the day's events).
const props = defineProps({
  chores: { type: Array, default: () => [] },
})

const session = useSession()

const STATUS = {
  Assigned: { label: 'To do', cls: 'text-bg-secondary', icon: 'fa-regular fa-circle' },
  Completed: { label: 'Done — needs check', cls: 'text-bg-warning', icon: 'fa-solid fa-hourglass-half' },
  Verified: { label: 'Verified', cls: 'text-bg-success', icon: 'fa-solid fa-circle-check' },
}

const sortedChores = computed(() =>
  [...props.chores].sort((a, b) => (a.status === 'Verified') - (b.status === 'Verified') || (a.dueTime || '99').localeCompare(b.dueTime || '99')),
)
</script>

<template>
  <section class="fo-card">
    <div class="d-flex justify-content-between align-items-center">
      <div class="fo-section-title mb-0"><i class="fa-solid fa-broom me-1" /> Chores</div>
      <RouterLink :to="{ name: 'chores' }" class="small">All chores</RouterLink>
    </div>
    <div v-if="!sortedChores.length" class="text-body-secondary small mt-2">No chores due.</div>
    <ul v-else class="list-unstyled mb-0 mt-2">
      <li v-for="c in sortedChores" :key="c.id" class="d-flex align-items-center gap-2 py-1" :class="{ 'opacity-50': c.status === 'Verified' }">
        <MemberAvatar :member="session.memberById(c.assigneeUserId)" :size="30" />
        <div class="flex-grow-1 min-w-0">
          <div class="fw-semibold text-truncate" :class="{ 'text-decoration-line-through': c.status === 'Verified' }">{{ c.title }}</div>
          <div class="small" :class="c.isOverdue ? 'text-danger' : 'text-body-secondary'">
            <span v-if="c.isOverdue"><i class="fa-solid fa-triangle-exclamation me-1" />Overdue</span>
            <span v-else-if="c.dueTime">Due {{ formatTime(c.dueTime) }}</span>
          </div>
        </div>
        <CoinAmount v-if="c.coins" :amount="c.coins" plus pill />
        <span class="badge" :class="STATUS[c.status]?.cls || 'text-bg-secondary'" :title="STATUS[c.status]?.label">
          <i :class="STATUS[c.status]?.icon" />
        </span>
      </li>
    </ul>
  </section>
</template>

<style scoped>
.min-w-0 {
  min-width: 0;
}
</style>
