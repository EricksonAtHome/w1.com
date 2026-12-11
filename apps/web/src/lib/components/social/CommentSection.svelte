<script lang="ts">
  import { page } from '$app/stores';
  import { getBrowserClient } from '$lib/api';
  import type { ArticleComment, ContentType } from '@arabicdiraco/sdk';

  export let contentId: string;
  export let contentType: ContentType = 'Article';
  export let comments: ArticleComment[] = [];

  let newCommentText = '';
  let isSubmitting = false;
  let replyToId: string | null = null;
  let replyText = '';

  // only signed-in readers can write; everyone can read
  $: signedIn = Boolean($page.data.user);
  $: loginHref = `/login?redirectTo=${encodeURIComponent($page.url.pathname + '#comments')}`;

  async function handleSubmitComment(e: Event) {
    e.preventDefault();
    if (!newCommentText.trim() || isSubmitting) return;
    isSubmitting = true;

    try {
      const client = getBrowserClient();
      const created = await client.postComment({
        contentId,
        contentType,
        text: newCommentText.trim()
      });
      comments = [created, ...comments];
      newCommentText = '';
    } catch {
      alert('Unable to post comment. Please ensure you are signed in.');
    } finally {
      isSubmitting = false;
    }
  }

  async function handleSubmitReply(parentId: string) {
    if (!replyText.trim() || isSubmitting) return;
    isSubmitting = true;

    try {
      const client = getBrowserClient();
      const created = await client.postComment({
        contentId,
        contentType,
        text: replyText.trim(),
        parentCommentId: parentId
      });

      // Insert reply into parent comment
      comments = comments.map(c => {
        if (c.id === parentId) {
          return {
            ...c,
            replies: [...(c.replies || []), created]
          };
        }
        return c;
      });

      replyToId = null;
      replyText = '';
    } catch {
      alert('Unable to post reply. Please ensure you are signed in.');
    } finally {
      isSubmitting = false;
    }
  }

  function formatDate(d: string): string {
    if (!d) return '';
    const date = new Date(d);
    return date.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
  }
</script>

