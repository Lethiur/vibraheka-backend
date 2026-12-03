# Shared regional wildcard ACM certificate (*.vibraheka.com) managed in main and reused by all API Gateway custom domains.
resource "aws_acm_certificate" "wildcard" {
  count             = local.manage_global_resources ? 1 : 0
  domain_name       = local.wildcard_domain_name
  validation_method = "DNS"

  lifecycle {
    create_before_destroy = true
    prevent_destroy       = true
  }

  tags = merge(local.tags, {
    Component = "ACM"
    Name      = "${var.context.project_name}-Global-WildcardCert"
  })
}

resource "aws_route53_record" "wildcard_cert_validation" {
  for_each = local.manage_global_resources ? {
    for dvo in aws_acm_certificate.wildcard[0].domain_validation_options : dvo.domain_name => {
      name   = dvo.resource_record_name
      record = dvo.resource_record_value
      type   = dvo.resource_record_type
    }
  } : {}

  allow_overwrite = true
  name            = each.value.name
  records         = [each.value.record]
  ttl             = 60
  type            = each.value.type
  zone_id         = local.route53_zone_id
}

resource "aws_acm_certificate_validation" "wildcard" {
  count                   = local.manage_global_resources ? 1 : 0
  certificate_arn         = aws_acm_certificate.wildcard[0].arn
  validation_record_fqdns = [for record in aws_route53_record.wildcard_cert_validation : record.fqdn]
}

data "aws_acm_certificate" "wildcard" {
  count       = (!local.manage_global_resources && var.prod_deployment) ? 1 : 0
  domain      = local.wildcard_domain_name
  statuses    = ["ISSUED"]
  most_recent = true
}
