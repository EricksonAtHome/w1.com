import { error, fail, redirect } from '@sveltejs/kit';
import type { Actions, PageServerLoad } from './$types';
import { canManageMeetings, isUpcoming, lumaSlug } from '$lib/meetings/types';
import { LumaError, lumaApiKey } from '$lib/server/meetings/luma';
import { deleteMeeting, getMeeting, importFromLuma, inArea, listMeetings, lumaCity, meetingsAvailable, meetingsRadiusKm, setHidden, syncLuma } from '$lib/server/meetings/store';

function guard(locals: App.Locals) {
  if (!locals.user) throw redirect(303, '/login?redirectTo=/meetings/manage');
  if (!canManageMeetings(locals.user)) throw error(403, 'Only editors can manage meetings');
  return locals.user;
}

function slugField(form: FormData): string | null {
  const s = String(form.get('slug') ?? '');
  return /^[a-z0-9][a-z0-9-]{1,79}$/i.test(s) ? s : null;
}

function problem(err: unknown, fallback: string) {
  if (err instanceof LumaError) return fail(err.status >= 500 ? 502 : 400, { error: err.message });
  return fail(500, { error: fallback });
}

export const load: PageServerLoad = async ({ locals }) => {
  guard(locals);
  const all = (await listMeetings({ all: true }).catch(() => [])).map((m) => ({ ...m, outside: !inArea(m) }));
  const now = Date.now();
  return {
    available: meetingsAvailable(),
    apiSync: Boolean(lumaApiKey()),
    city: lumaCity(),
    radiusKm: meetingsRadiusKm(),
    upcoming: all.filter((m) => isUpcoming(m, now)),
    past: all.filter((m) => !isUpcoming(m, now)).reverse()
  };
};

export const actions: Actions = {
  add: async ({ request, locals }) => {
    const user = guard(locals);
    const form = await request.formData();
    const link = String(form.get('url') ?? '').slice(0, 300);
    const slug = lumaSlug(link);
    if (!slug) return fail(400, { error: 'Paste the link of a Luma event, like https://luma.com/abc123.', url: link });
    try {
      const event = await importFromLuma(slug, user.id);
      return { added: event.name };
    } catch (err) {
      return problem(err, 'The meeting could not be added.');
    }
  },
  refresh: async ({ request, locals }) => {
    guard(locals);
    const slug = slugField(await request.formData());
    if (!slug || !(await getMeeting(slug))) return fail(404, { error: 'Meeting not found.' });
    try {
      const event = await importFromLuma(slug, null);
      return { refreshed: event.name };
    } catch (err) {
      return problem(err, 'The meeting could not be refreshed.');
    }
  },
  hide: async ({ request, locals }) => {
    guard(locals);
    const form = await request.formData();
    const slug = slugField(form);
    if (!slug) return fail(400, { error: 'Meeting not found.' });
    await setHidden(slug, form.get('hidden') === '1');
    return {};
  },
  remove: async ({ request, locals }) => {
    guard(locals);
    const slug = slugField(await request.formData());
    const meeting = slug ? await getMeeting(slug) : null;
    if (!meeting) return fail(404, { error: 'Meeting not found.' });
    // meetings from the Luma calendar would come back with the next sync: hide those instead
    if (meeting.source === 'api') await setHidden(meeting.slug, true);
    else await deleteMeeting(meeting.slug);
    return {};
  },
  sync: async ({ locals }) => {
    guard(locals);
    try {
      const r = await syncLuma();
      return { synced: r.found, newCount: r.added, removedCount: r.removed, skippedCount: r.skipped };
    } catch (err) {
      return problem(err, 'Luma could not be read.');
    }
  }
};
