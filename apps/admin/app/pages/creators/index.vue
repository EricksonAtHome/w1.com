<script setup lang="ts">
const client = useArabicDiracoClient();

const pendingVerifications = ref<any[]>([]);
const isLoading = ref(true);
const notes = ref('');

const loadVerifications = async () => {
  isLoading.value = true;
  try {
    const res = await client.getPendingVerifications(1, 50);
    pendingVerifications.value = res.items;
  } finally {
    isLoading.value = false;
  }
};

const handleVerify = async (creatorId: string) => {
  try {
    await client.verifyCreator(creatorId, notes.value || 'Verified by admin');
    await loadVerifications();
  } catch (err: any) {
    alert('Verification failed: ' + err.message);
  }
};

const handleReject = async (creatorId: string) => {
  try {
    await client.rejectCreator(creatorId, notes.value || 'Requirements not met');
    await loadVerifications();
  } catch (err: any) {
    alert('Rejection failed: ' + err.message);
  }
};

onMounted(() => {
  loadVerifications();
});
</script>

<template>
  <div class="creators-page">
    <div class="page-header">
      <div>
        <h1 class="page-title">Creator Verification & Management</h1>
        <p class="page-desc">Review pending creator verification requests and approve badges</p>
      </div>
    </div>

    <div class="table-container">
      <table class="data-table">
        <thead>
          <tr>
            <th>Creator</th>
            <th>Handle</th>
            <th>Followers</th>
            <th>Bio</th>
            <th class="text-right">Decision</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="c in pendingVerifications" :key="c.id">
            <td class="font-semibold">{{ c.displayName || c.username }}</td>
            <td>@{{ c.handle || c.username }}</td>
            <td>{{ c.followerCount ?? 0 }}</td>
            <td class="cell-bio">{{ c.bio || '—' }}</td>
            <td class="text-right actions-cell">
              <button class="btn btn-approve" @click="handleVerify(c.id)">Verify</button>
              <button class="btn btn-reject" @click="handleReject(c.id)">Reject</button>
            </td>
          </tr>
          <tr v-if="pendingVerifications.length === 0 && !isLoading">
            <td colspan="5" class="empty-cell">No pending creator verification requests.</td>
          </tr>
        </tbody>
      </table>
    </div>
  </div>
</template>

<style scoped>
.creators-page {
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
.cell-bio {
  max-width: 280px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.text-right {
  text-align: right;
}
.actions-cell {
  display: flex;
  justify-content: flex-end;
  gap: 0.5rem;
}
.btn {
  padding: 0.35rem 0.75rem;
  border-radius: var(--radius-sm);
  font-size: 0.75rem;
  font-weight: 600;
}
.btn-approve {
  background-color: var(--success);
  color: var(--primary-foreground);
}
.btn-reject {
  background-color: var(--danger-bg);
  color: var(--danger);
  border: 1px solid var(--danger);
}
.empty-cell {
  text-align: center;
  padding: 3rem 0;
  color: var(--text-muted);
}
</style>
