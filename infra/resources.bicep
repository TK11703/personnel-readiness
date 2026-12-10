param environmentName string
param location string
param tags object
param entraTenantId string
param entraApiClientId string
param entraWebClientId string
param entraApiScope string
param sqlServerFqdn string
param sqlDatabaseName string
param githubRepository string
param githubEnvironment string
// Azure Maps (address geocoding). Defaults are the commercial cloud; Azure Government needs its own values.
param azureMapsLocation string = 'global'
param azureMapsEndpoint string = 'https://atlas.microsoft.com'
param azureMapsTokenScope string = 'https://atlas.microsoft.com/.default'
// When set, the API uses this existing Maps account (it is granted the reader role) and no account is created.
param existingMapsAccountName string = ''
param existingMapsResourceGroup string = ''
// Months without a status update before a person needs attention; the API validates the range at startup.
param statusStaleAfterMonths string = '3'

var useExistingMaps = !empty(existingMapsAccountName)

var token = toLower(uniqueString(subscription().id, environmentName))
var acrPullRoleId = '7f951dda-4ed3-4680-a7ca-43fe172d538d'
// Built-in role "Azure Maps Search and Render Data Reader": geocoding reads only.
var mapsSearchRenderDataReaderRoleId = '6be48352-4f82-47c9-ad5e-0acacefdb005'

// Sign-in host of the cloud being deployed to (login.microsoftonline.com, or .us in Azure Government), without a trailing slash.
var loginEndpoint = az.environment().authentication.loginEndpoint
var authorityHost = endsWith(loginEndpoint, '/') ? substring(loginEndpoint, 0, length(loginEndpoint) - 1) : loginEndpoint
// GitHub's OIDC token audience differs in Azure Government.
var federationAudience = az.environment().name == 'AzureUSGovernment' ? 'api://AzureADTokenExchangeUSGov' : 'api://AzureADTokenExchange'

// Placeholder image; `azd deploy` replaces it with the built image for each service.
var placeholderImage = 'mcr.microsoft.com/azuredocs/containerapps-helloworld:latest'

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-${environmentName}'
  location: location
  tags: tags
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

resource registry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: 'cr${token}'
  location: location
  tags: tags
  sku: { name: 'Basic' }
  properties: {
    adminUserEnabled: false
  }
}

// The API identity is the one that connects to SQL; the web identity only pulls its image.
resource apiIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-${environmentName}-api'
  location: location
  tags: tags
}

resource webIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-${environmentName}-web'
  location: location
  tags: tags
}

// Used by the pipeline to run migrations; it is granted schema-change rights, never the API identity.
resource migrationIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-${environmentName}-migrate'
  location: location
  tags: tags
}

// Lets the GitHub Actions deploy job sign in as the migration identity without a stored secret.
resource migrationFederation 'Microsoft.ManagedIdentity/userAssignedIdentities/federatedIdentityCredentials@2023-01-31' = if (!empty(githubRepository)) {
  parent: migrationIdentity
  name: 'github-${githubEnvironment}'
  properties: {
    issuer: 'https://token.actions.githubusercontent.com'
    subject: 'repo:${githubRepository}:environment:${githubEnvironment}'
    audiences: [federationAudience]
  }
}

resource apiPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, apiIdentity.id, acrPullRoleId)
  scope: registry
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPullRoleId)
    principalId: apiIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// Local (key and SAS) authentication is off: the API reaches Azure Maps only with its managed identity.
resource maps 'Microsoft.Maps/accounts@2023-06-01' = if (!useExistingMaps) {
  name: 'maps-${environmentName}'
  location: azureMapsLocation
  tags: tags
  kind: 'Gen2'
  sku: { name: 'G2' }
  properties: {
    disableLocalAuth: true
  }
}

