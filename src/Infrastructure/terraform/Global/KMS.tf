# Shared KMS key managed in main and reused across all workspaces to avoid per-workspace KMS costs.
resource "aws_kms_key" "cognito_kms" {
  count                   = local.manage_global_resources ? 1 : 0
  description             = "Shared KMS key for Cognito custom email sender across VibraHeka environments"
  deletion_window_in_days = 7
  enable_key_rotation     = false

  lifecycle {
    prevent_destroy = true
  }

  tags = merge(local.tags, {
    Component = "KMS"
    Name      = "${var.context.project_name}-Global-KMSKey"
  })
}

resource "aws_kms_alias" "cognito_kms_alias" {
  count         = local.manage_global_resources ? 1 : 0
  name          = local.kms_alias_name
  target_key_id = aws_kms_key.cognito_kms[0].key_id
}

data "aws_kms_alias" "cognito_kms" {
  count = local.manage_global_resources ? 0 : 1
  name  = local.kms_alias_name
}
