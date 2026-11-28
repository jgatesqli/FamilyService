<script setup>
import { computed } from 'vue'

const props = defineProps({ recipe: { type: Object, required: true } })
const emit = defineEmits(['toggle-favorite', 'category'])

const totalMinutes = computed(() => (props.recipe.prepMinutes || 0) + (props.recipe.cookMinutes || 0))
</script>

<template>
  <div class="recipe-card fo-card p-0 h-100 d-flex flex-column">
    <RouterLink :to="{ name: 'recipe', params: { id: recipe.id } }" class="photo-link">
      <img v-if="recipe.photoUrl" :src="recipe.photoUrl" :alt="recipe.name" class="photo" loading="lazy" />
      <div v-else class="photo placeholder"><i class="fa-solid fa-utensils" /></div>
    </RouterLink>
    <button
      type="button"
      class="fav-btn"
      :class="{ active: recipe.isFavorite }"
      :aria-label="recipe.isFavorite ? 'Remove from favorites' : 'Add to favorites'"
      @click="emit('toggle-favorite', recipe)"
    >
      <i :class="recipe.isFavorite ? 'fa-solid fa-star' : 'fa-regular fa-star'" />
    </button>
    <div class="p-3 d-flex flex-column flex-grow-1">
      <RouterLink :to="{ name: 'recipe', params: { id: recipe.id } }" class="fw-semibold fs-5 text-body text-decoration-none stretched-name">
        {{ recipe.name }}
      </RouterLink>
      <p v-if="recipe.description" class="small text-body-secondary mb-2 description">{{ recipe.description }}</p>
      <div class="mt-auto d-flex flex-wrap gap-1 align-items-center small text-body-secondary">
        <span v-if="totalMinutes" class="me-2"><i class="fa-regular fa-clock me-1" />{{ totalMinutes }} min</span>
        <span class="me-2"><i class="fa-solid fa-user-group me-1" />{{ recipe.servings }}</span>
        <button v-for="c in recipe.categories" :key="c" type="button" class="badge rounded-pill text-bg-light border category" @click="emit('category', c)">{{ c }}</button>
      </div>
    </div>
  </div>
</template>

<style scoped>
.recipe-card {
  position: relative;
  overflow: hidden;
}
.photo {
  width: 100%;
  aspect-ratio: 4 / 3;
  object-fit: cover;
  display: block;
}
.placeholder {
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 2.5rem;
  color: var(--bs-secondary-color);
  background: linear-gradient(135deg, var(--bs-tertiary-bg), var(--bs-secondary-bg));
}
.fav-btn {
  position: absolute;
  top: 0.5rem;
  right: 0.5rem;
  width: 44px;
  height: 44px;
  border-radius: 50%;
  border: none;
  background: rgba(0, 0, 0, 0.45);
  color: #fff;
  font-size: 1.2rem;
}
.fav-btn.active {
  color: #ffc107;
}
.description {
  display: -webkit-box;
  -webkit-line-clamp: 2;
  line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}
.category {
  cursor: pointer;
}
</style>
