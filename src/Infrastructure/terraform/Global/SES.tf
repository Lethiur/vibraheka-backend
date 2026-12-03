data "aws_caller_identity" "current" {}

data "aws_region" "current" {}

locals {
  ses_domain_name = var.base_domain
  ses_from_email  = "heka@${local.ses_domain_name}"
  ses_domain_arn  = "arn:aws:ses:${data.aws_region.current.region}:${data.aws_caller_identity.current.account_id}:identity/${local.ses_from_email}"
}

resource "aws_ses_domain_identity" "VibraHeka_ses_domain" {
  count  = local.manage_global_resources ? 1 : 0
  domain = local.ses_domain_name
}

resource "time_sleep" "wait_for_ses_domain_identity" {
  count           = local.manage_global_resources ? 1 : 0
  depends_on      = [aws_ses_domain_identity.VibraHeka_ses_domain]
  create_duration = "30s"
}

resource "aws_ses_domain_dkim" "VibraHeka_ses_dkim" {
  count      = local.manage_global_resources ? 1 : 0
  depends_on = [time_sleep.wait_for_ses_domain_identity]
  domain     = aws_ses_domain_identity.VibraHeka_ses_domain[0].domain
}

resource "aws_ses_domain_mail_from" "VibraHeka_ses_tracking" {
  count            = local.manage_global_resources ? 1 : 0
  depends_on       = [time_sleep.wait_for_ses_domain_identity]
  domain           = aws_ses_domain_identity.VibraHeka_ses_domain[0].domain
  mail_from_domain = "mail.${local.ses_domain_name}"
}

# Virtual Deliverability Manager (VDM) — account-level singleton managed only on main.
resource "aws_sesv2_account_vdm_attributes" "VibraHeka_ses_vdm" {
  count       = local.manage_global_resources ? 1 : 0
  vdm_enabled = "ENABLED"

  dashboard_attributes {
    engagement_metrics = "ENABLED"
  }

  guardian_attributes {
    optimized_shared_delivery = "ENABLED"
  }
}
