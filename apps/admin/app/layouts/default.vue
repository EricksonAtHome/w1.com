<script setup lang="ts">
import {
  Menu,
  PanelLeftClose,
  PanelLeftOpen,
  Search,
  Plus,
  Bell,
  Stamp,
  ChevronDown,
  ChevronRight,
  ExternalLink,
  LogOut,
  User as UserIcon,
  HeartPulse,
  X,
  Flag,
  Cog,
  ListChecks,
  CheckCircle2,
} from 'lucide-vue-next';

const { user, logout } = useAuth();
const route = useRoute();
const config = useRuntimeConfig();
const { visibleGroups, quickActions, isActive, currentItem } = useAdminNav();
const { compact, drawerOpen, paletteOpen, closedGroups, counts, restore, toggleCompact, toggleGroup, loadCounts } = useAdminUi();
const { load: loadRegistry } = useCmsRegistry();

// ---- menus in the top bar (one open at a time) ----
type MenuName = 'new' | 'alerts' | 'account' | null;
const openMenu = ref<MenuName>(null);
const toggleMenu = (name: Exclude<MenuName, null>) => {
  openMenu.value = openMenu.value === name ? null : name;
};

const onDocClick = (e: MouseEvent) => {
  if (!(e.target as HTMLElement).closest('.tb-menu')) openMenu.value = null;
};

const onKey = (e: KeyboardEvent) => {
  const typing = /^(INPUT|TEXTAREA|SELECT)$/.test((e.target as HTMLElement)?.tagName) || (e.target as HTMLElement)?.isContentEditable;
  if ((e.key === 'k' || e.key === 'K') && (e.metaKey || e.ctrlKey)) {
    e.preventDefault();
    paletteOpen.value = !paletteOpen.value;
  } else if (e.key === '/' && !typing && !paletteOpen.value) {
    e.preventDefault();
    paletteOpen.value = true;
  } else if (e.key === 'Escape') {
    openMenu.value = null;
    drawerOpen.value = false;
  }
};

const isMac = ref(false);

onMounted(() => {
  restore();
  isMac.value = /Mac|iPhone|iPad/.test(navigator.platform);
  document.addEventListener('click', onDocClick);
  window.addEventListener('keydown', onKey);
  loadCounts();
  loadRegistry();
});
onBeforeUnmount(() => {
  document.removeEventListener('click', onDocClick);
  window.removeEventListener('keydown', onKey);
});

// close the phone menu and dropdowns after navigating; refresh the counters
watch(
  () => route.fullPath,
  () => {
    drawerOpen.value = false;
    openMenu.value = null;
    loadCounts();
  },
);

// ---- notifications built from the platform counters ----
const alerts = computed(() => {
  const list: { label: string; detail: string; to: string; icon: any; tone: 'danger' | 'warning' }[] = [];
  if (counts.value.reports > 0)
    list.push({ label: `${counts.value.reports} report${counts.value.reports === 1 ? '' : 's'} waiting`, detail: 'Moderation queue', to: '/moderation', icon: Flag, tone: 'danger' });
  if (counts.value.deadLetter > 0)
    list.push({ label: `${counts.value.deadLetter} failed media job${counts.value.deadLetter === 1 ? '' : 's'}`, detail: 'Retry them in Processing Jobs', to: '/media/jobs', icon: Cog, tone: 'danger' });
  if (counts.value.approvals > 0)
    list.push({ label: `${counts.value.approvals} request${counts.value.approvals === 1 ? '' : 's'} to approve`, detail: 'Approvals', to: '/security/approvals', icon: Stamp, tone: 'warning' });
  if (counts.value.outboxPending > 0)
    list.push({ label: `${counts.value.outboxPending} outbox message${counts.value.outboxPending === 1 ? '' : 's'} pending`, detail: 'Background jobs', to: '/system/jobs', icon: ListChecks, tone: 'warning' });
  return list;
});

