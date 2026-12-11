<script setup lang="ts">
definePageMeta({
  layout: 'auth',
});

useHead({
  title: 'Install',
});

const config = useRuntimeConfig();

const connectionString = ref('');
const displayName = ref('');
const email = ref('');
const username = ref('');
const password = ref('');
const confirmPassword = ref('');
const error = ref('');
const isSubmitting = ref(false);
const databaseConnected = ref(false);
const statusMessage = ref('Checking database…');
const statusLoaded = ref(false);

const publicSiteUrl = computed(() => {
  const api = String(config.public.arabicDiracoApiUrl || 'https://diraco.com');
  if (api.includes('localhost:5000')) return 'http://localhost:3000';
  return 'https://diraco.com';
});

const loadStatus = async () => {
  try {
    const status = await $fetch<{
      installed: boolean;
      databaseConnected: boolean;
      message: string;
    }>(`/api/setup/status`);
    if (status.installed) {
      await navigateTo('/login');
      return;
    }
    databaseConnected.value = status.databaseConnected;
    statusMessage.value = status.message;
  } catch {
    databaseConnected.value = false;
    statusMessage.value = 'Database is not connected. Enter a PostgreSQL connection string to install ArabicDiraco CMS.';
  } finally {
    statusLoaded.value = true;
  }
};

const handleInstall = async () => {
  error.value = '';

  if (password.value !== confirmPassword.value) {
    error.value = 'Passwords do not match.';
    return;
  }

  if (password.value.length < 8) {
    error.value = 'Password must be at least 8 characters.';
    return;
  }

  if (!databaseConnected.value && !connectionString.value.trim()) {
    error.value = 'A PostgreSQL connection string is required.';
    return;
  }

  isSubmitting.value = true;
  try {
    await $fetch('/api/setup/install', {
      method: 'POST',
      body: {
        connectionString: connectionString.value.trim() || null,
        email: email.value.trim(),
        username: username.value.trim(),
        password: password.value,
        displayName: displayName.value.trim() || username.value.trim(),
      },
    });
    await navigateTo('/login?setup=1');
  } catch (err: any) {
    const payload = err?.data?.error;
    error.value = typeof payload === 'string'
      ? payload
      : payload?.message || err?.message || 'Installation failed. Check the database connection and try again.';
  } finally {
    isSubmitting.value = false;
  }
};

await loadStatus();
</script>

<template>
  <div class="arabicdiraco-login-page">
    <div id="login">
      <h1 class="logo">
        <a :href="publicSiteUrl" title="Arabic Diraco">
          <img src="/brand/arabic-diraco-logo.svg" alt="Arabic Diraco" class="logo-img" />
        </a>
      </h1>

      <p class="install-lead">
        Welcome to ArabicDiraco CMS. Create the first administrator to finish setup.
      </p>
      <p v-if="statusLoaded" class="install-status">{{ statusMessage }}</p>

      <div v-if="error" id="login_error" role="alert">
        {{ error }}
      </div>

      <form id="loginform" method="post" @submit.prevent="handleInstall">
        <div v-if="!databaseConnected" class="field-wrap">
          <label class="field-label" for="db_url">Database</label>
          <textarea
            id="db_url"
            v-model="connectionString"
            name="database"
            rows="4"
            placeholder="postgresql://user:password@host/dbname?sslmode=require"
            autocapitalize="off"
            spellcheck="false"
            required
          />
        </div>
        <div class="field-wrap">
          <label class="field-label" for="display_name">Display name</label>
          <input
            id="display_name"
            v-model="displayName"
            type="text"
            name="displayName"
            autocomplete="name"
          />
        </div>
        <div class="field-wrap">
          <label class="field-label" for="user_email">Email</label>
          <input
            id="user_email"
            v-model="email"
            type="email"
            name="email"
            autocomplete="email"
            required
          />
        </div>
        <div class="field-wrap">
          <label class="field-label" for="user_login">Username</label>
          <input
            id="user_login"
            v-model="username"
            type="text"
            name="username"
            autocapitalize="off"
            autocomplete="username"
            required
          />
        </div>
        <div class="field-wrap">
          <label class="field-label" for="user_pass">Password</label>
          <input
            id="user_pass"
            v-model="password"
            type="password"
            name="pwd"
            autocomplete="new-password"
            minlength="8"
            required
          />
        </div>
        <div class="field-wrap">
          <label class="field-label" for="user_pass_confirm">Confirm password</label>
          <input
            id="user_pass_confirm"
            v-model="confirmPassword"
            type="password"
            name="pwd2"
            autocomplete="new-password"
            minlength="8"
            required
          />
        </div>
        <div class="forgetmenot-row">
          <button
            id="wp-submit"
            type="submit"
            class="button-primary"
            :disabled="isSubmitting || !statusLoaded"
          >
            {{ isSubmitting ? 'Installing…' : 'Install ArabicDiraco CMS' }}
          </button>
        </div>
      </form>
    </div>

    <p id="backtoblog">
      <a :href="publicSiteUrl">&larr; Go to Arabic Diraco</a>
    </p>
  </div>
