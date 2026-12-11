/**
 * Meetings are only for Dubai and the places around it. An event counts when it takes
 * place in person within MEETINGS_RADIUS_KM (default 150 km) of Dubai: that takes in
 * Sharjah, Ajman, Umm Al Quwain, Ras Al Khaimah and Abu Dhabi, and nothing abroad.
 */

export const DUBAI = { latitude: 25.2048, longitude: 55.2708 };
export const DEFAULT_RADIUS_KM = 150;

export function distanceKm(a: { latitude: number; longitude: number }, b: { latitude: number; longitude: number }): number {
  const rad = (d: number) => (d * Math.PI) / 180;
  const dLat = rad(b.latitude - a.latitude);
  const dLon = rad(b.longitude - a.longitude);
  const h = Math.sin(dLat / 2) ** 2 + Math.cos(rad(a.latitude)) * Math.cos(rad(b.latitude)) * Math.sin(dLon / 2) ** 2;
  return 2 * 6371 * Math.asin(Math.sqrt(h));
}

export function inDubaiArea(
  m: { latitude: number | null; longitude: number | null; online?: boolean },
  radiusKm = DEFAULT_RADIUS_KM
): boolean {
  if (m.online) return false;
  if (typeof m.latitude !== 'number' || typeof m.longitude !== 'number') return false;
  if (!Number.isFinite(m.latitude) || !Number.isFinite(m.longitude)) return false;
  return distanceKm(DUBAI, { latitude: m.latitude, longitude: m.longitude }) <= radiusKm;
}
