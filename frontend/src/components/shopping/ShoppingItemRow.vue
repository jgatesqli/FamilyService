<script setup>
import { computed } from 'vue'
import MemberAvatar from '@/components/common/MemberAvatar.vue'
import { useSession } from '@/stores/session'
import { formatQuantity } from '@/utils/quantity'

// One tappable list row: tap anywhere to check off, pencil to edit.
const props = defineProps({ item: { type: Object, required: true } })
const emit = defineEmits(['toggle', 'edit'])

const session = useSession()
const amount = computed(() => [formatQuantity(props.item.quantity), props.item.unit].filter(Boolean).join(' '))
const addedBy = computed(() => session.memberById(props.item.addedByUserId))
</script>

<template>
  <div class="item-row" :class="{ purchased: item.isPurchased }">
    <button type="button" class="toggle-area" :aria-pressed="item.isPurchased" @click="emit('toggle', item)">
      <i class="check" :class="item.isPurchased ? 'fa-solid fa-circle-check' : 'fa-regular fa-circle'" />
      <span class="flex-grow-1 min-w-0">
        <span class="name">{{ item.name }}</span>
        <span v-if="amount" class="amount">{{ amount }}</span>
        <span v-if="item.note" class="note">{{ item.note }}</span>
      </span>
      <i v-if="item.source === 'Generated'" class="fa-solid fa-utensils source" title="From the meal plan" />
      <i v-else-if="item.source === 'Suggestion'" class="fa-solid fa-rotate source" title="Suggested refill" />
      <MemberAvatar v-if="addedBy && !item.isPurchased" :member="addedBy" :size="24" class="d-none d-sm-inline-flex" />
    </button>
    <button type="button" class="edit-btn" aria-label="Edit item" @click="emit('edit', item)"><i class="fa-solid fa-pen" /></button>
  </div>
</template>

<style scoped>
.item-row {
  display: flex;
  align-items: stretch;
  border-bottom: 1px solid var(--bs-border-color-translucent);
}
.toggle-area {
  flex: 1;
  display: flex;
  align-items: center;
  gap: 0.85rem;
  min-height: 56px;
  padding: 0.5rem 0.25rem;
  background: none;
  border: none;
  text-align: left;
  color: inherit;
  min-width: 0;
}
.check {
  font-size: 1.6rem;
  color: var(--bs-secondary-color);
}
.purchased .check {
  color: var(--bs-success);
}
.name {
  font-size: 1.1rem;
  font-weight: 500;
  margin-right: 0.5rem;
}
.amount {
  color: var(--bs-primary-text-emphasis);
  font-weight: 600;
  white-space: nowrap;
}
.note {
  display: block;
  font-size: 0.85rem;
  color: var(--bs-secondary-color);
}
.purchased .name,
.purchased .amount {
  text-decoration: line-through;
  color: var(--bs-secondary-color);
}
.source {
  color: var(--bs-secondary-color);
  font-size: 0.85rem;
}
.edit-btn {
  width: 52px;
  border: none;
  background: none;
  color: var(--bs-secondary-color);
}
.edit-btn:hover {
  color: var(--bs-primary);
}
.min-w-0 {
  min-width: 0;
}
</style>
