<script setup lang="ts">
import { X } from 'lucide-vue-next';

/**
 * Popup window for quick tasks (add, edit, pick) without leaving the page.
 * Closes with Esc, the close button or a click on the backdrop; keeps the
 * page behind it from scrolling and returns focus where it came from.
 */
const props = withDefaults(
  defineProps<{
    open: boolean;
    title: string;
    description?: string;
    size?: 'sm' | 'md' | 'lg';
    /** stop Esc/backdrop closing while something is saving */
    busy?: boolean;
  }>(),
  { size: 'md', busy: false },
);

const emit = defineEmits<{ (e: 'close'): void }>();

const panel = ref<HTMLElement | null>(null);
let returnFocus: HTMLElement | null = null;
const titleId = `modal-title-${Math.random().toString(36).slice(2, 8)}`;

const close = () => {
  if (!props.busy) emit('close');
};

const onKey = (e: KeyboardEvent) => {
  if (!props.open) return;
  if (e.key === 'Escape') {
    e.preventDefault();
    close();
  }
  // keep Tab inside the popup
  if (e.key === 'Tab' && panel.value) {
    const focusable = panel.value.querySelectorAll<HTMLElement>(
      'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])',
    );
    if (!focusable.length) return;
    const first = focusable[0]!;
    const last = focusable[focusable.length - 1]!;
    if (e.shiftKey && document.activeElement === first) {
      e.preventDefault();
      last.focus();
    } else if (!e.shiftKey && document.activeElement === last) {
      e.preventDefault();
      first.focus();
    }
  }
};

watch(
  () => props.open,
  async (open) => {
    if (!import.meta.client) return;
    if (open) {
      returnFocus = document.activeElement as HTMLElement | null;
      document.body.style.overflow = 'hidden';
      await nextTick();
      const target = panel.value?.querySelector<HTMLElement>('[autofocus], input, textarea, select, button.btn-primary') ?? panel.value;
      target?.focus();
    } else {
      document.body.style.overflow = '';
      returnFocus?.focus?.();
    }
  },
  { immediate: true },
);

onMounted(() => window.addEventListener('keydown', onKey));
onBeforeUnmount(() => {
  window.removeEventListener('keydown', onKey);
  if (import.meta.client) document.body.style.overflow = '';
});
</script>

<template>
  <Teleport to="body">
    <Transition name="modal">
      <div v-if="open" class="modal-backdrop" @mousedown.self="close">
        <div
          ref="panel"
          :class="['modal-panel', `size-${size}`]"
          role="dialog"
          aria-modal="true"
          :aria-labelledby="titleId"
          tabindex="-1"
        >
          <header class="modal-head">
            <div>
              <h2 :id="titleId" class="modal-title">{{ title }}</h2>
              <p v-if="description" class="modal-desc">{{ description }}</p>
            </div>
            <button type="button" class="modal-close" aria-label="Close" :disabled="busy" @click="close">
              <X :size="18" />
            </button>
          </header>
          <div class="modal-body">
            <slot />
          </div>
          <footer v-if="$slots.footer" class="modal-foot">
            <slot name="footer" />
          </footer>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<style scoped>
.modal-backdrop {
  position: fixed;
  inset: 0;
  z-index: 200;
  display: flex;
  align-items: flex-start;
  justify-content: center;
  padding: 10vh 1rem 1rem;
  background: oklch(0.145 0 0 / 0.45);
  backdrop-filter: blur(2px);
}
.modal-panel {
  width: 100%;
  max-height: 80vh;
  display: flex;
  flex-direction: column;
  background: var(--card);
  color: var(--card-foreground);
  border: 1px solid var(--border);
  border-radius: var(--radius-xl);
  box-shadow: 0 24px 48px -12px oklch(0.145 0 0 / 0.25);
  outline: none;
}
.size-sm { max-width: 26rem; }
.size-md { max-width: 34rem; }
.size-lg { max-width: 48rem; }

.modal-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 1rem;
  padding: 1.25rem 1.25rem 0.75rem;
}
.modal-title { font-size: 1.0625rem; font-weight: 600; }
.modal-desc { margin-top: 0.25rem; font-size: 0.8125rem; color: var(--muted-foreground); }
.modal-close {
  display: grid;
  place-items: center;
  width: 2rem;
  height: 2rem;
  flex-shrink: 0;
  border-radius: var(--radius-md);
  color: var(--muted-foreground);
}
.modal-close:hover { background: var(--accent); color: var(--foreground); }
.modal-body { padding: 0.25rem 1.25rem 1.25rem; overflow-y: auto; }
.modal-foot {
  display: flex;
  justify-content: flex-end;
  gap: 0.5rem;
  padding: 0.875rem 1.25rem;
  border-top: 1px solid var(--border);
}

.modal-enter-active, .modal-leave-active { transition: opacity 0.15s ease; }
.modal-enter-active .modal-panel, .modal-leave-active .modal-panel { transition: transform 0.15s ease; }
.modal-enter-from, .modal-leave-to { opacity: 0; }
.modal-enter-from .modal-panel, .modal-leave-to .modal-panel { transform: translateY(8px) scale(0.98); }

/* phones: the popup slides up from the bottom as a sheet */
@media (max-width: 640px) {
  .modal-backdrop { align-items: flex-end; padding: 0; }
  .modal-panel { max-width: none; max-height: 88vh; border-radius: var(--radius-xl) var(--radius-xl) 0 0; }
  .modal-enter-from .modal-panel, .modal-leave-to .modal-panel { transform: translateY(24px); }
}

@media (prefers-reduced-motion: reduce) {
  .modal-enter-active, .modal-leave-active, .modal-enter-active .modal-panel, .modal-leave-active .modal-panel { transition: none; }
}
</style>