resource apiMaps 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!useExistingMaps) {
  name: guid(maps.id, apiIdentity.id, mapsSearchRenderDataReaderRoleId)
  scope: maps
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', mapsSearchRenderDataReaderRoleId)
    principalId: apiIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// The existing account may live in another resource group, so the role assignment is made by a module scoped there.
module existingMapsAccess 'maps-access.bicep' = if (useExistingMaps) {
  name: 'maps-access'
  scope: resourceGroup(existingMapsResourceGroup)
  params: {
    mapsAccountName: existingMapsAccountName
    principalId: apiIdentity.properties.principalId
  }
}

var mapsClientId = useExistingMaps ? existingMapsAccess!.outputs.uniqueId : maps!.properties.uniqueId

resource webPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, webIdentity.id, acrPullRoleId)
  scope: registry
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPullRoleId)
    principalId: webIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource environment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: 'cae-${environmentName}'
  location: location
  tags: tags
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logs.properties.customerId
        sharedKey: logs.listKeys().primarySharedKey
      }
    }
  }
}

resource api 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'api'
  location: location
  tags: union(tags, { 'azd-service-name': 'api' })
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${apiIdentity.id}': {} }
  }
  dependsOn: [apiPull, apiMaps]
  properties: {
    managedEnvironmentId: environment.id
    configuration: {
      activeRevisionsMode: 'Single'
      // Internal only: reached by the web container inside the environment.
      ingress: {
        external: false
        targetPort: 8080
        transport: 'http'
        allowInsecure: true
      }
      registries: [
        { server: registry.properties.loginServer, identity: apiIdentity.id }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: placeholderImage
          resources: { cpu: json('0.5'), memory: '1Gi' }
          env: [
            { name: 'AzureAd__Instance', value: '${authorityHost}/' }
            { name: 'AzureAd__TenantId', value: entraTenantId }
            { name: 'AzureAd__ClientId', value: entraApiClientId }
            { name: 'AZURE_CLIENT_ID', value: apiIdentity.properties.clientId }
            { name: 'AzureMaps__ClientId', value: mapsClientId }
            { name: 'AzureMaps__Endpoint', value: azureMapsEndpoint }
            { name: 'AzureMaps__TokenScope', value: azureMapsTokenScope }
            { name: 'StatusFreshness__StaleAfterMonths', value: statusStaleAfterMonths }
            // Microsoft Entra authentication with the API's managed identity: no password to store.
            {
              name: 'ConnectionStrings__irma'
              value: 'Server=tcp:${sqlServerFqdn},1433;Database=${sqlDatabaseName};Authentication=Active Directory Managed Identity;User Id=${apiIdentity.properties.clientId};Encrypt=True'
            }
          ]
          probes: [
            { type: 'Liveness', httpGet: { path: '/alive', port: 8080 } }
            { type: 'Readiness', httpGet: { path: '/health', port: 8080 } }
          ]
        }
      ]
      scale: { minReplicas: 1, maxReplicas: 3 }
    }
  }
}

resource web 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'web'
  location: location
  tags: union(tags, { 'azd-service-name': 'web' })
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${webIdentity.id}': {} }
  }
  dependsOn: [webPull]
  properties: {
    managedEnvironmentId: environment.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'http'
        allowInsecure: false
      }
      registries: [
        { server: registry.properties.loginServer, identity: webIdentity.id }
      ]
    }
    template: {
      containers: [
        {
          name: 'web'
          image: placeholderImage
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: [
            { name: 'API_UPSTREAM', value: 'http://${api.name}' }
            { name: 'AUTHORITY_HOST', value: authorityHost }
            { name: 'TENANT_ID', value: entraTenantId }
            { name: 'CLIENT_ID', value: entraWebClientId }
            { name: 'API_SCOPE', value: entraApiScope }
          ]
          probes: [
            { type: 'Liveness', httpGet: { path: '/healthz', port: 8080 } }
          ]
        }
      ]
      scale: { minReplicas: 1, maxReplicas: 3 }
    }
  }
}

output registryLoginServer string = registry.properties.loginServer
output environmentName string = environment.name
output webUri string = 'https://${web.properties.configuration.ingress.fqdn}'
output apiIdentityName string = apiIdentity.name
output mapsAccountName string = useExistingMaps ? existingMapsAccountName : maps!.name
output migrationIdentityName string = migrationIdentity.name
output migrationIdentityClientId string = migrationIdentity.properties.clientId