const badgeFor = (key?: string) =>
  key === 'reports' ? counts.value.reports : key === 'deadLetter' ? counts.value.deadLetter : key === 'approvals' ? counts.value.approvals : 0;

const publicSiteUrl = computed(() => {
  const api = String(config.public.arabicDiracoApiUrl || '');
  return api.includes('localhost') || api.includes('127.0.0.1') ? 'http://localhost:3000' : 'https://diraco.com';
});

const initials = computed(() => (user.value?.displayName || user.value?.username || 'A').slice(0, 1).toUpperCase());

const pageTitle = computed(() => currentItem.value?.label ?? 'Admin');
useHead({ title: pageTitle });
</script>

<template>
  <div :class="['admin', { 'is-compact': compact, 'drawer-open': drawerOpen }]">
    <!-- ============ Sidebar ============ -->
    <aside class="sb" aria-label="Main menu">
      <div class="sb-brand">
        <NuxtLink to="/" class="sb-logo" title="Dashboard">
          <img src="/brand/arabic-diraco-logo.svg" alt="Arabic Diraco" />
        </NuxtLink>
        <span class="sb-tag">Admin</span>
        <button type="button" class="icon-btn sb-close" aria-label="Close menu" @click="drawerOpen = false">
          <X :size="18" />
        </button>
      </div>

      <nav class="sb-nav">
        <div v-for="group in visibleGroups" :key="group.id" class="sb-group">
          <button
            v-if="group.id !== 'overview'"
            type="button"
            class="sb-group-title"
            :aria-expanded="!closedGroups.includes(group.id)"
            @click="toggleGroup(group.id)"
          >
            <span>{{ group.title }}</span>
            <ChevronDown :size="14" :class="['sb-chevron', { closed: closedGroups.includes(group.id) }]" />
          </button>
          <ul v-show="compact || group.id === 'overview' || !closedGroups.includes(group.id)" class="sb-list">
            <li v-for="item in group.items" :key="item.path">
              <NuxtLink
                :to="item.path"
                :class="['sb-link', { active: isActive(item) }]"
                :title="compact ? item.label : undefined"
                :aria-current="isActive(item) ? 'page' : undefined"
              >
                <component :is="item.icon" :size="17" class="sb-icon" aria-hidden="true" />
                <span class="sb-label">{{ item.label }}</span>
                <span v-if="badgeFor(item.badge) > 0" class="sb-badge" :aria-label="`${badgeFor(item.badge)} waiting`">{{ badgeFor(item.badge) }}</span>
              </NuxtLink>
            </li>
          </ul>
        </div>
      </nav>

      <div class="sb-foot">
        <button type="button" class="sb-link sb-collapse" :title="compact ? 'Expand menu' : 'Collapse menu'" @click="toggleCompact">
          <component :is="compact ? PanelLeftOpen : PanelLeftClose" :size="17" class="sb-icon" aria-hidden="true" />
          <span class="sb-label">Collapse menu</span>
        </button>
      </div>
    </aside>
    <div class="sb-backdrop" aria-hidden="true" @click="drawerOpen = false"></div>

    <!-- ============ Main ============ -->
    <div class="main">
      <header class="tb">
        <div class="tb-left">
          <button type="button" class="icon-btn tb-burger" aria-label="Open menu" @click="drawerOpen = true">
            <Menu :size="20" />
          </button>
          <nav class="tb-crumbs" aria-label="Breadcrumb">
            <span v-if="currentItem && currentItem.group !== 'Overview'" class="tb-crumb-group">{{ currentItem.group }}</span>
            <ChevronRight v-if="currentItem && currentItem.group !== 'Overview'" :size="14" class="tb-crumb-sep" aria-hidden="true" />
            <span class="tb-crumb-page">{{ pageTitle }}</span>
          </nav>
        </div>

        <button type="button" class="tb-search" @click="paletteOpen = true">
          <Search :size="16" aria-hidden="true" />
          <span class="tb-search-text">Search pages and content…</span>
          <kbd class="tb-kbd">{{ isMac ? '⌘' : 'Ctrl' }} K</kbd>
        </button>

        <div class="tb-right">
          <button type="button" class="icon-btn tb-search-icon" aria-label="Search" @click="paletteOpen = true">
            <Search :size="19" />
          </button>

          <!-- New -->
          <div class="tb-menu">
            <button type="button" class="btn btn-primary tb-new" :aria-expanded="openMenu === 'new'" aria-haspopup="menu" @click.stop="toggleMenu('new')">
              <Plus :size="16" />
              <span class="tb-new-text">New</span>
            </button>
            <Transition name="drop">
              <div v-if="openMenu === 'new'" class="dropdown" role="menu">
                <NuxtLink v-for="action in quickActions" :key="action.to" :to="action.to" class="dd-item" role="menuitem">
                  <component :is="action.icon" :size="16" class="dd-icon" aria-hidden="true" />
                  <span>
                    <span class="dd-label">{{ action.label }}</span>
                    <span class="dd-hint">{{ action.hint }}</span>
                  </span>
                </NuxtLink>
              </div>
            </Transition>
          </div>

          <!-- Notifications -->
          <div class="tb-menu">
            <button
              type="button"
              class="icon-btn tb-bell"
              :aria-label="alerts.length ? `${alerts.length} notifications` : 'Notifications'"
              :aria-expanded="openMenu === 'alerts'"
              aria-haspopup="menu"
              @click.stop="toggleMenu('alerts')"
            >
              <Bell :size="19" />
              <span v-if="alerts.length" class="tb-dot" aria-hidden="true"></span>
            </button>
            <Transition name="drop">
              <div v-if="openMenu === 'alerts'" class="dropdown dropdown-wide" role="menu">
                <div class="dd-head">Notifications</div>
                <NuxtLink v-for="a in alerts" :key="a.to" :to="a.to" :class="['dd-item', 'tone-' + a.tone]" role="menuitem">
                  <component :is="a.icon" :size="16" class="dd-icon" aria-hidden="true" />
                  <span>
                    <span class="dd-label">{{ a.label }}</span>
                    <span class="dd-hint">{{ a.detail }}</span>
                  </span>
                </NuxtLink>
                <div v-if="!alerts.length" class="dd-empty">
                  <CheckCircle2 :size="18" aria-hidden="true" />
                  All clear: no reports or failed jobs.
                </div>
              </div>
            </Transition>
          </div>

          <!-- Account -->
          <div class="tb-menu">
            <button type="button" class="tb-avatar-btn" :aria-expanded="openMenu === 'account'" aria-haspopup="menu" aria-label="Account menu" @click.stop="toggleMenu('account')">
              <img v-if="user?.avatarUrl" :src="user.avatarUrl" alt="" class="tb-avatar" />
              <img v-else src="/brand/user.png" alt="" class="tb-avatar" :data-initial="initials" />
            </button>
            <Transition name="drop">
              <div v-if="openMenu === 'account'" class="dropdown" role="menu">
                <div class="dd-user">
                  <strong>{{ user?.displayName || user?.username }}</strong>
                  <span>{{ user?.email }}</span>
                  <span class="dd-role">{{ user?.role }}</span>
                </div>
                <NuxtLink to="/users" class="dd-item" role="menuitem"><UserIcon :size="16" class="dd-icon" /> <span class="dd-label">Users</span></NuxtLink>
                <NuxtLink to="/system/health" class="dd-item" role="menuitem"><HeartPulse :size="16" class="dd-icon" /> <span class="dd-label">System health</span></NuxtLink>
                <a :href="publicSiteUrl" target="_blank" rel="noopener" class="dd-item" role="menuitem"><ExternalLink :size="16" class="dd-icon" /> <span class="dd-label">View website</span></a>
                <button type="button" class="dd-item dd-danger" role="menuitem" @click="logout"><LogOut :size="16" class="dd-icon" /> <span class="dd-label">Sign out</span></button>
              </div>
            </Transition>
          </div>
        </div>
      </header>

      <main class="content">
        <slot />
      </main>
    </div>

    <CommandPalette />
  </div>
