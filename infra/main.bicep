targetScope = 'subscription'

@minLength(3)
@maxLength(24)
param environmentName string
param location string
param principalId string
param resourceGroupName string = ''
param modelName string = 'gpt-5.4-mini'
param modelVersion string = '2026-03-17'
param modelCapacity int = 50
@allowed(['Foundry', 'Simulation'])
param workshopMode string = 'Foundry'
param useCompletedLessons bool = false
@secure()
@minLength(20)
param presenterPassword string

resource rg 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: empty(resourceGroupName) ? 'rg-${environmentName}' : resourceGroupName
  location: location
  tags: { 'azd-env-name': environmentName }
}

module resources 'resources.bicep' = {
  name: '${environmentName}-workshop'
  scope: rg
  params: {
    environmentName: environmentName
    location: location
    principalId: principalId
    modelName: modelName
    modelVersion: modelVersion
    modelCapacity: modelCapacity
    workshopMode: workshopMode
    useCompletedLessons: useCompletedLessons
    presenterPassword: presenterPassword
  }
}

output AZURE_RESOURCE_GROUP string = rg.name
output AZURE_FOUNDRY_NAME string = resources.outputs.foundryName
output AZURE_FOUNDRY_PROJECT_NAME string = resources.outputs.projectName
output FOUNDRY_PROJECT_ENDPOINT string = resources.outputs.projectEndpoint
output AZURE_MODEL_DEPLOYMENT string = resources.outputs.modelDeployment
output AZURE_WEB_NAME string = resources.outputs.webName
output SERVICE_WEB_ENDPOINT_URL string = resources.outputs.webUrl
