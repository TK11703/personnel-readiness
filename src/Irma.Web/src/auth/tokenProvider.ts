type TokenProvider = () => Promise<string>

let provider: TokenProvider = () =>
  Promise.reject(new Error('No token provider has been registered'))

export function setTokenProvider(next: TokenProvider) {
  provider = next
}

export function getAccessToken(): Promise<string> {
  return provider()
}
