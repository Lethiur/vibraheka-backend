output "cognito_pool_id" {
  value = module.Users.cognito_pool_user_id
}

output "cognito_client_id" {
  value = module.Users.cognito_user_pool_client_id
}

output "users_table_name" {
  value = module.Users.dynamodb_users_profile_table_name
}

output "user_codes_table_name" {
  value = module.Users.dynamodb_users_codes_verification_codes_table_name
}

output "email_templates_bucket_name" {
  value = module.Emails.s3_email_templates_bucket_name
}

output "email_templates_table_name" {
  value = module.Emails.dynamodb_email_templates_table_name
}

output "verification_codes_table_name" {
  value = module.Dev.dynamodb_verification_codes_table_name
}

output "action_log_table_name" {
  value = module.ActionLog.dynamodb_action_log_records_table_name
}

output "subscriptions_table_name" {
  value = module.Subscriptions.dynamodb_subscription_records_table_name
}

output "ssm_frontend_url" {
  value = module.Config.ssm_frontend_url_parameter_name
}

output "subscriptions_table_user_index_name" {
  value = module.Subscriptions.dynamodb_subscription_records_user_id_index_name
}

output "backend_api_gateway_endpoint" {
  value = try(module.BackendApi[0].api_gateway_endpoint, null)
}

output "backend_api_gateway_base_route" {
  value = try(module.BackendApi[0].api_gateway_base_route, null)
}

output "backend_api_gateway_id" {
  value = try(module.BackendApi[0].api_gateway_id, null)
}

output "backend_api_custom_domain_name" {
  value = try(module.BackendApi[0].api_gateway_custom_domain_name, null)
}

output "backend_api_custom_domain_url" {
  value = try(module.BackendApi[0].api_gateway_custom_domain_url, null)
}

output "backend_ec2_instance_id" {
  value = try(module.BackendApi[0].backend_instance_id, null)
}

output "backend_ec2_private_ip" {
  value = try(module.BackendApi[0].backend_instance_private_ip, null)
}

output "backend_ec2_public_ip" {
  value = try(module.BackendApi[0].backend_instance_public_ip, null)
}

output "backend_ec2_key_pair_name" {
  value = try(module.BackendApi[0].backend_instance_key_pair_name, null)
}

output "backend_ec2_ssh_private_key_ssm_parameter_name" {
  value = try(module.BackendApi[0].backend_ssh_private_key_ssm_parameter_name, null)
}

output "backend_ecr_repository_url" {
  value = try(module.BackendApi[0].ecr_repository_url, null)
}

output "backend_ecr_repository_name" {
  value = try(module.BackendApi[0].ecr_repository_name, null)
}

output "settings_namespace" {
  value = local.ssm_namespace
}

output "recordings_table_name" {
  value = module.Recordings.dynamodb_recordings_records_table_name
}

output "recordings_table_arn" {
  value = module.Recordings.dynamodb_recordings_records_table_arn
}

output "recordings_bucket_name" {
  value = module.Recordings.s3_recordings_bucket_name
}

output "recordings_bucket_arn" {
  value = module.Recordings.s3_recordings_bucket_arn
}

output "environment" {
  value = local.context.resource_prefix
}

output "project_name" {
  value = local.context.project_name
}

output "global_kms_key_arn" {
  value = module.Global.kms_key_arn
}

output "global_route53_zone_id" {
  value = module.Global.route53_zone_id
}

output "global_wildcard_certificate_arn" {
  value = module.Global.wildcard_certificate_arn
}