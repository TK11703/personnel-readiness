import { getAccessToken } from '../auth/tokenProvider'
import { getConfig } from '../config'
import type { Theme } from '../theme'

/** Fetches one base-map tile through the IRMA API (which holds the Azure Maps credential). */
export async function fetchTile(
  zoom: number,
  x: number,
  y: number,
  theme: Theme,
  signal: AbortSignal,
): Promise<Blob> {
  const token = await getAccessToken()
  const base = getConfig().apiBaseUrl || window.location.origin
  const url = new URL(`/api/v1/maps/tiles/${zoom}/${x}/${y}`, base)
  url.searchParams.set('theme', theme)

  const response = await fetch(url, { headers: { Authorization: `Bearer ${token}` }, signal })
  if (!response.ok) throw new Error(`Map tile unavailable (${response.status})`)
  return response.blob()
}
