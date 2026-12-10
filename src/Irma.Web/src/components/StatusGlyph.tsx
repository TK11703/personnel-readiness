import type { ReadinessStatus } from '../api/personnel'

/** Red is a diamond, Yellow a triangle, Green a circle, so status never depends on color alone. */
export function StatusGlyph({ status }: { status: ReadinessStatus }) {
  return (
    <svg
      className={`glyph glyph--${status}`}
      viewBox="0 0 12 12"
      aria-hidden="true"
      focusable="false"
    >
      {status === 'Red' && <polygon points="6,0.5 11.5,6 6,11.5 0.5,6" />}
      {status === 'Yellow' && <polygon points="6,1 11.5,11 0.5,11" />}
      {status === 'Green' && <circle cx="6" cy="6" r="5" />}
    </svg>
  )
}

/** The three status shapes side by side: the IRMA mark. */
export function BrandMark() {
  return (
    <svg className="brand-mark" viewBox="0 0 44 12" aria-hidden="true" focusable="false">
      <polygon className="glyph--Red" points="6,0.5 11.5,6 6,11.5 0.5,6" />
      <polygon className="glyph--Yellow" points="22,1 27.5,11 16.5,11" />
      <circle className="glyph--Green" cx="38" cy="6" r="5" />
    </svg>
  )
}
