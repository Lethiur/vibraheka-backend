
module "Global" {
  source          = "./Global"
  context         = local.context
  base_domain     = var.base_domain
  prod_deployment = var.prod_deployment
}

moved {
  from = module.Users.aws_kms_key.VibraHeka_PAM_cognito_kms
  to   = module.Global.aws_kms_key.cognito_kms[0]
}

moved {
  from = module.Users.aws_kms_alias.PAM_cognito_kms_alias
  to   = module.Global.aws_kms_alias.cognito_kms_alias[0]
}

moved {
  from = module.Emails.aws_ses_domain_identity.VibraHeka_ses_domain
  to   = module.Global.aws_ses_domain_identity.VibraHeka_ses_domain
}

moved {
  from = module.Emails.time_sleep.wait_for_ses_domain_identity
  to   = module.Global.time_sleep.wait_for_ses_domain_identity
}

moved {
  from = module.Emails.aws_ses_domain_dkim.VibraHeka_ses_dkim
  to   = module.Global.aws_ses_domain_dkim.VibraHeka_ses_dkim
}

moved {
  from = module.Emails.aws_ses_domain_mail_from.VibraHeka_ses_tracking
  to   = module.Global.aws_ses_domain_mail_from.VibraHeka_ses_tracking
}

moved {
  from = module.Emails.aws_sesv2_account_vdm_attributes.VibraHeka_ses_vdm
  to   = module.Global.aws_sesv2_account_vdm_attributes.VibraHeka_ses_vdm
}

module "Config" {
  source                  = "./Config"
  context                 = local.context
  ssm_namespace           = local.ssm_namespace
  base_domain             = var.base_domain
  frontend_preview_domain = var.frontend_preview_domain
}

module "Emails" {
  source  = "./Emails"
  context = local.context
}

module "Users" {
  source                            = "./Users"
  lambda_save_verification_code_arn = module.Lambda.lambda_save_verification_code_arn
  lambda_send_email_arn             = module.Lambda.lambda_send_email_arn
  kms_key_arn                       = module.Global.kms_key_arn
  prod_deployment                   = var.prod_deployment
  context                           = local.context
}

module "Catalog" {
  source  = "./Catalog"
  context = local.context
}

module "Events" {
  source  = "./Events"
  context = local.context
}

module "Payments" {
  source  = "./Payments"
  context = local.context
}

module "Dev" {
  source  = "./Dev"
  context = local.context
}

module "Commerce" {
  source  = "./Commerce"
  context = local.context
}
module "Subscriptions" {
  source  = "./Subscriptions"
  context = local.context
}
module "Lambda" {
  source                                                = "./Lambdas"
  s3_templates_arn                                      = module.Emails.s3_email_templates_bucket_arn
  s3_templates_name                                     = module.Emails.s3_email_templates_bucket_name
  ses_domain_arn                                        = module.Global.ses_email_domain_arn
  ses_config_arn                                        = module.Emails.ses_config_arn
  ses_config_name                                       = module.Emails.ses_config_name
  ses_from_email                                        = module.Global.ses_from_email
  ssm_email_verification_template_id_parameter_name     = module.Config.ssm_email_verification_template_id_parameter_name
  ssm_user_welcome_template_param                       = module.Config.ssm_user_welcome_template_id_parameter_name
  ssm_email_password_reset_template_id_parameter_name   = module.Config.ssm_email_password_reset_template_id_parameter_name
  ssm_subscription_thank_you_template_id_parameter_name = module.Config.ssm_subscription_thank_you_template_id_parameter_name
  ssm_subscription_cancelled_template_param             = module.Config.ssm_subscription_cancelled_template_id_parameter_name
  ssm_subscription_reactivated_template_param           = module.Config.ssm_subscription_reactivated_template_id_parameter_name
  ssm_trial_ending_soon_template_id_parameter_name      = module.Config.ssm_trial_ending_soon_template_id_parameter_name
  ssm_forgot_password_completed_template_param          = module.Config.ssm_forgot_password_completed_template_parameter_name
  kms_users_arn                                         = module.Global.kms_key_arn
  kms_users_key_alias_arn                               = module.Global.kms_key_alias_arn
  kms_users_key_alias_name                              = module.Global.kms_key_alias_name
  cognito_user_pool_arn                                 = module.Users.cognito_pool_users_arn
  dynamodb_codes_table_arn                              = module.Dev.dynamodb_verification_codes_table_arn
  dynamodb_codes_table_name                             = module.Dev.dynamodb_verification_codes_table_name
  ssm_read_parameters_policy_arn                        = module.Config.ssm_read_vh_parameters_policy_arn
  stripe_event_bus_arn                                  = var.stripe_event_bus_arn
  stripe_secret_key                                     = var.stripe_api_key
  password_reset_token_secret                           = var.password_reset_token_secret
  password_reset_frontend_url                           = module.Config.ssm_frontend_url_parameter_name
  password_reset_token_ttl_minutes                      = var.password_reset_token_ttl_minutes
  dynamodb_subscription_table                           = module.Subscriptions.dynamodb_subscription_records_table_name
  dynamodb_subscription_table_arn                       = module.Subscriptions.dynamodb_subscription_records_table_arn
}


module "ActionLog" {
  source  = "./ActionLog"
  context = local.context
}

module "Recordings" {
  source  = "./Recordings"
  context = local.context
}


module "BackendApi" {
  count                   = var.prod_deployment ? 1 : 0
  source                  = "./BackendApi"
  ssm_namespace           = terraform.workspace == "default" ? var.project_name : "${var.project_name}/${terraform.workspace}"
  ecr_repository_name     = "${var.project_name}-${terraform.workspace}"
  enable_ssh_ingress      = var.ec2_enable_ssh_ingress
  backend_instance_type   = var.ec2_instance_type
  backend_port            = var.ec2_backend_port
  existing_ssh_public_key = var.ec2_existing_ssh_public_key
  private_subnet_a_cidr   = var.private_subnet_a_cidr
  ssh_allowed_cidrs       = var.ec2_allowed_ciders
  vpc_cidr                = var.vpc_cidr
  base_domain             = var.base_domain
  route53_zone_id         = module.Global.route53_zone_id
  acm_certificate_arn     = module.Global.wildcard_certificate_arn
  context                 = local.context
}