</template>

<style scoped>
/* ---------- frame ---------- */
.admin {
  --sb-w: 256px;
  --tb-h: 60px;
  display: flex;
  min-height: 100vh;
  background: var(--background);
}
.admin.is-compact { --sb-w: 68px; }

/* ---------- sidebar ---------- */
.sb {
  position: sticky;
  top: 0;
  height: 100vh;
  width: var(--sb-w);
  flex-shrink: 0;
  display: flex;
  flex-direction: column;
  background: var(--sidebar);
  border-right: 1px solid var(--sidebar-border);
  transition: width 0.2s ease;
  z-index: 60;
}
.sb-brand {
  height: var(--tb-h);
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0 1rem;
  border-bottom: 1px solid var(--sidebar-border);
}
.sb-logo { display: block; flex-shrink: 0; height: 34px; overflow: hidden; }
.sb-logo img { height: 34px; width: auto; display: block; }
.sb-tag {
  font-size: 0.6875rem; font-weight: 600; letter-spacing: 0.04em; text-transform: uppercase;
  color: var(--muted-foreground); background: var(--muted);
  padding: 0.125rem 0.4rem; border-radius: var(--radius-sm);
}
.sb .sb-close { display: none; margin-left: auto; }

.sb-nav { flex: 1; overflow-y: auto; padding: 0.75rem 0.625rem; display: flex; flex-direction: column; gap: 0.5rem; }
.sb-group-title {
  display: flex; align-items: center; justify-content: space-between;
  width: 100%; padding: 0.375rem 0.625rem 0.25rem;
  font-size: 0.6875rem; font-weight: 600; letter-spacing: 0.06em; text-transform: uppercase;
  color: var(--muted-foreground);
  border-radius: var(--radius-sm);
}
.sb-group-title:hover { color: var(--foreground); }
.sb-chevron { transition: transform 0.15s ease; }
.sb-chevron.closed { transform: rotate(-90deg); }
.sb-list { list-style: none; display: flex; flex-direction: column; gap: 1px; }

