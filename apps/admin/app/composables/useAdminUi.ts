/** Shared layout state: sidebar, phone menu, search popup and counters. */
export const useAdminUi = () => {
  const compact = useState('ui_sidebar_compact', () => false);
  const drawerOpen = useState('ui_drawer_open', () => false);
  const paletteOpen = useState('ui_palette_open', () => false);
  const closedGroups = useState<string[]>('ui_closed_groups', () => []);
  const counts = useState('ui_counts', () => ({ reports: 0, deadLetter: 0, outboxPending: 0, approvals: 0, loaded: false }));

  const STORAGE_KEY = 'arabicdiraco_admin_ui';

  const restore = () => {
    if (!import.meta.client) return;
    try {
      const saved = JSON.parse(localStorage.getItem(STORAGE_KEY) || '{}');
      compact.value = !!saved.compact;
      closedGroups.value = Array.isArray(saved.closedGroups) ? saved.closedGroups : [];
    } catch {
      /* ignore broken storage */
    }
  };

  const persist = () => {
    if (!import.meta.client) return;
    localStorage.setItem(STORAGE_KEY, JSON.stringify({ compact: compact.value, closedGroups: closedGroups.value }));
  };

  const toggleCompact = () => {
    compact.value = !compact.value;
    persist();
  };

  const toggleGroup = (id: string) => {
    closedGroups.value = closedGroups.value.includes(id)
      ? closedGroups.value.filter((g) => g !== id)
      : [...closedGroups.value, id];
    persist();
  };

  const loadCounts = async () => {
    const client = useArabicDiracoClient();
    // The platform counters are for administrators only; asking without the right is refused and logged as a security event.
    const { isAdmin } = useAuth();
    const skip = Promise.reject(new Error('not an administrator'));
    skip.catch(() => {});
    const [stats, jobs, approvals] = await Promise.allSettled([
      isAdmin.value ? client.getPlatformStats() : skip,
      isAdmin.value ? client.getJobStats() : skip,
      client.cms.approvalCount(),
    ]);
    counts.value = {
      reports: stats.status === 'fulfilled' ? Number(stats.value.pendingReportsCount) || 0 : 0,
      deadLetter: jobs.status === 'fulfilled' ? Number(jobs.value.mediaJobs?.deadLetter) || 0 : 0,
      outboxPending: jobs.status === 'fulfilled' ? Number(jobs.value.outbox?.pending) || 0 : 0,
      approvals: approvals.status === 'fulfilled' ? Number(approvals.value.inbox) || 0 : 0,
      loaded: true,
    };
  };

  return { compact, drawerOpen, paletteOpen, closedGroups, counts, restore, toggleCompact, toggleGroup, loadCounts };
};
