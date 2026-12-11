<script setup lang="ts">
import { AlertTriangle, Database } from 'lucide-vue-next';
import type { CmsMigration, CmsModule } from '@arabicdiraco/sdk';

/** The platform's modules: turn them on or off and change their settings. Modules are part of the code; none are uploaded. */
useHead({ title: 'Modules' });

const client = useArabicDiracoClient();
const { load: loadRegistry, can } = useCmsRegistry();

const modules = ref<CmsModule[]>([]);
const migrations = ref<CmsMigration[]>([]);
const loading = ref(true);
const error = ref('');
const canManage = computed(() => can('system.modules', 'manage'));
const canSeeMigrations = computed(() => can('system.migrations', 'read'));

/** settings being edited, per module */
const drafts = reactive<Record<string, Record<string, unknown>>>({});
const errors = reactive<Record<string, Record<string, string>>>({});
const messages = reactive<Record<string, string>>({});
const busy = ref<string | null>(null);

async function load() {
  loading.value = true;
  error.value = '';
  try {
    await loadRegistry();
    const [m, mig] = await Promise.all([client.cms.modules(), canSeeMigrations.value ? client.cms.migrations() : Promise.resolve([])]);
    modules.value = m;
    migrations.value = mig;
    for (const mod of m) drafts[mod.key] = cmsClone(mod.config ?? {});
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    loading.value = false;
  }
}

const dependents = (key: string) => modules.value.filter((m) => m.enabled && key in (m.dependencies ?? {})).map((m) => m.name);
const isDirty = (m: CmsModule) => JSON.stringify(drafts[m.key] ?? {}) !== JSON.stringify(m.config ?? {});

const confirming = ref<CmsModule | null>(null);
function askToggle(m: CmsModule, e: Event) {
  (e.target as HTMLInputElement).checked = m.enabled; // the switch moves once the server agrees
  if (m.enabled) confirming.value = m;
  else update(m, { enabled: true });
}

async function update(m: CmsModule, body: { enabled?: boolean; config?: Record<string, unknown> }) {
  confirming.value = null;
  busy.value = m.key;
  errors[m.key] = {};
  messages[m.key] = '';
  try {
    const updated = await client.cms.updateModule(m.key, body);
    modules.value = modules.value.map((x) => (x.key === updated.key ? updated : x));
    drafts[m.key] = cmsClone(updated.config ?? {});
    messages[m.key] = body.config ? 'Settings saved.' : updated.enabled ? 'Turned on.' : 'Turned off.';
    await loadRegistry(true);
  } catch (err) {
    errors[m.key] = { ...cmsFieldErrors(err), _: errorMessage(err) };
  } finally {
    busy.value = null;
  }
}

onMounted(load);
</script>

<template>
  <div class="cms-page">
    <div class="cms-head">
      <div>
        <h1 class="cms-title">Modules</h1>
        <p class="cms-desc">
          Each part of the platform is a module with its own permissions, menu entries and settings. Turning a module off
          hides it and its API for everyone; its data stays. Modules are installed with the code, never uploaded here.
        </p>
      </div>
    </div>

    <p v-if="error" class="cms-error">{{ error }}</p>
    <p v-else-if="loading" class="cms-muted">Loading…</p>
    <template v-else>
      <div class="cms-grid" style="grid-template-columns: repeat(auto-fill, minmax(22rem, 1fr))">
        <section v-for="m in modules" :key="m.key" class="cms-card">
          <div class="cms-card-title">
            <span>
              {{ m.name }}
              <span class="cms-muted cms-mono" style="font-weight: 400; margin-left: 0.25rem">{{ m.key }} {{ m.version }}</span>
            </span>
            <label class="cms-switch" :title="m.canDisable ? (m.enabled ? 'Turn off' : 'Turn on') : 'Always on'">
              <input
                type="checkbox"
                :checked="m.enabled"
                :disabled="!canManage || !m.canDisable || busy === m.key"
                :aria-label="`${m.name} ${m.enabled ? 'on' : 'off'}`"
                @change="askToggle(m, $event)"
              />
              <span />
            </label>
          </div>
          <p class="cms-card-desc" style="margin-top: -0.5rem">{{ m.description }}</p>

          <div class="cms-chips">
            <span class="cms-badge" :class="m.enabled ? 'published' : 'archived'">{{ m.enabled ? 'On' : 'Off' }}</span>
            <span v-if="!m.canDisable" class="cms-badge">Required</span>
            <span v-for="(v, dep) in m.dependencies" :key="dep" class="cms-badge">needs {{ dep }} {{ v }}</span>
            <span v-if="!m.compatible" class="cms-badge danger">Incompatible</span>
          </div>
          <p v-for="p in m.problems" :key="p" class="cms-error" style="display: flex; gap: 0.5rem"><AlertTriangle :size="16" /> {{ p }}</p>

          <div v-if="m.resources.length" class="cms-field">
            <span class="cms-label">Permissions it adds</span>
            <div class="cms-chips">
              <span v-for="r in m.resources" :key="r.key" class="cms-badge" :title="r.actions.join(', ')">{{ r.label }}</span>
            </div>
          </div>

          <form v-if="m.configFields.length && drafts[m.key]" class="cms-form" @submit.prevent="update(m, { config: drafts[m.key] })">
            <CmsFieldInput
              v-for="f in m.configFields"
              :key="f.name"
              v-model="drafts[m.key]![f.name]"
              :field="f"
              :path="f.name"
              :errors="errors[m.key]"
              :disabled="!canManage"
              :class="`w-${f.width || 'full'}`"
            />
            <div v-if="canManage" class="w-full cms-actions">
              <button type="submit" class="btn btn-secondary btn-sm" :disabled="busy === m.key || !isDirty(m)">Save settings</button>
            </div>
          </form>

          <p v-if="errors[m.key]?._" class="cms-error" role="alert">{{ errors[m.key]!._ }}</p>
          <p v-else-if="messages[m.key]" class="cms-success" role="status">{{ messages[m.key] }}</p>
        </section>
      </div>

      <section v-if="canSeeMigrations" class="cms-card">
        <h2 class="cms-card-title"><span><Database :size="15" style="vertical-align: -2px" /> Database migrations</span></h2>
        <p class="cms-card-desc">Applied in order when the API starts. Each runs once and is recorded here.</p>
        <div class="cms-table-wrap" style="border: none">
          <table class="cms-table">
            <thead><tr><th>Migration</th><th>What it does</th><th>Applied</th></tr></thead>
            <tbody>
              <tr v-for="mig in migrations" :key="mig.id">
                <td class="cms-mono">{{ mig.id }}</td>
                <td style="white-space: normal">{{ mig.description }}</td>
                <td>{{ cmsDate(mig.appliedAtUtc) }}</td>
              </tr>
              <tr v-if="!migrations.length"><td colspan="3" class="cms-muted">None recorded.</td></tr>
            </tbody>
          </table>
        </div>
      </section>
    </template>

    <ConfirmDialog
      :is-open="!!confirming"
      :title="`Turn off ${confirming?.name}?`"
      :message="
        confirming && dependents(confirming.key).length
          ? `${dependents(confirming.key).join(', ')} need this module; turn those off first.`
          : 'Its menu entries and API stop working for everyone. Its data is kept, and turning it on again brings everything back.'
      "
      confirm-label="Turn off"
      danger
      @confirm="confirming && update(confirming, { enabled: false })"
      @cancel="confirming = null"
    />
  </div>
</template>
