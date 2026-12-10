import {
  InteractionRequiredAuthError,
  PublicClientApplication,
  type Configuration,
} from '@azure/msal-browser'
import type { AppConfig } from '../config'
import { setTokenProvider } from './tokenProvider'

export function buildMsalConfig(config: AppConfig): Configuration {
  const host = (config.authorityHost || 'https://login.microsoftonline.com').replace(/\/+$/, '')
  return {
    auth: {
      clientId: config.clientId,
      authority: `${host}/${config.tenantId}`,
      redirectUri: window.location.origin,
    },
    // Tokens live only for the browser session.
    cache: { cacheLocation: 'sessionStorage' },
  }
}

/** Creates the MSAL instance (authorization code flow with PKCE) and wires API token acquisition. */
export async function createMsal(config: AppConfig): Promise<PublicClientApplication> {
  const msal = new PublicClientApplication(buildMsalConfig(config))
  await msal.initialize()

  const redirectResult = await msal.handleRedirectPromise()
  if (redirectResult?.account) msal.setActiveAccount(redirectResult.account)
  if (!msal.getActiveAccount()) {
    const [account] = msal.getAllAccounts()
    if (account) msal.setActiveAccount(account)
  }

  setTokenProvider(async () => {
    const request = { scopes: [config.apiScope], account: msal.getActiveAccount() ?? undefined }
    try {
      return (await msal.acquireTokenSilent(request)).accessToken
    } catch (error) {
      if (error instanceof InteractionRequiredAuthError) {
        await msal.acquireTokenRedirect(request)
      }
      throw error
    }
  })

  return msal
}
