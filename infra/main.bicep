targetScope = 'resourceGroup'

@description('Deployment environment. Drives SKUs, retention, and network exposure.')
@allowed([
  'dev'
  'uat'
  'prod'
])
param environmentName string

@description('Azure region for all resources. Defaults to the resource group location.')
param location string = resourceGroup().location

@description('Short prefix used in resource names (lowercase letters and digits).')
@minLength(3)
@maxLength(12)
param baseName string = 'azsqlops'

@description('Object ID of the Entra ID group or user that becomes the Azure SQL Entra administrator.')
param sqlAdminObjectId string

@description('Display name of the Entra ID administrator principal.')
param sqlAdminName string

@description('Principal type of the SQL Entra administrator.')
@allowed([
  'User'
  'Group'
  'Application'
])
param sqlAdminPrincipalType string = 'Group'

@description('Optional public IPv4 address of a developer workstation, allowed through the SQL firewall in dev only.')
param devClientIpAddress string = ''

@description('Optional object ID of the MCP host identity that may read Key Vault secrets.')
param mcpPrincipalId string = ''

@description('Resource tags applied to every resource.')
param tags object = {}

var uniq = uniqueString(resourceGroup().id, environmentName)
var namePrefix = '${baseName}-${environmentName}'
var resourceTags = union(tags, {
  environment: environmentName
  workload: 'azure-sql-ops-mcp-server'
})

// Per-environment SQL SKUs. Dev uses Basic DTU, UAT uses Standard S1, prod uses General Purpose vCore.
var sqlSkuByEnvironment = {
  dev: {
    name: 'Basic'
    tier: 'Basic'
    capacity: 5
  }
  uat: {
    name: 'S1'
    tier: 'Standard'
    capacity: 20
  }
  prod: {
    name: 'GP_Gen5_2'
    tier: 'GeneralPurpose'
    capacity: 2
  }
}

var logRetentionDays = environmentName == 'prod' ? 90 : 30

// Public access is open only in dev for workstation access. UAT and prod use private endpoints (modules/network.bicep).
var publicNetworkAccess = environmentName == 'dev' ? 'Enabled' : 'Disabled'

module monitoring 'modules/monitoring.bicep' = {
  name: 'monitoring-${environmentName}'
  params: {
    location: location
    namePrefix: namePrefix
    uniq: uniq
    retentionInDays: logRetentionDays
    tags: resourceTags
  }
}

module security 'modules/security.bicep' = {
  name: 'security-${environmentName}'
  params: {
    location: location
    keyVaultName: take('kv${baseName}${environmentName}${uniq}', 24)
    environmentName: environmentName
    publicNetworkAccess: publicNetworkAccess
    mcpPrincipalId: mcpPrincipalId
    tags: resourceTags
  }
}

module sql 'modules/sql.bicep' = {
  name: 'sql-${environmentName}'
  params: {
    location: location
    serverName: take('${namePrefix}-sql-${uniq}', 63)
    databaseName: 'sqlops-${environmentName}'
    skuName: sqlSkuByEnvironment[environmentName].name
    skuTier: sqlSkuByEnvironment[environmentName].tier
    skuCapacity: sqlSkuByEnvironment[environmentName].capacity
    sqlAdminObjectId: sqlAdminObjectId
    sqlAdminName: sqlAdminName
    sqlAdminPrincipalType: sqlAdminPrincipalType
    publicNetworkAccess: publicNetworkAccess
    devClientIpAddress: environmentName == 'dev' ? devClientIpAddress : ''
    logAnalyticsWorkspaceId: monitoring.outputs.logAnalyticsWorkspaceId
    tags: resourceTags
  }
}

// UAT and prod are reachable only through private endpoints on a dedicated VNet.
module network 'modules/network.bicep' = if (environmentName != 'dev') {
  name: 'network-${environmentName}'
  params: {
    location: location
    namePrefix: namePrefix
    sqlServerId: sql.outputs.serverId
    keyVaultId: security.outputs.keyVaultId
    tags: resourceTags
  }
}

output resourceGroupName string = resourceGroup().name
output sqlServerFqdn string = sql.outputs.serverFqdn
output sqlDatabaseName string = sql.outputs.databaseName
output keyVaultUri string = security.outputs.keyVaultUri
output logAnalyticsWorkspaceId string = monitoring.outputs.logAnalyticsWorkspaceId
output appInsightsConnectionString string = monitoring.outputs.appInsightsConnectionString
