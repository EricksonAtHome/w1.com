<script setup lang="ts">
/** Image address with a preview. "Upload image" stores the picture with the website and fills in its address. */
const url = defineModel<string | null | undefined>({ required: true });
const props = defineProps<{ label: string; hint?: string; id: string; /** website that stores the upload; defaults to the page's website */ siteKey?: string }>();

const route = useRoute();
const client = useArabicDiracoClient();
const uploading = ref(false);
const error = ref('');
const input = ref<HTMLInputElement | null>(null);
/** The preview failed to load, e.g. a picture that only the product website serves (/illustrations/...). */
const broken = ref(false);
watch(url, () => (broken.value = false));

async function upload(event: Event) {
  const file = (event.target as HTMLInputElement).files?.[0];
  if (!file) return;
  error.value = '';
  if (file.size > 10 * 1024 * 1024) {
    error.value = 'The image is larger than 10 MB.';
    return;
  }
  uploading.value = true;
  try {
    const result = await client.uploadSiteImage(props.siteKey ?? String(route.params.key), file, file.name);
    url.value = result.url;
  } catch (err) {
    error.value = errorMessage(err);
  } finally {
    uploading.value = false;
    if (input.value) input.value.value = '';
  }
}
</script>

<template>
  <div class="site-field">
    <label class="site-label" :for="id">{{ label }}</label>
    <div class="site-image-row">
      <input :id="id" v-model="url" type="text" class="form-input" placeholder="https://… or upload an image" />
      <label class="btn btn-secondary site-upload">
        {{ uploading ? 'Uploading…' : 'Upload image' }}
        <input ref="input" type="file" accept="image/jpeg,image/png,image/webp,image/gif" :disabled="uploading" @change="upload" />
      </label>
    </div>
    <span v-if="hint" class="site-hint">{{ hint }}</span>
    <span class="site-hint">JPEG, PNG, WebP or GIF, up to 10 MB.</span>
    <p v-if="error" class="site-error">{{ error }}</p>
    <img v-if="url && !broken" :src="url" alt="" class="site-preview" @error="broken = true" />
    <span v-else-if="url" class="site-hint">No preview here. If the address is right, the website shows the picture.</span>
  </div>
</template>

<style scoped>
.site-image-row {
  display: flex;
  gap: 0.5rem;
  align-items: stretch;
}

.site-image-row .form-input {
  flex: 1;
  min-width: 0;
}

.site-upload {
  position: relative;
  display: inline-flex;
  align-items: center;
  white-space: nowrap;
  cursor: pointer;
}

.site-upload input {
  position: absolute;
  inset: 0;
  opacity: 0;
  cursor: pointer;
}
</style>
