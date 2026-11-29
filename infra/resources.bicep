param environmentName string
param location string
param principalId string
param modelName string
param modelVersion string
param modelCapacity int
param workshopMode string
param useCompletedLessons bool
@secure()
param presenterPassword string

var suffix = uniqueString(subscription().id, resourceGroup().id, environmentName)
var tags = { 'azd-env-name': environmentName }
var projectName = 'santa-workshop'
var modelDeployment = 'santa-model'
var projectEndpoint = 'https://${foundry.name}.services.ai.azure.com/api/projects/${projectName}'
var foundryUserRole = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '53ca6127-db72-4b80-b1b0-d745d6d5456d')

resource foundry 'Microsoft.CognitiveServices/accounts@2025-06-01' = {
  name: 'ai-santa-${suffix}'
  location: location
  kind: 'AIServices'
  sku: { name: 'S0' }
  identity: { type: 'SystemAssigned' }
  tags: tags
  properties: {
    customSubDomainName: 'ai-santa-${suffix}'
    allowProjectManagement: true
    disableLocalAuth: true
    publicNetworkAccess: 'Enabled'
  }
}

resource project 'Microsoft.CognitiveServices/accounts/projects@2025-06-01' = {
  parent: foundry
  name: projectName
  location: location
  identity: { type: 'SystemAssigned' }
  tags: tags
  properties: { displayName: 'Santa Workshop', description: 'Five prompt agents, fictional data, C# function tools.' }
  // Cognitive Services rejects overlapping model/project writes on one account.
  dependsOn: [model]
}

resource model 'Microsoft.CognitiveServices/accounts/deployments@2025-06-01' = {
  parent: foundry
  name: modelDeployment
  sku: { name: 'GlobalStandard', capacity: modelCapacity }
  properties: {
    model: { format: 'OpenAI', name: modelName, version: modelVersion }
    versionUpgradeOption: 'NoAutoUpgrade'
  }
}

resource plan 'Microsoft.Web/serverfarms@2024-11-01' = {
  name: 'plan-santa-${suffix}'
  location: location
  kind: 'linux'
  tags: tags
  sku: { name: 'B1', tier: 'Basic', capacity: 1 }
  properties: { reserved: true }
}

resource web 'Microsoft.Web/sites@2024-11-01' = {
  name: 'app-santa-${suffix}'
  location: location
  kind: 'app,linux'
  identity: { type: 'SystemAssigned' }
  tags: union(tags, { 'azd-service-name': 'web' })
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      appCommandLine: 'dotnet /home/site/wwwroot/SantaWorkshop.dll --urls http://0.0.0.0:8080'
      alwaysOn: true
      ftpsState: 'Disabled'
      minTlsVersion: '1.2'
      webSocketsEnabled: true
      appSettings: [
        { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
        { name: 'Workshop__Mode', value: workshopMode }
        { name: 'Workshop__UseCompletedLessons', value: string(useCompletedLessons) }
        { name: 'Workshop__ProjectEndpoint', value: projectEndpoint }
        { name: 'Workshop__ModelDeployment', value: modelDeployment }
        { name: 'Workshop__PresenterPassword', value: presenterPassword }
        { name: 'Workshop__MaxModelCalls', value: '120' }
        { name: 'SCM_DO_BUILD_DURING_DEPLOYMENT', value: 'false' }
      ]
    }
  }
}

resource webRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: foundry
  name: guid(foundry.id, web.id, foundryUserRole)
  properties: { roleDefinitionId: foundryUserRole, principalId: web.identity.principalId, principalType: 'ServicePrincipal' }
}
resource learnerRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: foundry
  name: guid(foundry.id, principalId, foundryUserRole)
  properties: { roleDefinitionId: foundryUserRole, principalId: principalId, principalType: 'User' }
}

output foundryName string = foundry.name
output projectName string = project.name
output projectEndpoint string = projectEndpoint
output modelDeployment string = model.name
output webName string = web.name
output webUrl string = 'https://${web.properties.defaultHostName}'
