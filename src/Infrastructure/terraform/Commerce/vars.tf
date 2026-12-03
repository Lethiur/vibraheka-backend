variable "context" {
  type = object({
    resource_prefix = string
  })
}

locals {
  module_name = "Commerce"
  module_tags = {
    Module     = local.module_name
    Component  = "DynamoDB"
    Persistent = "true"
  }

  table_prefix = "${var.context.resource_prefix}${local.module_name}-"
  tags         = local.module_tags
}