.sb-link {
  display: flex; align-items: center; gap: 0.625rem;
  width: 100%; height: 2.125rem; padding: 0 0.625rem;
  border-radius: var(--radius-md);
  font-size: 0.8125rem; color: var(--sidebar-foreground);
  white-space: nowrap; text-align: left;
  transition: background-color 0.12s ease;
}
.sb-link:hover { background: var(--sidebar-accent); }
.sb-link.active { background: var(--primary); color: var(--primary-foreground); font-weight: 500; }
.sb-link.active .sb-icon { color: inherit; }
.sb-icon { flex-shrink: 0; color: var(--muted-foreground); }
.sb-label { flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; }
.sb-badge {
  min-width: 1.25rem; height: 1.25rem; padding: 0 0.35rem;
  display: grid; place-items: center;
  border-radius: 999px; background: var(--destructive); color: #fff;
  font-size: 0.6875rem; font-weight: 600;
}
.sb-foot { padding: 0.625rem; border-top: 1px solid var(--sidebar-border); }

/* compact sidebar: icons only */
.is-compact .sb-brand { padding: 0 0.75rem; justify-content: center; }
.is-compact .sb-logo { width: 34px; }
/* the mark starts 2.5px into the logo file; shift it so the face is not cut off */
.is-compact .sb-logo img { margin-left: -2px; }
.is-compact .sb-tag,
.is-compact .sb-label,
.is-compact .sb-group-title { display: none; }
.is-compact .sb-link { justify-content: center; padding: 0; position: relative; }
.is-compact .sb-badge { position: absolute; top: 1px; right: 4px; min-width: 1rem; height: 1rem; font-size: 0.625rem; padding: 0 0.25rem; }
.is-compact .sb-group + .sb-group { border-top: 1px solid var(--sidebar-border); padding-top: 0.5rem; }

