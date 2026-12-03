@description('Azure region for all PharmaStock resources')
param location string = resourceGroup().location

@description('Unique prefix for PharmaStock resources')
param prefix string = 'pharmastock'

@secure()
@description('SQL Administrator login password (supplied via Azure deployment pipeline/Key Vault)')
param sqlAdminPassword string

@secure()
@description('JWT Signing Key (>= 32 characters)')
param jwtSigningKey string

var suffix = uniqueString(resourceGroup().id)
var acrName = '${prefix}acr${suffix}'
var kvName = '${prefix}-kv-${take(suffix, 6)}'
var sbName = '${prefix}-sb-${take(suffix, 6)}'
var redisName = '${prefix}-redis-${take(suffix, 6)}'
var appCfgName = '${prefix}-cfg-${take(suffix, 6)}'
var sqlServerName = '${prefix}-sql-${take(suffix, 6)}'
var planName = '${prefix}-plan-${take(suffix, 6)}'
var searchName = '${prefix}-search-${take(suffix, 6)}'

resource acr 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: acrName
  location: location
  sku: { name: 'Basic' }
  properties: { adminUserEnabled: false }
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: kvName
  location: location
  properties: {
    sku: { family: 'A', name: 'standard' }
    tenantId: subscription().tenantId
    enableRbacAuthorization: true
  }
}

resource appConfig 'Microsoft.AppConfiguration/configurationStores@2023-03-01' = {
  name: appCfgName
  location: location
  sku: { name: 'free' }
}

resource autoOrderFeatureFlag 'Microsoft.AppConfiguration/configurationStores/keyValues@2023-03-01' = {
  parent: appConfig
  name: '.appconfig.featureflag~2FSupplierAutoOrdering'
  properties: {
    contentType: 'application/vnd.microsoft.appconfig.ff+json;charset=utf-8'
    value: '{"id":"SupplierAutoOrdering","description":"Enable automatic purchase order creation when stock drops below reorder level","enabled":true}'
  }
}

resource serviceBus 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' = {
  name: sbName
  location: location
  sku: { name: 'Standard', tier: 'Standard' }
}

resource reorderQueue 'Microsoft.ServiceBus/namespaces/queues@2022-10-01-preview' = {
  parent: serviceBus
  name: 'stock-below-reorder'
}

resource redis 'Microsoft.Cache/redis@2023-08-01' = {
  name: redisName
  location: location
  properties: {
    sku: { name: 'Basic', family: 'C', capacity: 0 }
    enableNonSslPort: false
    minimumTlsVersion: '1.2'
  }
}

resource sqlServer 'Microsoft.Sql/servers@2023-05-01-preview' = {
  name: sqlServerName
  location: location
  properties: {
    administratorLogin: 'pharmastockadmin'
    administratorLoginPassword: sqlAdminPassword
    version: '12.0'
  }
}

resource aiSearch 'Microsoft.Search/searchServices@2023-11-01' = {
  name: searchName
  location: location
  sku: { name: 'free' }
  properties: {
    replicaCount: 1
    partitionCount: 1
  }
}

resource appPlan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: planName
  location: location
  kind: 'linux'
  sku: { name: 'B1', tier: 'Basic' }
  properties: { reserved: true }
}

resource mvcApp 'Microsoft.Web/sites@2023-12-01' = {
  name: '${prefix}-mvc-${take(suffix, 6)}'
  location: location
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: appPlan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOCKER|${acr.properties.loginServer}/pharmastock-mvc:latest'
      acrUseManagedIdentityCreds: true
    }
  }
}

resource jwtSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'Jwt--SigningKey'
  properties: { value: jwtSigningKey }
}

output acrLoginServer string = acr.properties.loginServer
output keyVaultUri string = keyVault.properties.vaultUri
output appConfigEndpoint string = appConfig.properties.endpoint
output searchEndpoint string = 'https://${aiSearch.name}.search.windows.net'
