const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

const pad = (n: number) => String(n).padStart(2, '0')

/** 24-hour local time, e.g. "17:31". */
export function formatTime(value: string | number | Date): string {
  const d = new Date(value)
  return `${pad(d.getHours())}:${pad(d.getMinutes())}`
}

/** Compact local date and time, e.g. "09 Dec 17:31"; the year is added only when it is not the current one. */
export function formatStamp(value: string | number | Date): string {
  const d = new Date(value)
  const year = d.getFullYear() === new Date().getFullYear() ? '' : ` ${d.getFullYear()}`
  return `${pad(d.getDate())} ${MONTHS[d.getMonth()]}${year} ${formatTime(d)}`
}

export const monthAbbreviation = (value: string | number | Date) =>
  MONTHS[new Date(value).getMonth()]

export const dayOfMonth = (value: string | number | Date) => pad(new Date(value).getDate())

export function milesLabel(miles: number): string {
  return `${miles} ${miles === 1 ? 'mile' : 'miles'}`
}