<section class="comment-section" aria-label="Comments Discussion">
  <h3 class="section-title">Comments ({comments.length})</h3>

  <!-- New Comment Form (signed-in readers only) -->
  {#if signedIn}
  <form class="comment-form" on:submit={handleSubmitComment}>
    <textarea
      bind:value={newCommentText}
      placeholder="Share your thoughts on this story..."
      rows="3"
      class="comment-textarea"
      aria-label="Add a comment"
      required
    ></textarea>
    <div class="form-actions">
      <button type="submit" class="submit-btn" disabled={isSubmitting || !newCommentText.trim()}>
        {isSubmitting ? 'Posting...' : 'Post Comment'}
      </button>
    </div>
  </form>
  {:else}
    <div class="comment-login">
      <p class="comment-login-text">Log in to join the conversation.</p>
      <div class="comment-login-actions">
        <a class="submit-btn" href={loginHref} data-sveltekit-reload>Log in</a>
        <a class="cancel-btn" href="/register?redirectTo={encodeURIComponent($page.url.pathname)}" data-sveltekit-reload>Become a member</a>
      </div>
    </div>
  {/if}

  <!-- Comments List -->
  <div class="comments-list">
    {#if comments.length === 0}
      <p class="no-comments">No comments yet. Be the first to start the conversation.</p>
    {:else}
      {#each comments as comment (comment.id)}
        <div class="comment-item">
          <div class="comment-header">
            <div class="comment-avatar">
              {#if comment.userAvatarUrl}
                <img src={comment.userAvatarUrl} alt="" class="avatar-img" />
              {:else}
                <div class="avatar-fallback">{comment.userName ? comment.userName[0].toUpperCase() : 'U'}</div>
              {/if}
            </div>
            <div class="comment-meta">
              <span class="user-name">{comment.userName}</span>
              <time class="comment-time">{formatDate(comment.createdAtUtc)}</time>
            </div>
          </div>

          <p class="comment-text">{comment.text}</p>

          {#if signedIn}
          <div class="comment-actions">
            <button
              type="button"
              class="reply-trigger-btn"
              on:click={() => (replyToId = replyToId === comment.id ? null : comment.id)}
            >
              Reply
            </button>
          </div>
          {/if}

          <!-- Reply Box -->
          {#if signedIn && replyToId === comment.id}
            <div class="reply-form">
              <textarea
                bind:value={replyText}
                placeholder="Reply to {comment.userName}..."
                rows="2"
                class="comment-textarea reply-textarea"
                aria-label="Reply to comment"
              ></textarea>
              <div class="form-actions">
                <button
                  type="button"
                  class="cancel-btn"
                  on:click={() => (replyToId = null)}
                >
                  Cancel
                </button>
                <button
                  type="button"
                  class="submit-btn"
                  on:click={() => handleSubmitReply(comment.id)}
                  disabled={isSubmitting || !replyText.trim()}
                >
                  Reply
                </button>
              </div>
            </div>
          {/if}

          <!-- Nested Replies -->
          {#if comment.replies && comment.replies.length > 0}
            <div class="replies-list">
              {#each comment.replies as reply (reply.id)}
                <div class="reply-item">
                  <div class="comment-header">
                    <span class="user-name">{reply.userName}</span>
                    <time class="comment-time">{formatDate(reply.createdAtUtc)}</time>
                  </div>
                  <p class="comment-text">{reply.text}</p>
                </div>
              {/each}
            </div>
          {/if}
        </div>
      {/each}
    {/if}
  </div>
</section>

<style>
  .comment-section {
    margin-top: 3rem;
    padding-top: 2rem;
    border-top: 1px solid var(--border-color);
  }

  .section-title {
    font-size: 1.35rem;
    font-weight: 700;
    color: var(--text-primary);
    margin-bottom: 1.5rem;
  }

  .comment-login {
    display: flex;
    align-items: center;
    justify-content: space-between;
    flex-wrap: wrap;
    gap: 0.75rem 1rem;
    background: var(--ad-band);
    border-radius: var(--radius-lg);
    padding: 1rem 1.25rem;
    margin-bottom: 2rem;
  }

  .comment-login-text {
    margin: 0;
    font-weight: 600;
    color: var(--ad-navy);
  }

  .comment-login-actions {
    display: flex;
    gap: 0.5rem;
  }

  .comment-login-actions a {
    display: inline-flex;
    align-items: center;
    text-decoration: none;
  }

  .comment-form {
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-lg);
    padding: 1rem;
    margin-bottom: 2rem;
  }

  .comment-textarea {
    width: 100%;
    padding: 0.75rem;
    border: 1px solid var(--border-subtle);
    border-radius: var(--radius-md);
    background: var(--bg-secondary);
    color: var(--text-primary);
    font-size: 0.9375rem;
    line-height: 1.5;
    resize: vertical;
  }

  .comment-textarea:focus {
    outline: none;
    border-color: var(--border-focus);
    background: var(--bg-primary);
  }

  .form-actions {
    display: flex;
    justify-content: flex-end;
    gap: 0.5rem;
    margin-top: 0.75rem;
  }

  .submit-btn {
    padding: 0.45rem 1.2rem;
    font-size: 0.875rem;
    font-weight: 600;
    background: var(--accent);
    color: #FFFFFF;
    border-radius: var(--radius-md);
    transition: opacity 0.15s ease;
  }

  .submit-btn:disabled {
    opacity: 0.5;
    cursor: not-allowed;
  }

  .cancel-btn {
    padding: 0.45rem 1rem;
    font-size: 0.875rem;
    font-weight: 500;
    color: var(--text-secondary);
    border-radius: var(--radius-md);
  }

  .comments-list {
    display: flex;
    flex-direction: column;
    gap: 1.5rem;
  }

  .no-comments {
    color: var(--text-muted);
    font-size: 0.9375rem;
    padding: 1.5rem 0;
  }

  .comment-item {
    padding: 1.25rem;
    background: var(--bg-card);
    border: 1px solid var(--border-color);
    border-radius: var(--radius-lg);
  }

  .comment-header {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    margin-bottom: 0.6rem;
  }

  .comment-avatar {
    width: 32px;
    height: 32px;
    border-radius: 50%;
    overflow: hidden;
  }

  .avatar-img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .avatar-fallback {
    width: 100%;
    height: 100%;
    background: var(--bg-tertiary);
    color: var(--text-primary);
    display: flex;
    align-items: center;
    justify-content: center;
    font-weight: 700;
    font-size: 0.8rem;
  }

  .user-name {
    font-weight: 600;
    font-size: 0.875rem;
    color: var(--text-primary);
  }

  .comment-time {
    font-size: 0.75rem;
    color: var(--text-muted);
    margin-left: 0.25rem;
  }

  .comment-text {
    font-size: 0.9375rem;
    color: var(--text-secondary);
    line-height: 1.5;
    margin-bottom: 0.75rem;
  }

  .reply-trigger-btn {
    font-size: 0.75rem;
    font-weight: 600;
    color: var(--accent);
  }

  .reply-form {
    margin-top: 1rem;
    padding-top: 0.75rem;
    border-top: 1px solid var(--border-subtle);
  }

  .replies-list {
    margin-top: 1rem;
    padding-left: 1.5rem;
    border-left: 2px solid var(--border-color);
    display: flex;
    flex-direction: column;
    gap: 1rem;
  }

  .reply-item {
    background: var(--bg-secondary);
    padding: 0.75rem 1rem;
    border-radius: var(--radius-md);
  }
</style>
