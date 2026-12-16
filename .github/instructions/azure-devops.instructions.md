---
applyTo: ".azuredevops/**/*.yml,.azuredevops/**/*.yaml"
---
- Build multi-stage Azure DevOps YAML pipelines (`CI` for restore, build, unit tests, Bicep lint/build; `CD` for environment-gated infrastructure and application deployment using Azure service connections).
- Publish test results and build artifacts cleanly.