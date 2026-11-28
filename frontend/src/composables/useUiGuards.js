import { onUnmounted, watch } from 'vue'
import { useUi } from '@/stores/ui'

let nextFormId = 1

/** Counts a modal as open while `isOpen` is true (prevents the screensaver). */
export function useModalGuard(isOpen) {
  const ui = useUi()
  let counted = false
  const set = (open) => {
    if (open && !counted) ui.openModals++
    if (!open && counted) ui.openModals--
    counted = open
  }
  watch(isOpen, (v) => set(!!v), { immediate: true })
  onUnmounted(() => set(false))
}

/** Marks a form as having unsaved changes while `isDirty` is true (prevents the screensaver). */
export function useDirtyGuard(isDirty) {
  const ui = useUi()
  const id = nextFormId++
  watch(
    isDirty,
    (dirty) => {
      if (dirty) ui.dirtyForms.add(id)
      else ui.dirtyForms.delete(id)
    },
    { immediate: true },
  )
  onUnmounted(() => ui.dirtyForms.delete(id))
}
