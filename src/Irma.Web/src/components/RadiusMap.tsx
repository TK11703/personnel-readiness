import { useCallback, useEffect, useId, useMemo, useState } from 'react'
import { fetchTile } from '../api/maps'
import type { ReadinessStatus } from '../api/personnel'
import { fitRadius, toScreen, visibleTiles, type LatLon, type TilePlacement } from '../mapMath'
import { useCurrentTheme, type Theme } from '../theme'

const WIDTH = 640
const HEIGHT = 420
const LAYER_ORDER: ReadinessStatus[] = ['Green', 'Yellow', 'Red']

export interface MapPerson {
  id: string
  name: string
  status: ReadinessStatus
  location: LatLon
}

interface Props {
  center: LatLon
  radiusMiles: number
  people: MapPerson[]
  activeId: string | null
  onActiveChange: (id: string | null) => void
}

function Tile({
  tile,
  theme,
  onLoaded,
  onFailed,
}: {
  tile: TilePlacement
  theme: Theme
  onLoaded: () => void
  onFailed: () => void
}) {
  const [url, setUrl] = useState<string | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    let objectUrl: string | undefined
    fetchTile(tile.zoom, tile.x, tile.y, theme, controller.signal)
      .then((blob) => {
        objectUrl = URL.createObjectURL(blob)
        setUrl(objectUrl)
        onLoaded()
      })
      .catch(() => {
        if (!controller.signal.aborted) onFailed()
      })
    return () => {
      controller.abort()
      if (objectUrl) URL.revokeObjectURL(objectUrl)
    }
  }, [tile.zoom, tile.x, tile.y, theme, onLoaded, onFailed])

  if (!url) return null
  return (
    <image
      href={url}
      x={tile.left}
      y={tile.top}
      width={tile.size + 0.5}
      height={tile.size + 0.5}
      preserveAspectRatio="none"
    />
  )
}

function Marker({
  status,
  x,
  y,
  size,
}: {
  status: ReadinessStatus
  x: number
  y: number
  size: number
}) {
  return (
    <g
      className={`range-map__marker glyph--${status}`}
      transform={`translate(${x - size / 2} ${y - size / 2}) scale(${size / 12})`}
    >
      {status === 'Red' && (
        <polygon points="6,0.5 11.5,6 6,11.5 0.5,6" vectorEffect="non-scaling-stroke" />
      )}
      {status === 'Yellow' && (
        <polygon points="6,1 11.5,11 0.5,11" vectorEffect="non-scaling-stroke" />
      )}
      {status === 'Green' && <circle cx="6" cy="6" r="5" vectorEffect="non-scaling-stroke" />}
    </g>
  )
}

/** The event's range circle with each linked person plotted as their status shape, over Azure Maps tiles when available. */
export function RadiusMap({ center, radiusMiles, people, activeId, onActiveChange }: Props) {
  const theme = useCurrentTheme()
  const gridId = useId().replace(/:/g, '')
  const viewport = useMemo(
    () => fitRadius(center, radiusMiles, WIDTH, HEIGHT),
    [center, radiusMiles],
  )
  const tiles = useMemo(() => visibleTiles(viewport), [viewport])
  const [loaded, setLoaded] = useState(0)
  const [failed, setFailed] = useState(0)
  const onLoaded = useCallback(() => setLoaded((n) => n + 1), [])
  const onFailed = useCallback(() => setFailed((n) => n + 1), [])

  const origin = toScreen(viewport, center)
  const active = people.find((p) => p.id === activeId)
  const activePoint = active ? toScreen(viewport, active.location) : null
  const redCount = people.filter((p) => p.status === 'Red').length

  return (
    <figure className="range-map">
      <svg
        viewBox={`0 0 ${WIDTH} ${HEIGHT}`}
        role="img"
        aria-label={`Map of the event range: ${people.length} personnel within ${radiusMiles} miles, ${redCount} Red`}
        onMouseLeave={() => onActiveChange(null)}
      >
        <defs>
          <pattern id={gridId} width="40" height="40" patternUnits="userSpaceOnUse">
            <path d="M40 0H0V40" className="range-map__grid" />
          </pattern>
        </defs>
        <rect width={WIDTH} height={HEIGHT} className="range-map__ground" />
        <rect width={WIDTH} height={HEIGHT} fill={`url(#${gridId})`} />
        {tiles.map((tile) => (
          <Tile
            key={`${theme}:${tile.key}`}
            tile={tile}
            theme={theme}
            onLoaded={onLoaded}
            onFailed={onFailed}
          />
        ))}

        <circle cx={origin.x} cy={origin.y} r={viewport.radiusPx} className="range-map__range" />
        <circle cx={origin.x} cy={origin.y} r={viewport.radiusPx / 2} className="range-map__ring" />
        <text
          x={origin.x}
          y={origin.y - viewport.radiusPx - 8}
          className="range-map__scale"
          textAnchor="middle"
        >
          {radiusMiles} mi
        </text>
        <text
          x={origin.x}
          y={origin.y - viewport.radiusPx / 2 - 6}
          className="range-map__scale"
          textAnchor="middle"
        >
          {radiusMiles / 2} mi
        </text>

        <g className="range-map__center" aria-hidden="true">
          <path
            d={`M${origin.x - 10} ${origin.y}H${origin.x + 10}M${origin.x} ${origin.y - 10}V${origin.y + 10}`}
          />
          <circle cx={origin.x} cy={origin.y} r="4" />
        </g>

        {LAYER_ORDER.flatMap((status) =>
          people
            .filter((p) => p.status === status && p.id !== activeId)
            .map((person) => {
              const point = toScreen(viewport, person.location)
              return (
                <g
                  key={person.id}
                  aria-hidden="true"
                  onMouseEnter={() => onActiveChange(person.id)}
                >
                  <Marker
                    status={person.status}
                    x={point.x}
                    y={point.y}
                    size={person.status === 'Red' ? 18 : 14}
                  />
                </g>
              )
            }),
        )}

        {active && activePoint && (
          <g aria-hidden="true">
            <circle cx={activePoint.x} cy={activePoint.y} r="16" className="range-map__halo" />
            <Marker status={active.status} x={activePoint.x} y={activePoint.y} size={20} />
            <text x={activePoint.x + 16} y={activePoint.y + 4} className="range-map__label">
              {active.name}
            </text>
          </g>
        )}
      </svg>
      <figcaption>
        {failed > 0 && loaded === 0
          ? 'Base map unavailable. Showing range and positions only.'
          : loaded > 0
            ? 'Base map © Microsoft Azure Maps'
            : 'Range and positions'}
      </figcaption>
    </figure>
  )
}
