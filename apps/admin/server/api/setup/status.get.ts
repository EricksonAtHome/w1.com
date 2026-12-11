export default defineEventHandler(async () => {
  const config = useRuntimeConfig();
  const base = String(
    process.env.INTERNAL_ARABICDIRACO_API_URL
    || process.env.ARABICDIRACO_API_URL
    || process.env.NUXT_ARABICDIRACO_INTERNAL_API_URL
    || config.arabicDiracoInternalApiUrl
    || config.public.arabicDiracoApiUrl
    || 'http://localhost:5000'
  ).replace(/\/$/, '');
  return await $fetch(`${base}/api/v1/setup/status`);
});
