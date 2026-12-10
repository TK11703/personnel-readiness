targetScope = 'subscription'

@minLength(1)
@maxLength(40)
@description('Name of the azd environment; used to name resources.')
param environmentName string

@minLength(1)
@description('Azure region for all resources.')
param location string

@description('Microsoft Entra tenant ID.')
param entraTenantId string

@description('Client ID of the IRMA API app registration.')
param entraApiClientId string

@description('Client ID of the IRMA web (SPA) app registration.')
param entraWebClientId string

@description('API scope the SPA requests, e.g. api://<api client id>/access_as_user.')
param entraApiScope string

@description('Fully qualified name of the existing Azure SQL server (its Azure SQL host name).')
param sqlServerFqdn string

@description('Name of the existing database on that server.')
param sqlDatabaseName string = 'irma'

@description('GitHub repository (owner/name) allowed to sign in as the migration identity; leave empty to skip.')
param githubRepository string = ''

@description('GitHub environment that runs the deployment.')
param githubEnvironment string = 'production'

@description('Azure region of the Azure Maps account; "global" in the commercial cloud.')
param azureMapsLocation string = 'global'

@description('Azure Maps data-plane endpoint. Azure Government uses a different host.')
param azureMapsEndpoint string = 'https://atlas.microsoft.com'

@description('Microsoft Entra token scope for the Azure Maps data plane.')
param azureMapsTokenScope string = 'https://atlas.microsoft.com/.default'

@description('Name of an existing Azure Maps account to use instead of creating one; leave empty to create one.')
param existingMapsAccountName string = ''

@description('Resource group of the existing Azure Maps account (same subscription).')
param existingMapsResourceGroup string = ''

@description('Whole months (1 to 120) without a status update before a person appears under Needs attention.')
param statusStaleAfterMonths string = '3'

var tags = { 'azd-env-name': environmentName }

resource rg 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: 'rg-${environmentName}'
  location: location
  tags: tags
}

module resources 'resources.bicep' = {
  name: 'resources'
  scope: rg
  params: {
    environmentName: environmentName
    location: location
    tags: tags
    entraTenantId: entraTenantId
    entraApiClientId: entraApiClientId
    entraWebClientId: entraWebClientId
    entraApiScope: entraApiScope
    sqlServerFqdn: sqlServerFqdn
    sqlDatabaseName: sqlDatabaseName
    githubRepository: githubRepository
    githubEnvironment: githubEnvironment
    azureMapsLocation: azureMapsLocation
    azureMapsEndpoint: azureMapsEndpoint
    azureMapsTokenScope: azureMapsTokenScope
    existingMapsAccountName: existingMapsAccountName
    existingMapsResourceGroup: existingMapsResourceGroup
    statusStaleAfterMonths: statusStaleAfterMonths
  }
}

// Outputs azd reads to build and push images and to find the deployed apps.
output AZURE_LOCATION string = location
output AZURE_CONTAINER_REGISTRY_ENDPOINT string = resources.outputs.registryLoginServer
output AZURE_CONTAINER_APPS_ENVIRONMENT_NAME string = resources.outputs.environmentName
output WEB_URI string = resources.outputs.webUri
output API_IDENTITY_NAME string = resources.outputs.apiIdentityName
output MAPS_ACCOUNT_NAME string = resources.outputs.mapsAccountName
output MIGRATION_IDENTITY_NAME string = resources.outputs.migrationIdentityName
output MIGRATION_IDENTITY_CLIENT_ID string = resources.outputs.migrationIdentityClientId
