variable "context" {
  type = object({
    project_name    = string
    workspace       = string
    resource_prefix = string
  })
}

variable "base_domain" {
  description = "Root Route53 hosted zone domain name."
  type        = string
}

variable "prod_deployment" {
  description = "Whether BackendApi resources (requiring the wildcard ACM certificate) are deployed in this workspace."
  type        = bool
  default     = false
}

locals {
  module_name             = "Global"
  manage_global_resources = terraform.workspace == "main"
  kms_alias_name          = "alias/${var.context.project_name}-main-Users-cognito-email-sender"
  wildcard_domain_name    = "*.${var.base_domain}"

  module_tags = {
    Module     = local.module_name
    Persistent = "true"
  }

  tags = local.module_tags
}
