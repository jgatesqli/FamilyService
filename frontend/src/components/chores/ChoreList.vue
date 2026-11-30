<script setup>
import { computed, onMounted, ref } from 'vue'
import ChoreCard from './ChoreCard.vue'
import ChoreDetailModal from './ChoreDetailModal.vue'
import CoinAmount from '@/components/common/CoinAmount.vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import { useCoins } from '@/stores/coins'
import { useSession } from '@/stores/session'
import { useRealtime } from '@/composables/useRealtime'

// A list of chores, optionally in one column per family member (kitchen screen). Tapping a chore
// opens its details; workflow buttons work in place. Reusable on the dashboard.
const props = defineProps({
  chores: { type: Array, required: true },
  compact: { type: Boolean, default: false },
  groupByMember: { type: Boolean, default: false },
  // When grouping, also show members who have nothing to do.
  showEmptyMembers: { type: Boolean, default: true },
  // Limit which members get a column (ids); defaults to all active members.
  memberIds: { type: Array, default: null },
  emptyText: { type: String, default: 'No chores here.' },
})
const emit = defineEmits(['changed'])

const session = useSession()
const coins = useCoins()
onMounted(coins.load)
useRealtime('coins', coins.load)
const detailId = ref(null)
const detailOpen = ref(false)

function open(chore) {
  detailId.value = chore.id
  detailOpen.value = true
}

const groups = computed(() => {
  const members = session.members.filter((m) => !props.memberIds || props.memberIds.includes(m.id))
  const byMember = new Map(members.map((m) => [m.id, []]))
  const orphans = []
  for (const c of props.chores) {
    if (byMember.has(c.assigneeUserId)) byMember.get(c.assigneeUserId).push(c)
    else if (!props.memberIds) orphans.push(c)
  }
  const list = members
    .map((m) => ({ member: m, chores: byMember.get(m.id) }))
    .filter((g) => props.showEmptyMembers || g.chores.length)
  if (orphans.length) list.push({ member: null, chores: orphans })
  return list
})

function progress(chores) {
  const total = chores.length
  const done = chores.filter((c) => c.status !== 'Assigned').length
  return { total, done, pct: total ? Math.round((done / total) * 100) : 0 }
}
</script>

<template>
  <div>
    <div v-if="groupByMember" class="member-columns">
      <section v-for="g in groups" :key="g.member?.id || 'other'" class="member-column">
        <header class="d-flex align-items-center gap-2 mb-2">
          <MemberAvatar :member="g.member" :size="compact ? 30 : 38" />
          <span class="fw-semibold fs-5 text-truncate">{{ g.member?.name || 'Former members' }}</span>
          <CoinAmount v-if="g.member" :amount="coins.balanceOf(g.member.id)" class="small" />
          <span v-if="g.chores.length" class="ms-auto small text-body-secondary">{{ progress(g.chores).done }}/{{ progress(g.chores).total }}</span>
        </header>
        <div v-if="g.chores.length" class="progress mb-2" role="progressbar" style="height: 6px" :aria-valuenow="progress(g.chores).pct">
          <div class="progress-bar" :style="{ width: progress(g.chores).pct + '%', background: g.member?.color }" />
        </div>
        <div class="d-flex flex-column gap-2">
          <ChoreCard
            v-for="c in g.chores"
            :key="c.id"
            :chore="c"
            :compact="compact"
            :show-assignee="false"
            @open="open"
            @changed="emit('changed', $event)"
          />
          <div v-if="!g.chores.length" class="all-clear small text-body-secondary">
            <i class="fa-solid fa-face-smile me-1" />Nothing to do
          </div>
        </div>
      </section>
    </div>

    <div v-else class="d-flex flex-column gap-2">
      <ChoreCard v-for="c in chores" :key="c.id" :chore="c" :compact="compact" @open="open" @changed="emit('changed', $event)" />
      <div v-if="!chores.length" class="empty-state">
        <i class="fa-solid fa-broom" />
        {{ emptyText }}
      </div>
    </div>

    <ChoreDetailModal v-model="detailOpen" :chore-id="detailId" @changed="emit('changed')" />
  </div>
</template>

<style scoped>
.member-columns {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(280px, 1fr));
  gap: 1rem;
  align-items: start;
}
.member-column {
  background: var(--bs-tertiary-bg);
  border-radius: var(--fo-sketch-radius-alt);
  padding: 0.75rem;
}
.all-clear {
  text-align: center;
  padding: 1rem 0.5rem;
}
</style>
