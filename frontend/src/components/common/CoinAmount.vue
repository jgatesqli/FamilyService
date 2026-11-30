<script setup>
// A coin amount with the coin icon. plus shows "+5" (a reward); pill gives it a background.
defineProps({
  amount: { type: Number, required: true },
  plus: { type: Boolean, default: false },
  pill: { type: Boolean, default: false },
})
</script>

<template>
  <span class="coin-amount" :class="{ pill }" :title="plus ? `Earns ${amount} coins` : `${amount} coins`">
    <i class="fa-solid fa-coins" />{{ plus && amount > 0 ? '+' : '' }}{{ amount.toLocaleString() }}
  </span>
</template>

<style scoped>
.coin-amount {
  display: inline-flex;
  align-items: center;
  gap: 0.3em;
  font-weight: 600;
  white-space: nowrap;
  color: var(--bs-warning-text-emphasis);
}
.coin-amount i {
  color: #f59f00;
}
.pill {
  padding: 0.15em 0.6em;
  border-radius: 999px;
  background: var(--bs-warning-bg-subtle);
  font-size: 0.85em;
}
</style>
