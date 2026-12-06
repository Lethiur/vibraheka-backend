resource "aws_dynamodb_table" "Catalog_Bundles" {
  name         = "${local.table_prefix}Bundles"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "BundleID"

  attribute {
    name = "BundleID"
    type = "S"
  }

  tags = local.tags
}

output "dynamodb_catalog_bundles_table_name" {
  value       = aws_dynamodb_table.Catalog_Bundles.name
  description = "The name of the DynamoDB table for Catalog Bundles"
}
