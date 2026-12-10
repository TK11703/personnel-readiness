import type { AddressMatch } from '../api/personnel'

interface Props {
  matches: AddressMatch[]
  /** Standardized address of the currently chosen match, if any. */
  selected?: string | null
  onChoose: (match: AddressMatch) => void
}

/** Lets an administrator pick which of several matching addresses is the right one. */
export function AddressMatchPicker({ matches, selected = null, onChoose }: Props) {
  return (
    <fieldset>
      <legend>Choose the matching address</legend>
      {matches.map((match) => (
        <p key={match.formattedAddress}>
          <label>
            <input
              type="radio"
              name="address-match"
              checked={selected === match.formattedAddress}
              onChange={() => onChoose(match)}
            />{' '}
            {match.formattedAddress}
          </label>
        </p>
      ))}
    </fieldset>
  )
}
