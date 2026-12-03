resource "aws_ssm_parameter" "Frontend_Url" {
  name      = "${var.ssm_namespace}frontend/url"
  type      = "String"
  value     = terraform.workspace == "main" ? "https://${var.base_domain}/recover-password" : "https://${var.context.workspace}.${var.frontend_preview_domain}/recover-password"
  overwrite = true
  tags      = local.tags
}
