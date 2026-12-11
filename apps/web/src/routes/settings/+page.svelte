<script lang="ts">
  import { enhance } from '$app/forms';
  import SeoHead from '$components/common/SeoHead.svelte';
  import Button from '$components/common/Button.svelte';
  import { themeStore } from '$lib/stores/theme';

  export let data;
  export let form;

  let activeTab: 'profile' | 'preferences' | 'security' = 'profile';
  let isSubmitting = false;
</script>

<SeoHead
  title="Account Settings — Arabic Diraco"
  description="Manage your account profile, privacy, playback preferences, and active devices."
  noIndex={true}
/>

<div class="ad-band">
  <div class="ad-band-inner">
    <h1 class="ad-title">Settings</h1>
    <p class="ad-subtitle">Configure your public presence, playback behavior, and account security.</p>
  </div>
</div>

<div class="container settings-page">

  <!-- Settings Tabs -->
  <div class="settings-tabs" role="tablist">
    <button
      type="button"
      role="tab"
      class="tab-btn"
      class:active={activeTab === 'profile'}
      on:click={() => (activeTab = 'profile')}
      aria-selected={activeTab === 'profile'}
    >
      Profile
    </button>
    <button
      type="button"
      role="tab"
      class="tab-btn"
      class:active={activeTab === 'preferences'}
      on:click={() => (activeTab = 'preferences')}
      aria-selected={activeTab === 'preferences'}
    >
      Preferences
    </button>
    <button
      type="button"
      role="tab"
      class="tab-btn"
      class:active={activeTab === 'security'}
      on:click={() => (activeTab = 'security')}
      aria-selected={activeTab === 'security'}
    >
      Security & Devices
    </button>
  </div>

  <div class="settings-content">
    {#if activeTab === 'profile'}
      <section aria-labelledby="profile-section-title" class="settings-section">
        <h2 id="profile-section-title" class="section-title">Public Profile</h2>

        <p class="account-note">
          Your name, photo, email address and password belong to your DIRACO account and are managed centrally.
        </p>

        <dl class="account-details">
          <dt>Name</dt>
          <dd>{data.user.displayName}</dd>
          <dt>Email</dt>
          <dd>{data.user.email}</dd>
        </dl>

        {#if data.accountUrl}
          <div class="form-actions">
            <Button href={data.accountUrl} variant="primary">Manage DIRACO account</Button>
          </div>
        {/if}
      </section>
    {:else if activeTab === 'preferences'}
      <section aria-labelledby="pref-section-title" class="settings-section">
        <h2 id="pref-section-title" class="section-title">Playback & Personalization</h2>

        {#if form?.prefSuccess}
          <div class="alert alert-success">Preferences updated.</div>
        {/if}

        <form
          method="POST"
          action="?/updatePreferences"
          class="settings-form"
          use:enhance={() => {
            isSubmitting = true;
            return async ({ update }) => {
              isSubmitting = false;
              await update();
            };
          }}
        >
          <div class="form-checkbox-group">
            <label class="checkbox-container">
              <input
                type="checkbox"
                name="personalizedRecommendations"
                checked={data.preferences?.personalizedRecommendations ?? true}
              />
              <div class="checkbox-text">
                <span class="checkbox-label">Personalized Recommendations</span>
                <span class="checkbox-desc">Allow Arabic Diraco to tailor your home feed and discoveries based on reading and listening history.</span>
              </div>
            </label>

            <label class="checkbox-container">
              <input
                type="checkbox"
                name="autoplayMedia"
                checked={data.preferences?.autoplayMedia ?? false}
              />
              <div class="checkbox-text">
                <span class="checkbox-label">Continuous Media Autoplay</span>
                <span class="checkbox-desc">Automatically begin next episode or track when current playback ends.</span>
              </div>
            </label>
          </div>

          <div class="form-actions">
            <Button type="submit" variant="primary" loading={isSubmitting}>
              Save Preferences
            </Button>
          </div>
        </form>
      </section>
    {:else if activeTab === 'security'}
      <section aria-labelledby="sec-section-title" class="settings-section">
        <h2 id="sec-section-title" class="section-title">Active Devices & Security</h2>

        {#if form?.securitySuccess}
          <div class="alert alert-success">{form.message}</div>
        {/if}

        <p class="section-desc">Manage the devices and browser sessions authenticated to your Arabic Diraco account.</p>

        <div class="devices-list">
          {#if data.devices && data.devices.length > 0}
            {#each data.devices as device}
              <div class="device-card">
                <div class="device-icon">
                  <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                    <rect width="18" height="14" x="3" y="4" rx="2"/>
                    <line x1="12" y1="18" x2="12" y2="20"/>
                  </svg>
                </div>
                <div class="device-info">
                  <span class="device-name">{device.deviceName || 'Web Browser'}</span>
                  <span class="device-meta">Last active: {new Date(device.lastActiveAtUtc).toLocaleDateString()}</span>
                </div>
              </div>
            {/each}
          {:else}
            <div class="device-card current-device">
              <div class="device-icon">
                <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <rect width="18" height="14" x="3" y="4" rx="2"/>
                  <line x1="12" y1="18" x2="12" y2="20"/>
                </svg>
              </div>
              <div class="device-info">
                <span class="device-name">Current Session</span>
                <span class="device-meta">Active now</span>
              </div>
            </div>
          {/if}
        </div>

        <div class="danger-zone">
          <h3 class="danger-title">Invalidate Sessions</h3>
          <p class="danger-desc">If you suspect unauthorized access, click below to immediately revoke all refresh tokens and sessions across all other browsers and devices.</p>
          <form method="POST" action="?/revokeAllSessions" use:enhance>
            <button type="submit" class="btn-revoke">
              Revoke All Other Sessions
            </button>
          </form>
        </div>
      </section>
    {/if}
  </div>
</div>

<style>
  .settings-page {
    max-width: 760px;
    padding-top: 2rem;
    padding-bottom: 5rem;
  }

  .settings-tabs {
    display: flex;
    gap: 1.5rem;
    border-bottom: 2px solid var(--border-color);
    margin-bottom: 2.5rem;
  }

  .tab-btn {
    padding: 0.75rem 0.25rem;
    font-size: 1rem;
    font-weight: 700;
    color: var(--text-secondary);
    border-bottom: 2px solid transparent;
    margin-bottom: -2px;
    transition: all 0.15s ease;
  }

  .tab-btn:hover {
    color: var(--text-primary);
  }

  .tab-btn.active {
    color: var(--accent);
    border-bottom-color: var(--accent);
  }

  .section-title {
    font-size: 1.35rem;
    font-weight: 800;
    color: var(--text-primary);
    margin-bottom: 1.5rem;
  }

  .section-desc {
    font-size: 0.9375rem;
    color: var(--text-secondary);
    margin-bottom: 1.5rem;
  }

  .settings-form {
    display: flex;
    flex-direction: column;
    gap: 1.5rem;
  }

  .form-checkbox-group {
    display: flex;
    flex-direction: column;
    gap: 1.25rem;
    margin-bottom: 1.5rem;
  }

  .checkbox-container {
    display: flex;
    align-items: flex-start;
    gap: 0.75rem;
    cursor: pointer;
  }

  .checkbox-container input {
    margin-top: 0.25rem;
  }

  .checkbox-text {
    display: flex;
    flex-direction: column;
    gap: 0.15rem;
  }

  .checkbox-label {
    font-size: 0.9375rem;
    font-weight: 600;
    color: var(--text-primary);
  }

  .checkbox-desc {
    font-size: 0.8125rem;
    color: var(--text-secondary);
    line-height: 1.4;
  }

  .form-actions {
    margin-top: 1rem;
  }

  .account-note {
    color: var(--text-secondary);
    font-size: 0.9375rem;
    line-height: 1.5;
    margin-bottom: 1.25rem;
  }

  .account-details {
    display: grid;
    grid-template-columns: max-content 1fr;
    gap: 0.5rem 1.5rem;
    margin: 0;
  }

  .account-details dt {
    font-weight: 600;
    color: var(--text-primary);
  }

  .account-details dd {
    margin: 0;
    color: var(--text-secondary);
    overflow-wrap: anywhere;
  }

  .alert-success {
    background: var(--success-subtle);
    border: 1px solid var(--success);
    color: var(--success);
    padding: 0.75rem 1rem;
    border-radius: var(--radius-md);
    font-size: 0.875rem;
    margin-bottom: 1.5rem;
  }

  .devices-list {
    display: flex;
    flex-direction: column;
    gap: 0.75rem;
    margin-bottom: 3rem;
  }

  .device-card {
    display: flex;
    align-items: center;
    gap: 1rem;
    padding: 1rem 1.25rem;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-lg);
  }

  .device-icon {
    color: var(--text-muted);
  }

  .device-info {
    display: flex;
    flex-direction: column;
    gap: 0.15rem;
  }

  .device-name {
    font-size: 0.9375rem;
    font-weight: 700;
    color: var(--text-primary);
  }

  .device-meta {
    font-size: 0.75rem;
    color: var(--text-muted);
  }

  .danger-zone {
    padding: 1.5rem;
    border: 1px solid var(--danger);
    background: var(--danger-subtle);
    border-radius: var(--radius-xl);
  }

  .danger-title {
    font-size: 1.125rem;
    font-weight: 800;
    color: var(--danger);
    margin-bottom: 0.35rem;
  }

  .danger-desc {
    font-size: 0.875rem;
    color: var(--text-secondary);
    line-height: 1.5;
    margin-bottom: 1rem;
  }

  .btn-revoke {
    padding: 0.5rem 1.25rem;
    border-radius: var(--radius-md);
    background: var(--danger);
    color: #FFFFFF;
    font-weight: 700;
    font-size: 0.875rem;
    transition: opacity 0.15s ease;
  }

  .btn-revoke:hover {
    opacity: 0.9;
  }
</style>
