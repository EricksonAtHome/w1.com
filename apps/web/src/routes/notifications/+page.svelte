<script lang="ts">
  import { onMount, onDestroy } from 'svelte';
  import { enhance } from '$app/forms';
  import SeoHead from '$components/common/SeoHead.svelte';
  import EmptyState from '$components/common/EmptyState.svelte';
  import { createNotificationHub } from '$lib/services/signalr';
  import type { NotificationItem } from '@arabicdiraco/sdk';

  export let data;

  let notificationsList: NotificationItem[] = data.notifications;
  let hubClient: ReturnType<typeof createNotificationHub> = null;

  onMount(() => {
    if (data.accessToken) {
      hubClient = createNotificationHub(data.accessToken, (event) => {
        notificationsList = [
          {
            id: event.id,
            title: event.title,
            message: event.message,
            type: event.type,
            targetUrl: event.targetUrl,
            isRead: false,
            createdAtUtc: event.createdAtUtc
          },
          ...notificationsList
        ];
      });
    }
  });

  onDestroy(() => {
    if (hubClient) hubClient.disconnect();
  });

  function formatDate(d: string): string {
    if (!d) return '';
    return new Date(d).toLocaleDateString(undefined, {
      month: 'short',
      day: 'numeric',
      hour: '2-digit',
      minute: '2-digit'
    });
  }
</script>

<SeoHead
  title="Notifications — Arabic Diraco"
  description="Stay updated with new publications, replies, and system alerts on Arabic Diraco."
  noIndex={true}
/>

<div class="ad-band">
  <div class="ad-band-inner">
    <div class="header-row">
      <div>
        <h1 class="ad-title">Notifications</h1>
        <p class="ad-subtitle">Alerts, mentions, and updates from creators you follow.</p>
      </div>

      {#if notificationsList.length > 0}
        <form action="?/markAllRead" method="POST" use:enhance>
          <button type="submit" class="btn-mark-all">Mark all as read</button>
        </form>
      {/if}
    </div>
  </div>
</div>

<div class="container notifications-page">

  {#if notificationsList && notificationsList.length > 0}
    <div class="notifications-list">
      {#each notificationsList as notif}
        <article class="notification-card" class:unread={!notif.isRead}>
          <div class="notif-indicator">
            {#if !notif.isRead}
              <span class="unread-dot"></span>
            {/if}
          </div>

          <div class="notif-body">
            <div class="notif-meta">
              <span class="notif-type">{notif.type}</span>
              <time datetime={notif.createdAtUtc}>{formatDate(notif.createdAtUtc)}</time>
            </div>

            <h2 class="notif-title">{notif.title}</h2>
            <p class="notif-message">{notif.message}</p>

            {#if notif.targetUrl}
              <a href={notif.targetUrl} class="notif-link">View details &rarr;</a>
            {/if}
          </div>

          {#if !notif.isRead}
            <form action="?/markRead" method="POST" use:enhance>
              <input type="hidden" name="id" value={notif.id} />
              <button type="submit" class="btn-mark-read" title="Mark as read" aria-label="Mark notification as read">
                <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <polyline points="20 6 9 17 4 12"/>
                </svg>
              </button>
            </form>
          {/if}
        </article>
      {/each}
    </div>
  {:else}
    <EmptyState
      title="All Caught Up"
      description="You have no notifications right now. When creators you follow publish new content or users reply to your comments, you'll see it here."
    />
  {/if}
</div>

<style>
  .notifications-page {
    max-width: 760px;
    padding-top: 2rem;
    padding-bottom: 5rem;
  }

  .header-row {
    display: flex;
    justify-content: space-between;
    align-items: flex-end;
    flex-wrap: wrap;
    gap: 1rem;
  }

  .btn-mark-all {
    font-size: 0.8125rem;
    font-weight: 600;
    color: var(--accent);
    padding: 0.4rem 0.8rem;
    border-radius: var(--radius-md);
    background: var(--bg-secondary);
    transition: all 0.15s ease;
  }

  .btn-mark-all:hover {
    background: var(--bg-tertiary);
  }

  .notifications-list {
    display: flex;
    flex-direction: column;
    gap: 1rem;
  }

  .notification-card {
    display: flex;
    align-items: flex-start;
    gap: 1rem;
    padding: 1.25rem;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-lg);
    transition: all 0.15s ease;
  }

  .notification-card.unread {
    border-color: var(--accent);
    background: var(--accent-subtle);
  }

  .notif-indicator {
    width: 12px;
    height: 12px;
    display: flex;
    align-items: center;
    justify-content: center;
    margin-top: 0.35rem;
  }

  .unread-dot {
    width: 8px;
    height: 8px;
    border-radius: 50%;
    background: var(--accent);
  }

  .notif-body {
    flex: 1;
    display: flex;
    flex-direction: column;
    gap: 0.25rem;
  }

  .notif-meta {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    font-size: 0.75rem;
    color: var(--text-muted);
  }

  .notif-type {
    font-weight: 700;
    text-transform: uppercase;
    color: var(--accent);
  }

  .notif-title {
    font-size: 1rem;
    font-weight: 700;
    color: var(--text-primary);
  }

  .notif-message {
    font-size: 0.875rem;
    color: var(--text-secondary);
    line-height: 1.5;
  }

  .notif-link {
    font-size: 0.8125rem;
    font-weight: 600;
    color: var(--accent);
    margin-top: 0.25rem;
  }

  .notif-link:hover {
    text-decoration: underline;
  }

  .btn-mark-read {
    color: var(--text-muted);
    padding: 0.35rem;
    border-radius: var(--radius-md);
  }

  .btn-mark-read:hover {
    color: var(--accent);
    background: var(--bg-secondary);
  }
</style>
