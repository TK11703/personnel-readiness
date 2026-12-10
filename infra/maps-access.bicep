targetScope = 'resourceGroup'

@description('Name of an existing Azure Maps account that the API should use.')
param mapsAccountName string

@description('Principal ID of the API managed identity.')
param principalId string

// Built-in role "Azure Maps Search and Render Data Reader": address search and map tiles, read only.
var mapsSearchRenderDataReaderRoleId = '6be48352-4f82-47c9-ad5e-0acacefdb005'

resource maps 'Microsoft.Maps/accounts@2023-06-01' existing = {
  name: mapsAccountName
}

resource access 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(maps.id, principalId, mapsSearchRenderDataReaderRoleId)
  scope: maps
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', mapsSearchRenderDataReaderRoleId)
    principalId: principalId
    principalType: 'ServicePrincipal'
  }
}

// The value the API sends as x-ms-client-id.
output uniqueId string = maps.properties.uniqueId
