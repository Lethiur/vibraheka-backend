variable "context" {
  type = object({
    resource_prefix = string
  })
}

locals {
  module_name = "Verification"
  module_tags = {
    Module     = local.module_name
    Component  = "DynamoDB"
    Persistent = "false"
  }

  table_prefix = "${var.context.resource_prefix}${local.module_name}-"
  tags         = local.module_tags
}
