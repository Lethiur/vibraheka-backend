resource "aws_ses_configuration_set" "VibraHeka_ses_config" {
  name                       = "VibraHeka-ses-config-${terraform.workspace}"
  reputation_metrics_enabled = true
}

output "ses_config_arn" {
  value = aws_ses_configuration_set.VibraHeka_ses_config.arn
}

output "ses_config_name" {
  value = aws_ses_configuration_set.VibraHeka_ses_config.name
}
