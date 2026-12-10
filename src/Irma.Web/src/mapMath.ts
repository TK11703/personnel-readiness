const EARTH_CIRCUMFERENCE_METERS = 40_075_016.686
const METERS_PER_MILE = 1609.344
const MAX_ZOOM = 19

export const TILE_SIZE = 256

export interface LatLon {
  latitude: number
  longitude: number
}

export interface Viewport {
  /** Tile zoom level used to request imagery. */
  zoom: number
  /** Screen pixels per tile pixel (about 0.7 to 1.4), so the radius fits exactly between whole zoom levels. */
  scale: number
  /** Centre in world pixels at `zoom`. */
  center: { x: number; y: number }
  width: number
  height: number
  /** Radius of the range circle on screen, in pixels. */
  radiusPx: number
}

export interface TilePlacement {
  key: string
  zoom: number
  x: number
  y: number
  left: number
  top: number
  size: number
}

const clamp = (value: number, min: number, max: number) => Math.min(max, Math.max(min, value))

/** Web Mercator position in pixels of the whole world at a zoom level. */
export function worldPixel(point: LatLon, zoom: number) {
  const worldSize = TILE_SIZE * 2 ** zoom
  const sin = clamp(Math.sin((point.latitude * Math.PI) / 180), -0.9999, 0.9999)
  return {
    x: ((point.longitude + 180) / 360) * worldSize,
    y: (0.5 - Math.log((1 + sin) / (1 - sin)) / (4 * Math.PI)) * worldSize,
  }
}

/** Chooses a zoom and scale so a circle of `radiusMiles` around `center` fills about 72% of the shorter side. */
export function fitRadius(
  center: LatLon,
  radiusMiles: number,
  width: number,
  height: number,
): Viewport {
  const radiusMeters = Math.max(radiusMiles, 0.01) * METERS_PER_MILE
  const targetPx = Math.min(width, height) * 0.36
  const cos = Math.cos((center.latitude * Math.PI) / 180)
  const ideal = clamp(
    Math.log2((EARTH_CIRCUMFERENCE_METERS * cos * targetPx) / (TILE_SIZE * radiusMeters)),
    0,
    MAX_ZOOM + 0.5,
  )
  const zoom = clamp(Math.round(ideal), 0, MAX_ZOOM)
  const scale = 2 ** (ideal - zoom)
  return {
    zoom,
    scale,
    center: worldPixel(center, zoom),
    width,
    height,
    radiusPx: (radiusMeters * scale * TILE_SIZE * 2 ** zoom) / (EARTH_CIRCUMFERENCE_METERS * cos),
  }
}

export function toScreen(viewport: Viewport, point: LatLon) {
  const world = worldPixel(point, viewport.zoom)
  return {
    x: viewport.width / 2 + (world.x - viewport.center.x) * viewport.scale,
    y: viewport.height / 2 + (world.y - viewport.center.y) * viewport.scale,
  }
}

/** The tiles that cover the viewport, positioned in screen pixels. */
export function visibleTiles(viewport: Viewport): TilePlacement[] {
  const { zoom, scale, center, width, height } = viewport
  const tilesPerSide = 2 ** zoom
  const halfWidth = width / 2 / scale
  const halfHeight = height / 2 / scale
  const first = {
    x: Math.floor((center.x - halfWidth) / TILE_SIZE),
    y: Math.floor((center.y - halfHeight) / TILE_SIZE),
  }
  const last = {
    x: Math.floor((center.x + halfWidth) / TILE_SIZE),
    y: Math.floor((center.y + halfHeight) / TILE_SIZE),
  }

  const tiles: TilePlacement[] = []
  for (let ty = first.y; ty <= last.y; ty++) {
    if (ty < 0 || ty >= tilesPerSide) continue
    for (let tx = first.x; tx <= last.x; tx++) {
      const wrapped = ((tx % tilesPerSide) + tilesPerSide) % tilesPerSide
      tiles.push({
        key: `${zoom}/${wrapped}/${ty}@${tx}`,
        zoom,
        x: wrapped,
        y: ty,
        left: width / 2 + (tx * TILE_SIZE - center.x) * scale,
        top: height / 2 + (ty * TILE_SIZE - center.y) * scale,
        size: TILE_SIZE * scale,
      })
    }
  }
  return tiles
}
