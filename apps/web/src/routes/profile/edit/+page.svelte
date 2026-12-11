<script lang="ts">
  import { enhance } from '$app/forms';
  import { page } from '$app/stores';
  import SeoHead from '$components/common/SeoHead.svelte';
  import { interestOptions } from '$lib/profile/interests';
  import { checkUsernameFormat, USERNAME_HINT, USERNAME_MAX } from '$lib/profile/username';

  export let data;
  export let form;

  $: profile = data.profile;
  $: errors = (form?.errors ?? {}) as Record<string, string | undefined>;
  $: values = form?.values;

  let username = data.profile?.username ?? '';
  let displayName = data.profile?.displayName ?? data.user.displayName;
  let bio = data.profile?.bio ?? '';
  let location = data.profile?.location ?? '';
  let website = data.profile?.website ?? '';
  let interests: string[] = [...(data.profile?.interests ?? [])];
  let saving = false;

  // after a failed save, show what the member typed
  $: if (values) {
    username = values.username;
    displayName = values.displayName;
    bio = values.bio;
    location = values.location;
    website = values.website;
    interests = values.interests;
  }

  // live username check
  type Status = { state: 'idle' | 'checking' | 'ok' | 'bad'; text: string };
  let status: Status = { state: 'idle', text: '' };
  let timer: ReturnType<typeof setTimeout> | undefined;
  let seq = 0;

  function onUsernameInput() {
    clearTimeout(timer);
    const local = checkUsernameFormat(username);
    if (!local.ok) {
      status = { state: 'bad', text: local.error };
      return;
    }
    if (local.username === profile?.username) {
      status = { state: 'idle', text: 'This is your current username.' };
      return;
    }
    status = { state: 'checking', text: 'Checking…' };
    const mine = ++seq;
    timer = setTimeout(async () => {
      try {
        const res = await fetch(`/api/username?u=${encodeURIComponent(local.username)}`);
        const body = await res.json();
        if (mine !== seq) return;
        status = body.available
          ? { state: 'ok', text: `${local.username} is available.` }
          : { state: 'bad', text: body.error ?? 'This username is not available.' };
      } catch {
        if (mine === seq) status = { state: 'idle', text: '' };
      }
    }, 350);
  }

  $: preview = checkUsernameFormat(username);
  $: origin = $page.url.origin.replace(/^https?:\/\//, '');
</script>

<SeoHead title="Edit profile — Arabic Diraco" description="Edit your Arabic Diraco profile." noIndex={true} />

<div class="au-page edit">
  <header class="edit-head">
    <a href="/profile" class="au-round sm ghost" aria-label="Back to dashboard">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m15 6-6 6 6 6" /></svg>
    </a>
    <h1 class="edit-title">Edit profile</h1>
  </header>

  {#if !profile}
    <p class="edit-note">Profiles can't be edited right now. Please try again later.</p>
  {:else}
    <div class="edit-grid">
      <form
        method="POST"
        class="edit-form"
        use:enhance={() => {
          saving = true;
          return async ({ update }) => {
            await update({ reset: false });
            saving = false;
          };
        }}
      >
        <section class="card">
          <h2 class="card-title">Your address</h2>
          <label class="field" for="username">
            <span class="label">Username</span>
            <span class="prefix-input" class:bad={status.state === 'bad' || errors.username}>
              <span class="prefix">{origin}/p/</span>
              <input
                id="username"
                name="username"
                bind:value={username}
                on:input={onUsernameInput}
                maxlength={USERNAME_MAX + 2}
                autocomplete="off"
                autocapitalize="off"
                spellcheck="false"
                required
                aria-describedby="username-help"
              />
            </span>
            <span id="username-help" class="help {errors.username ? 'bad' : status.state}" aria-live="polite">
              {errors.username ?? (status.text || USERNAME_HINT)}
            </span>
            {#if preview.ok && preview.username !== profile.username}
              <span class="help">Your old address will forward to the new one, until someone else takes it.</span>
            {/if}
          </label>
        </section>

        <section class="card">
          <h2 class="card-title">About you</h2>
          <label class="field" for="displayName">
            <span class="label">Name</span>
            <input id="displayName" name="displayName" bind:value={displayName} maxlength="60" required />
            {#if errors.displayName}<span class="help bad">{errors.displayName}</span>{/if}
          </label>

          <label class="field" for="bio">
            <span class="label">Bio <em>{bio.length}/280</em></span>
            <textarea id="bio" name="bio" bind:value={bio} maxlength="280" rows="4" placeholder="A few words about you"></textarea>
          </label>

          <div class="two">
            <label class="field" for="location">
              <span class="label">Location</span>
              <input id="location" name="location" bind:value={location} maxlength="60" placeholder="City, country" />
            </label>
            <label class="field" for="website">
              <span class="label">Website</span>
              <input id="website" name="website" bind:value={website} maxlength="200" placeholder="example.com" inputmode="url" />
              {#if errors.website}<span class="help bad">{errors.website}</span>{/if}
            </label>
          </div>
        </section>

        <section class="card">
          <h2 class="card-title">Interests</h2>
          <p class="help">Shown on your public profile.</p>
          <div class="chips">
            {#each interestOptions as o}
              <label class="chip">
                <input type="checkbox" name="interests" value={o.id} bind:group={interests} />
                <span>{o.label}</span>
              </label>
            {/each}
          </div>
        </section>

        <div class="actions">
          <a href="/profile" class="btn ghost">Cancel</a>
          <button type="submit" class="btn" disabled={saving || status.state === 'bad' || status.state === 'checking'}>
            {saving ? 'Saving…' : 'Save profile'}
          </button>
        </div>
      </form>

      <aside class="side">
        <div class="card preview">
          <span class="pv-avatar">
            {#if data.user.avatarUrl}<img src={data.user.avatarUrl} alt="" />{:else}{(displayName || '?').charAt(0).toUpperCase()}{/if}
          </span>
          <p class="pv-name">{displayName || 'Your name'}</p>
          <p class="pv-handle">@{preview.ok ? preview.username : username}</p>
          {#if bio}<p class="pv-bio">{bio}</p>{/if}
          <a class="pv-link" href="/p/{profile.username}">View public profile</a>
        </div>
        <p class="help side-note">
          Your photo and e-mail come from your DIRACO account.
          {#if data.accountUrl}<a href={data.accountUrl} rel="noopener">Change them there</a>.{/if}
        </p>
      </aside>
    </div>
  {/if}
</div>

<style>
  .edit-head {
    display: flex;
    align-items: center;
    gap: 0.875rem;
    margin-bottom: 1.75rem;
  }

  .edit-title {
    margin: 0;
    font-family: var(--ad-heading-font);
    font-size: clamp(1.75rem, 4vw, 2.25rem);
    font-weight: 800;
    color: var(--ad-navy);
  }

  .edit-note {
    padding: 1rem 1.25rem;
    border-radius: 0.75rem;
    background: var(--ad-band);
  }

  .edit-grid {
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 20rem);
    gap: 3rem;
    align-items: start;
  }

  .edit-form {
    display: grid;
    gap: 1.25rem;
    min-width: 0;
  }

  .card {
    padding: 1.5rem;
    border: 1px solid var(--ad-line);
    border-radius: 1rem;
    background: #ffffff;
  }

  .card-title {
    margin: 0 0 1rem;
    font-family: var(--ad-heading-font);
    font-size: 1.125rem;
    font-weight: 700;
    color: var(--ad-navy);
  }

  .field {
    display: flex;
    flex-direction: column;
    gap: 0.375rem;
    margin-top: 1rem;
    min-width: 0;
  }

  .card-title + .field {
    margin-top: 0;
  }

  .label {
    display: flex;
    justify-content: space-between;
    font-size: 0.875rem;
    font-weight: 600;
    color: var(--ad-navy);
  }

  .label em {
    font-style: normal;
    font-weight: 500;
    color: var(--ad-muted);
  }

  input:not([type='checkbox']),
  textarea {
    width: 100%;
    min-width: 0;
    padding: 0.75rem 0.875rem;
    border: 1px solid var(--ad-line);
    border-radius: 0.625rem;
    background: #ffffff;
    font: inherit;
    font-size: 1rem;
    color: var(--ad-text);
  }

  textarea {
    resize: vertical;
  }

  input:focus,
  textarea:focus {
    outline: none;
    border-color: var(--ad-palm);
    box-shadow: 0 0 0 3px rgba(77, 116, 164, 0.15);
  }

  .prefix-input {
    display: flex;
    align-items: center;
    border: 1px solid var(--ad-line);
    border-radius: 0.625rem;
    overflow: hidden;
    background: var(--ad-band);
  }

  .prefix-input:focus-within {
    border-color: var(--ad-palm);
    box-shadow: 0 0 0 3px rgba(77, 116, 164, 0.15);
  }

  .prefix-input.bad {
    border-color: #d92d20;
  }

  .prefix {
    flex: 0 1 auto;
    min-width: 0;
    padding: 0 0.25rem 0 0.875rem;
    font-size: 0.9375rem;
    color: var(--ad-muted);
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .prefix-input input {
    flex: 1 0 8rem;
    border: 0;
    border-radius: 0;
    padding-left: 0.25rem;
    box-shadow: none !important;
  }

  .help {
    font-size: 0.8125rem;
    color: var(--ad-muted);
  }

  .help.bad {
    color: #b42318;
  }

  .help.ok {
    color: #1f8a4c;
  }

  .two {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 0 1rem;
  }

  .chips {
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem;
    margin-top: 0.75rem;
  }

  .chip input {
    position: absolute;
    opacity: 0;
    pointer-events: none;
  }

  .chip span {
    display: inline-block;
    padding: 0.5rem 1rem;
    border-radius: 0.5rem;
    background: var(--ad-band);
    font-size: 0.9375rem;
    font-weight: 600;
    color: var(--ad-navy);
    cursor: pointer;
    transition: background 0.15s ease, color 0.15s ease;
  }

  .chip input:checked + span {
    background: var(--ad-navy);
    color: #ffffff;
  }

  .chip input:focus-visible + span {
    outline: 2px solid var(--ad-palm);
    outline-offset: 2px;
  }

  .actions {
    display: flex;
    justify-content: flex-end;
    gap: 0.75rem;
  }

  .btn {
    display: inline-flex;
    align-items: center;
    padding: 0.75rem 1.5rem;
    border: 0;
    border-radius: 0.5rem;
    background: var(--ad-navy);
    font: inherit;
    font-weight: 700;
    color: #ffffff;
    text-decoration: none;
    cursor: pointer;
  }

  .btn:hover:not(:disabled) {
    background: var(--ad-palm);
  }

  .btn:disabled {
    opacity: 0.5;
    cursor: not-allowed;
  }

  .btn.ghost {
    background: var(--ad-band);
    color: var(--ad-navy);
  }

  .side {
    position: sticky;
    top: 7rem;
    min-width: 0;
  }

  .preview {
    display: flex;
    flex-direction: column;
    align-items: center;
    text-align: center;
    background: linear-gradient(180deg, #f7f9fb, #ffffff);
  }

  .pv-avatar {
    display: grid;
    place-items: center;
    width: 5rem;
    height: 5rem;
    overflow: hidden;
    border-radius: 50%;
    background: var(--ad-palm);
    color: #ffffff;
    font-family: var(--ad-heading-font);
    font-size: 1.75rem;
    font-weight: 700;
    box-shadow: 0 0 0 4px #ffffff, 0 8px 20px rgba(16, 18, 24, 0.12);
  }

  .pv-avatar img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  .pv-name {
    margin: 0.875rem 0 0;
    font-family: var(--ad-heading-font);
    font-size: 1.25rem;
    font-weight: 700;
    color: var(--ad-navy);
    overflow-wrap: anywhere;
  }

  .pv-handle {
    margin: 0.125rem 0 0;
    color: var(--ad-muted);
    overflow-wrap: anywhere;
  }

  .pv-bio {
    margin: 0.75rem 0 0;
    font-size: 0.9375rem;
    color: #4f5b68;
    overflow-wrap: anywhere;
  }

  .pv-link {
    margin-top: 1rem;
    font-weight: 600;
    color: var(--ad-palm);
  }

  .side-note {
    margin: 0.875rem 0.25rem 0;
  }

  .side-note a {
    color: var(--ad-palm);
  }

  @media (max-width: 860px) {
    .edit-grid {
      grid-template-columns: minmax(0, 1fr);
    }

    .side {
      position: static;
      order: -1;
    }
  }

  @media (max-width: 560px) {
    .card {
      padding: 1.125rem;
    }

    .two {
      grid-template-columns: minmax(0, 1fr);
    }

    .prefix {
      max-width: 45%;
    }
  }
</style>
