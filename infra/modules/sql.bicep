@description('Azure region.')
param location string

@description('Logical SQL server name (globally unique).')
param serverName string

@description('Database name.')
param databaseName string

@description('SKU name, for example Basic, S1, or GP_Gen5_2.')
param skuName string

@description('SKU tier, for example Basic, Standard, or GeneralPurpose.')
param skuTier string

@description('SKU capacity (DTUs for DTU tiers, vCores for vCore tiers).')
param skuCapacity int

@description('Object ID of the Entra ID administrator. Entra-only authentication is enforced.')
param sqlAdminObjectId string

@description('Display name of the Entra ID administrator.')
param sqlAdminName string

@allowed([
  'User'
  'Group'
  'Application'
])
param sqlAdminPrincipalType string = 'Group'

@description('Public network access. Disabled in UAT and prod.')
@allowed([
  'Enabled'
  'Disabled'
])
param publicNetworkAccess string = 'Disabled'

@description('Optional developer IPv4 allowed through the firewall. Only applied when public access is enabled.')
param devClientIpAddress string = ''

@description('Log Analytics workspace for diagnostic settings.')
param logAnalyticsWorkspaceId string

param tags object = {}

resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: serverName
  location: location
  tags: tags
  properties: {
    minimalTlsVersion: '1.2'
    publicNetworkAccess: publicNetworkAccess
    restrictOutboundNetworkAccess: 'Disabled'
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      login: sqlAdminName
      sid: sqlAdminObjectId
      tenantId: subscription().tenantId
      principalType: sqlAdminPrincipalType
    }
  }
}

resource devClientFirewallRule 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = if (publicNetworkAccess == 'Enabled' && !empty(devClientIpAddress)) {
  parent: sqlServer
  name: 'allow-dev-client'
  properties: {
    startIpAddress: devClientIpAddress
    endIpAddress: devClientIpAddress
  }
}

resource database 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: databaseName
  location: location
  tags: tags
  sku: {
    name: skuName
    tier: skuTier
    capacity: skuCapacity
  }
  properties: {
    collation: 'SQL_Latin1_General_CP1_CI_AS'
  }
}

resource databaseDiagnostics 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  name: 'sql-diagnostics'
  scope: database
  properties: {
    workspaceId: logAnalyticsWorkspaceId
    logs: [
      {
        categoryGroup: 'allLogs'
        enabled: true
      }
    ]
    metrics: [
      {
        category: 'Basic'
        enabled: true
      }
    ]
  }
}

output serverId string = sqlServer.id
output serverFqdn string = sqlServer.properties.fullyQualifiedDomainName
output databaseName string = database.name
