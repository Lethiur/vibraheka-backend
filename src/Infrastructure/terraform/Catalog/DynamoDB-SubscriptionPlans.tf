resource "aws_dynamodb_table" "Catalog_SubscriptionPlans" {
  name         = "${local.table_prefix}SubscriptionPlans"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "SubscriptionPlanID"

  attribute {
    name = "SubscriptionPlanID"
    type = "S"
  }

  tags = local.tags
}

output "dynamodb_catalog_subscription_plans_table_name" {
  value       = aws_dynamodb_table.Catalog_SubscriptionPlans.name
  description = "The name of the DynamoDB table for Catalog Subscription Plans"
}
