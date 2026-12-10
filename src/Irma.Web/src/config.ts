export interface AppConfig {
  apiBaseUrl: string
  /** Sign-in host; defaults to https://login.microsoftonline.com (use https://login.microsoftonline.us in Azure Government). */
  authorityHost?: string
  tenantId: string
  clientId: string
  apiScope: string
}

let config: AppConfig = { apiBaseUrl: '', tenantId: '', clientId: '', apiScope: '' }

export function getConfig(): AppConfig {
  return config
}

export function setConfig(next: AppConfig) {
  config = next
}

/** Loads runtime settings (served as /config.json) so one build works in every environment. */
export async function loadConfig(): Promise<AppConfig> {
  const response = await fetch('/config.json', { cache: 'no-store' })
  if (!response.ok) {
    throw new Error(`Could not load /config.json (${response.status})`)
  }
  config = { ...config, ...((await response.json()) as Partial<AppConfig>) }
  return config
}
