resource "aws_cognito_user_pool" "VibraHeka-main-pool" {
  name = "VH-user-pool-${terraform.workspace}"

  auto_verified_attributes = ["email"]

  schema {
    name                = "email"
    attribute_data_type = "String"
    required            = true
  }

  lambda_config {
    kms_key_id        = var.kms_key_arn
    post_confirmation = var.prod_deployment ? var.lambda_send_email_arn : null
    custom_email_sender {
      lambda_arn     = var.prod_deployment ? var.lambda_send_email_arn : var.lambda_save_verification_code_arn
      lambda_version = "V1_0"
    }
  }

  tags = merge(local.tags, {
    Component = "Cognito",
  })

  schema {
    name                = "name"
    attribute_data_type = "String"
    required            = true
  }
}

resource "aws_cognito_user_pool_client" "PAM_cognito_pool_client" {
  name            = "VH-client"
  user_pool_id    = aws_cognito_user_pool.VibraHeka-main-pool.id
  generate_secret = false
  explicit_auth_flows = [
    "ALLOW_ADMIN_USER_PASSWORD_AUTH",
    "ALLOW_CUSTOM_AUTH",
    "ALLOW_USER_PASSWORD_AUTH",
    "ALLOW_REFRESH_TOKEN_AUTH"
  ]
}

output "cognito_pool_user_id" {
  value = aws_cognito_user_pool.VibraHeka-main-pool.id
}

output "cognito_user_pool_client_id" {
  value = aws_cognito_user_pool_client.PAM_cognito_pool_client.id
}

output "cognito_pool_users_arn" {
  value = aws_cognito_user_pool.VibraHeka-main-pool.arn
}
