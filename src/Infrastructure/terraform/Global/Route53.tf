# Root Route53 hosted zone managed in main (imported from existing AWS hosted zone).
resource "aws_route53_zone" "vibraheka" {
  count   = local.manage_global_resources ? 1 : 0
  name    = var.base_domain
  comment = "Plataforma VibraHeka"

  lifecycle {
    prevent_destroy = true
  }

  tags = merge(local.tags, {
    Component = "Route53"
  })
}

data "aws_route53_zone" "vibraheka" {
  count        = local.manage_global_resources ? 0 : 1
  name         = "${var.base_domain}."
  private_zone = false
}

locals {
  route53_zone_id   = local.manage_global_resources ? aws_route53_zone.vibraheka[0].zone_id : data.aws_route53_zone.vibraheka[0].zone_id
  route53_zone_name = local.manage_global_resources ? aws_route53_zone.vibraheka[0].name : data.aws_route53_zone.vibraheka[0].name
}