.sb-backdrop { display: none; }

/* ---------- main + top bar ---------- */
.main { flex: 1; min-width: 0; display: flex; flex-direction: column; }
.tb {
  position: sticky; top: 0; z-index: 50;
  height: var(--tb-h);
  display: flex; align-items: center; gap: 1rem;
  padding: 0 1.25rem;
  background: color-mix(in oklch, var(--background) 92%, transparent);
  backdrop-filter: saturate(1.4) blur(8px);
  border-bottom: 1px solid var(--border);
}
.tb-left { display: flex; align-items: center; gap: 0.5rem; min-width: 0; flex: 1; }
.tb-burger { display: none; }
.tb-crumbs { display: flex; align-items: center; gap: 0.375rem; min-width: 0; font-size: 0.875rem; }
.tb-crumb-group { color: var(--muted-foreground); white-space: nowrap; }
.tb-crumb-sep { color: var(--muted-foreground); flex-shrink: 0; }
.tb-crumb-page { font-weight: 600; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }

.tb-search {
  display: flex; align-items: center; gap: 0.5rem;
  width: min(26rem, 34vw); height: 2.25rem; padding: 0 0.5rem 0 0.75rem;
  border: 1px solid var(--input); border-radius: var(--radius-md);
  background: var(--muted); color: var(--muted-foreground);
  font-size: 0.8125rem; text-align: left;
}
.tb-search:hover { border-color: var(--ring); }
.tb-search-text { flex: 1; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.tb-kbd {
  padding: 0.0625rem 0.375rem; border: 1px solid var(--border); border-radius: var(--radius-sm);
  background: var(--background); font-family: inherit; font-size: 0.6875rem;
}
.tb-search-icon { display: none; }

.tb-right { display: flex; align-items: center; gap: 0.375rem; flex: 1; justify-content: flex-end; }
.icon-btn {
  position: relative; display: grid; place-items: center;
  width: 2.25rem; height: 2.25rem; border-radius: var(--radius-md);
  color: var(--muted-foreground);
}
.icon-btn:hover { background: var(--accent); color: var(--foreground); }
.tb-new { height: 2.25rem; padding: 0 0.875rem; gap: 0.375rem; margin-right: 0.25rem; }
.tb-dot {
  position: absolute; top: 7px; right: 8px;
  width: 8px; height: 8px; border-radius: 50%;
  background: var(--destructive); box-shadow: 0 0 0 2px var(--background);
}
.tb-avatar-btn { display: grid; place-items: center; width: 2.25rem; height: 2.25rem; border-radius: 50%; margin-left: 0.25rem; }
.tb-avatar { width: 2rem; height: 2rem; border-radius: 50%; object-fit: cover; }
.tb-avatar-btn:hover .tb-avatar,
.tb-avatar-btn[aria-expanded='true'] .tb-avatar { box-shadow: 0 0 0 2px var(--background), 0 0 0 4px var(--ring); }

/* ---------- dropdowns ---------- */
.tb-menu { position: relative; }
.dropdown {
  position: absolute; right: 0; top: calc(100% + 0.5rem);
  min-width: 15rem; padding: 0.375rem;
  background: var(--popover); color: var(--popover-foreground);
  border: 1px solid var(--border); border-radius: var(--radius-lg);
  box-shadow: 0 12px 32px -8px oklch(0.145 0 0 / 0.18);
  z-index: 70;
}
.dropdown-wide { min-width: 19rem; }
.dd-head { padding: 0.5rem 0.625rem; font-size: 0.75rem; font-weight: 600; color: var(--muted-foreground); text-transform: uppercase; letter-spacing: 0.06em; }
.dd-item {
  display: flex; align-items: flex-start; gap: 0.625rem;
  width: 100%; padding: 0.5rem 0.625rem;
  border-radius: var(--radius-md); text-align: left; font-size: 0.8125rem;
}
.dd-item:hover { background: var(--accent); }
.dd-icon { flex-shrink: 0; margin-top: 1px; color: var(--muted-foreground); }
.dd-label { display: block; font-weight: 500; }
.dd-hint { display: block; font-size: 0.75rem; color: var(--muted-foreground); }
.tone-danger .dd-icon { color: var(--destructive); }
.tone-warning .dd-icon { color: var(--warning); }
.dd-danger:hover { background: var(--danger-bg); color: var(--destructive); }
.dd-danger:hover .dd-icon { color: var(--destructive); }
.dd-empty { display: flex; align-items: center; gap: 0.5rem; padding: 0.75rem 0.625rem; font-size: 0.8125rem; color: var(--muted-foreground); }
.dd-empty svg { color: var(--success); }
.dd-user { display: flex; flex-direction: column; padding: 0.5rem 0.625rem 0.625rem; margin-bottom: 0.25rem; border-bottom: 1px solid var(--border); font-size: 0.8125rem; }
.dd-user span { color: var(--muted-foreground); font-size: 0.75rem; overflow: hidden; text-overflow: ellipsis; }
.dd-role { margin-top: 0.25rem; align-self: flex-start; padding: 0 0.4rem; border-radius: var(--radius-sm); background: var(--muted); color: var(--foreground) !important; font-weight: 500; }

.drop-enter-active, .drop-leave-active { transition: opacity 0.12s ease, transform 0.12s ease; }
.drop-enter-from, .drop-leave-to { opacity: 0; transform: translateY(-4px); }

.content { flex: 1; padding: 1.5rem; min-width: 0; }

/* ---------- tablets and phones: the sidebar slides in ---------- */
@media (max-width: 1024px) {
  .admin, .admin.is-compact { --sb-w: 280px; }
  .sb {
    position: fixed; left: 0; top: 0; bottom: 0;
    transform: translateX(-100%);
    transition: transform 0.22s ease, visibility 0.22s;
    visibility: hidden;
  }
  .drawer-open .sb { transform: none; visibility: visible; box-shadow: 0 0 40px -10px oklch(0.145 0 0 / 0.3); }
  .sb-backdrop {
    display: block; position: fixed; inset: 0; z-index: 55;
    background: oklch(0.145 0 0 / 0.4);
    opacity: 0; pointer-events: none; transition: opacity 0.2s ease;
  }
  .drawer-open .sb-backdrop { opacity: 1; pointer-events: auto; }
  .sb .sb-close { display: grid; }
  .sb-foot { display: none; }
  /* compact mode is a desktop setting; the drawer always shows labels */
  .is-compact .sb-tag, .is-compact .sb-label, .is-compact .sb-group-title { display: revert; }
  .is-compact .sb-group-title { display: flex; }
  .is-compact .sb-link { justify-content: flex-start; padding: 0 0.625rem; }
  .is-compact .sb-logo { width: auto; }
  .is-compact .sb-logo img { margin-left: 0; }
  .is-compact .sb-brand { justify-content: flex-start; padding: 0 1rem; }
  .is-compact .sb-badge { position: static; }
  .tb-burger { display: grid; margin-left: -0.5rem; }
  .tb-search { width: min(18rem, 30vw); }
}

@media (max-width: 760px) {
  .tb { padding: 0 1rem; gap: 0.5rem; }
  .tb-search { display: none; }
  .tb-search-icon { display: grid; }
  .tb-new { width: 2.25rem; padding: 0; }
  .tb-new-text, .tb-crumb-group, .tb-crumb-sep { display: none; }
  .content { padding: 1rem; }
  .dropdown { position: fixed; left: 0.75rem; right: 0.75rem; top: calc(var(--tb-h) + 0.25rem); min-width: 0; }
}

@media (prefers-reduced-motion: reduce) {
  .sb, .sb-backdrop, .sb-chevron, .drop-enter-active, .drop-leave-active { transition: none; }
}
</style>
