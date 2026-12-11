<script setup lang="ts">
const client = useArabicDiracoClient();

const users = ref<any[]>([]);
const totalCount = ref(0);
const page = ref(1);
const pageSize = 15;
const searchQuery = ref('');
const isLoading = ref(true);

const loadUsers = async () => {
  isLoading.value = true;
  try {
    const res = await client.getAdminUsers({
      query: searchQuery.value || undefined,
      page: page.value,
      pageSize,
    });
    users.value = res.items;
    totalCount.value = res.totalCount;
  } finally {
    isLoading.value = false;
  }
};

const handleRoleChange = async (userId: string, newRole: number) => {
  try {
    await client.updateUserRole(userId, newRole);
    await loadUsers();
  } catch (err: any) {
    alert('Failed to update user role: ' + err.message);
  }
};

onMounted(() => {
  loadUsers();
});
</script>

<template>
  <div class="users-page">
    <div class="page-header">
      <div>
        <h1 class="page-title">User Administration</h1>
        <p class="page-desc">Inspect accounts, modify administrative roles, and enforce security policies</p>
      </div>
    </div>

    <FilterBar v-model="searchQuery" placeholder="Search by email, username, or display name..." @search="loadUsers" />

    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>Username</th>
            <th>Email</th>
            <th>Current Role</th>
            <th>Status</th>
            <th>Registered</th>
            <th class="text-right">Role Management</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="u in users" :key="u.id">
            <td class="font-semibold">{{ u.username }}</td>
            <td>{{ u.email }}</td>
            <td>
              <span class="role-chip">{{ u.role }}</span>
            </td>
            <td>
              <StatusBadge :status="u.status" />
            </td>
            <td>{{ new Date(u.createdAtUtc).toLocaleDateString() }}</td>
            <td class="text-right">
              <select class="role-select" :value="u.role" @change="(e: any) => handleRoleChange(u.id, Number(e.target.value))">
                <option value="0">User</option>
                <option value="1">Creator</option>
                <option value="2">Journalist</option>
                <option value="3">Editor</option>
                <option value="4">Moderator</option>
                <option value="5">Admin</option>
                <option value="6">SuperAdmin</option>
              </select>
            </td>
          </tr>
          <tr v-if="users.length === 0 && !isLoading">
            <td colspan="6" class="empty-cell">No users found.</td>
          </tr>
        </tbody>
      </table>
      <Pagination
        :page="page"
        :page-size="pageSize"
        :total-count="totalCount"
        @change="(p) => { page = p; loadUsers(); }"
      />
    </div>
  </div>
</template>

<style scoped>
.users-page {
  display: flex;
  flex-direction: column;
  gap: 1.25rem;
}
.page-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
}
.page-title {
  font-size: 1.5rem;
  font-weight: 700;
  color: var(--text-primary);
}
.page-desc {
  font-size: 0.875rem;
  color: var(--text-muted);
}
.table-container {
  background-color: var(--bg-card);
  border: 1px solid var(--border-color);
  border-radius: var(--radius-md);
  overflow: hidden;
}
.data-table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.875rem;
}
th {
  text-align: left;
  padding: 0.75rem 1.25rem;
  font-size: 0.75rem;
  text-transform: uppercase;
  color: var(--text-muted);
  border-bottom: 1px solid var(--border-color);
  background-color: var(--bg-secondary);
}
td {
  padding: 0.875rem 1.25rem;
  border-bottom: 1px solid var(--border-color);
  color: var(--text-secondary);
}
.font-semibold {
  font-weight: 600;
  color: var(--text-primary);
}
.role-chip {
  font-size: 0.75rem;
  font-weight: 600;
  color: var(--accent-primary);
  background-color: var(--bg-tertiary);
  padding: 0.2rem 0.5rem;
  border-radius: var(--radius-sm);
}
.text-right {
  text-align: right;
}
.role-select {
  padding: 0.25rem 0.5rem;
  background-color: var(--bg-secondary);
  border: 1px solid var(--border-color);
  border-radius: var(--radius-sm);
  color: var(--text-primary);
  font-size: 0.75rem;
}
.empty-cell {
  text-align: center;
  padding: 3rem 0;
  color: var(--text-muted);
}
</style>