</template>

<style scoped>
.arabicdiraco-login-page {
  min-height: 100vh;
  background: #f1f1f1;
  font-family: -apple-system, "Segoe UI", Arial, sans-serif;
  color: #333;
}

#login {
  width: 320px;
  padding: 8% 0 0;
  margin: 0 auto;
}

.logo {
  text-align: center;
  margin: 0 0 25px;
  font-size: inherit;
  font-weight: inherit;
}

.logo a {
  display: inline-block;
}

.logo-img {
  width: 140px;
  height: auto;
}

.install-lead,
.install-status {
  margin: 0 0 12px;
  font-size: 13px;
  line-height: 1.5;
  color: #50575e;
  text-align: left;
}

.install-status {
  margin-bottom: 20px;
}

#login_error {
  border-left: 4px solid #d63638;
  margin-bottom: 20px;
  padding: 12px;
  font-size: 13px;
  color: #1d2327;
}

#loginform {
  margin-top: 20px;
  padding: 26px 24px 46px;
  background: transparent;
  border: none;
  box-shadow: none;
}

.field-label {
  display: block;
  font-size: 14px;
  color: #777;
  margin-bottom: 4px;
}

.field-wrap {
  margin-bottom: 16px;
}

#loginform input[type="text"],
#loginform input[type="email"],
#loginform input[type="password"],
#loginform textarea {
  width: 100%;
  padding: 6px 8px;
  font-size: 17px;
  border: 1px solid #ddd;
  background: transparent;
  box-shadow: none;
  border-radius: 2px;
  color: #333;
  outline: none;
  font-family: inherit;
}

#loginform textarea {
  font-size: 13px;
  line-height: 1.4;
  resize: vertical;
  min-height: 88px;
}

#loginform input:focus,
#loginform textarea:focus {
  border-color: #5b9dd9;
  box-shadow: 0 0 0 1px #5b9dd9;
  outline: none;
}

.forgetmenot-row {
  display: flex;
  flex-direction: column;
  margin-top: 20px;
}

.button-primary {
  width: 100%;
  background: #4d8fb3;
  border: 1px solid #3e7c9e;
  color: #fff;
  font-size: 15px;
  padding: 10px 14px;
  border-radius: 3px;
  cursor: pointer;
  box-shadow: none;
}

.button-primary:hover:not(:disabled) {
  background: #4382a3;
  border-color: #38708e;
}

.button-primary:disabled {
  opacity: 0.7;
  cursor: default;
}

#backtoblog {
  width: 320px;
  margin: 16px auto 0;
  padding: 0 24px 40px;
  font-size: 13px;
  text-align: center;
}

#backtoblog a {
  color: #50575e;
  text-decoration: none;
}

#backtoblog a:hover {
  color: #135e96;
}
</style>
