import { useEffect } from 'react'

/** Sets the tab title for the current page, e.g. "Personnel · IRMA". */
export function useDocumentTitle(title: string) {
  useEffect(() => {
    document.title = `${title} · IRMA`
    return () => {
      document.title = 'IRMA'
    }
  }, [title])
}
