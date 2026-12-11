import { error } from '@sveltejs/kit';
import type { PageServerLoad } from './$types';
import { canManageMeetings, isUpcoming } from '$lib/meetings/types';
import { getMeeting, inArea } from '$lib/server/meetings/store';

export const load: PageServerLoad = async ({ params, locals }) => {
  if (!/^[a-z0-9][a-z0-9-]{1,79}$/i.test(params.slug)) throw error(404, 'Meeting not found');
  const meeting = await getMeeting(params.slug).catch(() => null);
  const canManage = canManageMeetings(locals.user);
  if (!meeting || ((meeting.hidden || !inArea(meeting)) && !canManage)) throw error(404, 'Meeting not found');
  const outside = !inArea(meeting);
  return { meeting, canManage, outside, upcoming: isUpcoming(meeting) };
};
