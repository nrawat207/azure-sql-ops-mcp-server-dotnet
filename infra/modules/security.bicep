@description('Azure region.')
param location string

@description('Key Vault name (3-24 chars, globally unique).')
@maxLength(24)
param keyVaultName string

@description('Deployment environment. Purge protection is enabled in prod.')
param environmentName string

@description('Key Vault public network access setting.')
@allowed([
  'Enabled'
  'Disabled'
])
param publicNetworkAccess string = 'Disabled'

@description('Optional object ID of the MCP host identity granted Key Vault Secrets User.')
param mcpPrincipalId string = ''

param tags object = {}

// Built-in role: Key Vault Secrets User.
var keyVaultSecretsUserRoleId = '4633458b-17de-408a-b874-0445c86b69e6'

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: keyVaultName
  location: location
  tags: tags
  properties: {
    tenantId: subscription().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 90
    enablePurgeProtection: environmentName == 'prod' ? true : null
    publicNetworkAccess: publicNetworkAccess
    networkAcls: {
      defaultAction: publicNetworkAccess == 'Enabled' ? 'Allow' : 'Deny'
      bypass: 'AzureServices'
    }
  }
}

resource mcpSecretsReader 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(mcpPrincipalId)) {
  name: guid(keyVault.id, mcpPrincipalId, keyVaultSecretsUserRoleId)
  scope: keyVault
  properties: {
    principalId: mcpPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUserRoleId)
  }
}

output keyVaultId string = keyVault.id
output keyVaultUri string = keyVault.properties.vaultUri
