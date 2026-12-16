using './main.bicep'

// Local what-if and manual deployments. Replace the placeholder object ID with your Entra group or user.
param environmentName = 'dev'
param baseName = 'azsqlops'
param sqlAdminObjectId = '00000000-0000-0000-0000-000000000000'
param sqlAdminName = 'sql-ops-admins'
param sqlAdminPrincipalType = 'Group'
param devClientIpAddress = ''
param tags = {
  owner: 'platform-team'
  costCenter: 'engineering'
}
