export interface AdminUser {
  id: string;
  email: string;
  username: string;
  displayName: string;
  role: string;
  avatarUrl?: string;
}

/** The API sends the role as the UserRole enum number; the admin works with its name. */
const roleNames = ['User', 'Creator', 'Journalist', 'Editor', 'Moderator', 'Admin', 'SuperAdmin'];
export const normalizeRole = (role: unknown): string => {
  if (typeof role === 'number') return roleNames[role] ?? String(role);
  if (typeof role === 'string' && /^\d+$/.test(role)) return roleNames[Number(role)] ?? role;
  return typeof role === 'string' && role ? role : 'Admin';
};

export const useAuth = () => {
  const user = useState<AdminUser | null>('auth_user', () => null);
  const isLoading = useState<boolean>('auth_loading', () => false);
  const tokenCookie = useCookie<string | null>('arabicdiraco_admin_token', {
    maxAge: 60 * 60 * 24 * 7,
    sameSite: 'lax',
    secure: String(useRuntimeConfig().public.arabicDiracoApiUrl || '').startsWith('https:')
  });

  const isAuthenticated = computed(() => !!user.value);
  const userRole = computed(() => user.value?.role || '');

  const isSuperAdmin = computed(() => user.value?.role === 'SuperAdmin');
  const isAdmin = computed(() => user.value?.role === 'Admin' || isSuperAdmin.value);
  const isEditor = computed(() => ['Editor', 'NewsEditor', 'Journalist', 'Admin', 'SuperAdmin'].includes(user.value?.role || ''));
  const isModerator = computed(() => ['Moderator', 'Admin', 'SuperAdmin'].includes(user.value?.role || ''));

  const hasRole = (role: string) => user.value?.role === role || isSuperAdmin.value;
  const hasAnyRole = (roles: string[]) => roles.some(r => hasRole(r));

  const fetchSession = async () => {
    if (!tokenCookie.value) {
      user.value = null;
      return null;
    }
    try {
      isLoading.value = true;
      const client = useArabicDiracoClient();
      client.setAccessToken(tokenCookie.value);
      const profile = await client.getMe();
      user.value = {
        id: profile.id,
        email: profile.email,
        username: profile.username,
        displayName: profile.displayName || profile.username,
        role: normalizeRole(profile.role),
        avatarUrl: profile.avatarUrl
      };
      return user.value;
    } catch {
      user.value = null;
      tokenCookie.value = null;
      return null;
    } finally {
      isLoading.value = false;
    }
  };

  const login = async (email: string, password: string) => {
    isLoading.value = true;
    try {
      const client = useArabicDiracoClient();
      const res = await client.login({ email, password });
      tokenCookie.value = res.accessToken;
      client.setAccessToken(res.accessToken);

      user.value = {
        id: res.user.id,
        email: res.user.email,
        username: res.user.username,
        displayName: res.user.displayName || res.user.username,
        role: normalizeRole(res.user.role),
        avatarUrl: res.user.avatarUrl
      };
      return { success: true };
    } catch (err: any) {
      return { success: false, error: err.message || 'Login failed' };
    } finally {
      isLoading.value = false;
    }
  };

  const logout = async () => {
    try {
      const client = useArabicDiracoClient();
      await client.logout();
    } catch {}
    user.value = null;
    tokenCookie.value = null;
    navigateTo('/login');
  };

  return {
    user,
    isLoading,
    isAuthenticated,
    userRole,
    isSuperAdmin,
    isAdmin,
    isEditor,
    isModerator,
    hasRole,
    hasAnyRole,
    fetchSession,
    login,
    logout
  };
};
