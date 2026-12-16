---
applyTo: "infra/**/*.bicep,infra/**/*.bicepparam,azure.yaml"
---
- Write modular Bicep templates (`main.bicep`, `modules/network.bicep`, `modules/security.bicep`, `modules/sql.bicep`, `modules/compute.bicep`, `modules/monitoring.bicep`).
- Enforce TLS 1.2+, Managed Identities, Private Endpoints or firewall rules appropriate to the deployment mode, Azure Key Vault, and Log Analytics / Application Insights.
- Parameterize environment names (`dev`, `uat`, `prod`) and support `azd up` (`azure.yaml`) alongside Bicep deployment.