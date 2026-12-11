import type { ParamMatcher } from '@sveltejs/kit';

/** DIRACO corporate pages that live at the top level of this site. */
export const match: ParamMatcher = (param) => ['about', 'investments', 'group', 'strategy', 'contact'].includes(param);
