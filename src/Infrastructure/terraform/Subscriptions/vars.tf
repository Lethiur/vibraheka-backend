variable "context" {
  type = object({
    resource_prefix = string
  })
}

locals {
  module_name = "Subscriptions"
  module_tags = {
    Module     = local.module_name
    Persistent = "true"
    Component  = "DynamoDB"
  }

  table_prefix = "${var.context.resource_prefix}${local.module_name}-"
  tags         = local.module_tags
}