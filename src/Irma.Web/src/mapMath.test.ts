import { describe, expect, it } from 'vitest'
import { fitRadius, toScreen, visibleTiles, worldPixel } from './mapMath'

const center = { latitude: 47.6, longitude: -122.3 }

describe('mapMath', () => {
  it('puts the centre of the range in the middle of the viewport', () => {
    const viewport = fitRadius(center, 5, 640, 420)
    const point = toScreen(viewport, center)

    expect(point.x).toBeCloseTo(320, 5)
    expect(point.y).toBeCloseTo(210, 5)
  })

  it('draws the range circle at the same size whatever the radius', () => {
    for (const miles of [0.5, 5, 50, 500]) {
      expect(fitRadius(center, miles, 640, 420).radiusPx).toBeCloseTo(420 * 0.36, 3)
    }
  })

  it('places a point at the radius exactly one radius away from the centre on screen', () => {
    const miles = 10
    const viewport = fitRadius(center, miles, 640, 420)
    // One degree of latitude is about 69.05 miles.
    const north = toScreen(viewport, { ...center, latitude: center.latitude + miles / 69.05 })

    expect(210 - north.y).toBeGreaterThan(viewport.radiusPx * 0.98)
    expect(210 - north.y).toBeLessThan(viewport.radiusPx * 1.02)
  })

  it('zooms in for small ranges and out for large ones', () => {
    expect(fitRadius(center, 1, 640, 420).zoom).toBeGreaterThan(
      fitRadius(center, 100, 640, 420).zoom,
    )
  })

  it('keeps the scale between whole zoom levels within about 0.7 and 1.4', () => {
    for (const miles of [0.3, 2, 7, 40, 300]) {
      const { scale } = fitRadius(center, miles, 640, 420)
      expect(scale).toBeGreaterThanOrEqual(0.7)
      expect(scale).toBeLessThanOrEqual(1.42)
    }
  })

  it('covers the viewport with valid tiles', () => {
    const viewport = fitRadius(center, 5, 640, 420)
    const tiles = visibleTiles(viewport)
    const limit = 2 ** viewport.zoom

    expect(tiles.length).toBeGreaterThan(0)
    for (const tile of tiles) {
      expect(tile.x).toBeGreaterThanOrEqual(0)
      expect(tile.x).toBeLessThan(limit)
      expect(tile.y).toBeGreaterThanOrEqual(0)
      expect(tile.y).toBeLessThan(limit)
    }
    expect(Math.min(...tiles.map((t) => t.left))).toBeLessThanOrEqual(0)
    expect(Math.max(...tiles.map((t) => t.left + t.size))).toBeGreaterThanOrEqual(640)
    expect(Math.min(...tiles.map((t) => t.top))).toBeLessThanOrEqual(0)
    expect(Math.max(...tiles.map((t) => t.top + t.size))).toBeGreaterThanOrEqual(420)
  })

  it('projects the equator and prime meridian to the middle of the world', () => {
    const point = worldPixel({ latitude: 0, longitude: 0 }, 2)

    expect(point.x).toBeCloseTo(512, 5)
    expect(point.y).toBeCloseTo(512, 5)
  })
})
