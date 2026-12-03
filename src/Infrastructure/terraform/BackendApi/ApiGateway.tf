# HTTP API Gateway exposed publicly.
resource "aws_apigatewayv2_api" "backend" {
  name          = "${var.context.resource_prefix}BackendApi"
  protocol_type = "HTTP"

  cors_configuration {
    allow_origins  = ["*"]
    allow_methods  = ["GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS"]
    allow_headers  = ["*"]
    expose_headers = ["*"]
    max_age        = 86400
  }

  tags = merge(local.tags, {
    Component = "ApiGateway"
  })
}

# Integration definition for all API routes to the public backend host.
resource "aws_apigatewayv2_integration" "backend_proxy" {
  api_id                 = aws_apigatewayv2_api.backend.id
  integration_type       = "HTTP_PROXY"
  integration_method     = "ANY"
  connection_type        = "INTERNET"
  integration_uri        = "http://${aws_eip.backend.public_ip}:${var.backend_port}"
  payload_format_version = "1.0"
  timeout_milliseconds   = 30000

  # Ensure API Gateway forwards the incoming request path to the backend.
  # Without this, API Gateway may call the integration URI path ("/") for every route,
  # causing 404s from the app for non-root endpoints.
  request_parameters = {
    "overwrite:path" = "$request.path"
  }
}

# Root route kept for simple health checks at '/'.
resource "aws_apigatewayv2_route" "root" {
  api_id    = aws_apigatewayv2_api.backend.id
  route_key = "ANY /"
  target    = "integrations/${aws_apigatewayv2_integration.backend_proxy.id}"
}

# Catch-all proxy route: every non-root path is forwarded to the same backend integration.
resource "aws_apigatewayv2_route" "proxy" {
  api_id    = aws_apigatewayv2_api.backend.id
  route_key = "ANY /{proxy+}"
  target    = "integrations/${aws_apigatewayv2_integration.backend_proxy.id}"
}

# Default stage with auto-deploy for route/integration changes.
resource "aws_apigatewayv2_stage" "default" {
  api_id      = aws_apigatewayv2_api.backend.id
  name        = "$default"
  auto_deploy = true
  tags = merge(local.tags, {
    Component = "ApiGateway"
  })
}

# Regional ACM certificate for the workspace backend subdomain.
resource "aws_acm_certificate" "backend_api" {
  domain_name       = local.backend_domain_name
  validation_method = "DNS"

  lifecycle {
    create_before_destroy = true
  }

  tags = merge(local.tags, {
    Component = "ApiGateway"
    Name      = "${var.context.resource_prefix}BackendApiCert"
  })
}

# DNS validation record(s) in Route53 for the ACM certificate.
resource "aws_route53_record" "backend_api_cert_validation" {
  for_each = {
    for dvo in aws_acm_certificate.backend_api.domain_validation_options : dvo.domain_name => {
      name   = dvo.resource_record_name
      record = dvo.resource_record_value
      type   = dvo.resource_record_type
    }
  }

  allow_overwrite = true
  name            = each.value.name
  records         = [each.value.record]
  ttl             = 60
  type            = each.value.type
  zone_id         = data.aws_route53_zone.vibraheka.zone_id
}

# Wait until ACM finishes validating the certificate via DNS.
resource "aws_acm_certificate_validation" "backend_api" {
  certificate_arn         = aws_acm_certificate.backend_api.arn
  validation_record_fqdns = [for record in aws_route53_record.backend_api_cert_validation : record.fqdn]
}

# Custom domain name in API Gateway v2 (HTTP API requires REGIONAL endpoint).
resource "aws_apigatewayv2_domain_name" "backend" {
  domain_name = local.backend_domain_name

  domain_name_configuration {
    certificate_arn = aws_acm_certificate_validation.backend_api.certificate_arn
    endpoint_type   = "REGIONAL"
    security_policy = "TLS_1_2"
  }

  tags = merge(local.tags, {
    Component = "ApiGateway"
    Name      = "${var.context.resource_prefix}BackendApiDomain"
  })
}

# Map the custom domain root to the default stage of the HTTP API.
resource "aws_apigatewayv2_api_mapping" "backend" {
  api_id      = aws_apigatewayv2_api.backend.id
  domain_name = aws_apigatewayv2_domain_name.backend.id
  stage       = aws_apigatewayv2_stage.default.id
}

# Route53 A ALIAS record pointing <workspace>-backend.vibraheka.com to API Gateway.
resource "aws_route53_record" "backend_api" {
  zone_id         = data.aws_route53_zone.vibraheka.zone_id
  name            = aws_apigatewayv2_domain_name.backend.domain_name
  type            = "A"
  allow_overwrite = true

  alias {
    name                   = aws_apigatewayv2_domain_name.backend.domain_name_configuration[0].target_domain_name
    zone_id                = aws_apigatewayv2_domain_name.backend.domain_name_configuration[0].hosted_zone_id
    evaluate_target_health = false
  }
}
