output "kms_key_arn" {
  value       = local.manage_global_resources ? aws_kms_key.cognito_kms[0].arn : data.aws_kms_alias.cognito_kms[0].target_key_arn
  description = "ARN of the shared Cognito KMS key."
}

output "kms_key_alias_arn" {
  value       = local.manage_global_resources ? aws_kms_alias.cognito_kms_alias[0].arn : data.aws_kms_alias.cognito_kms[0].arn
  description = "ARN of the shared Cognito KMS key alias."
}

output "kms_key_alias_name" {
  value       = local.manage_global_resources ? aws_kms_alias.cognito_kms_alias[0].name : data.aws_kms_alias.cognito_kms[0].name
  description = "Name of the shared Cognito KMS key alias."
}

output "route53_zone_id" {
  value       = local.route53_zone_id
  description = "Hosted Zone ID of the root Route53 domain."
}

output "route53_zone_name" {
  value       = local.route53_zone_name
  description = "Domain name of the root Route53 hosted zone."
}

output "wildcard_certificate_arn" {
  value       = local.manage_global_resources ? aws_acm_certificate_validation.wildcard[0].certificate_arn : try(data.aws_acm_certificate.wildcard[0].arn, null)
  description = "ARN of the shared wildcard ACM certificate (*.vibraheka.com)."
}

output "ses_from_email" {
  value       = local.ses_from_email
  description = "Default sender email address for SES."
}

output "ses_email_domain_arn" {
  value       = local.ses_domain_arn
  description = "SES identity ARN used by SendEmail IAM policy."
}

output "ses_domain_identity_name" {
  value       = try(aws_ses_domain_identity.VibraHeka_ses_domain[0].domain, local.ses_domain_name)
  description = "SES verified domain name."
}

output "ses_domain_identity_verification_record_name" {
  value       = "_amazonses.${local.ses_domain_name}"
  description = "TXT record name for SES domain verification."
}
