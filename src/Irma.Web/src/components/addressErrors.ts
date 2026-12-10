import { ApiError } from '../api/client'

/** What to tell the administrator when the API could not resolve the address; null for other errors. */
export function addressErrorMessage(error: unknown): string | null {
  if (!(error instanceof ApiError)) return null
  switch (error.problem?.code) {
    case 'address_not_found':
      return 'The address could not be located. Check it and try again.'
    case 'address_ambiguous':
      return error.problem.candidates?.length === 1
        ? 'Confirm this address below to save it.'
        : 'More than one address matches. Choose the correct one below.'
    case 'geocoding_unavailable':
      return 'Address lookup is unavailable right now. Nothing was saved; try again later.'
    default:
      return null
  }
}
