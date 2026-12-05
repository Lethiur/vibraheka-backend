resource "aws_iam_role_policy_attachment" "VH_read_ssm_parameter" {
  role       = aws_iam_role.VH_email_lambda_role.name
  policy_arn = var.ssm_read_parameter_policy_arn
}

resource "aws_iam_role_policy" "VH_ses_send_email_policy" {
  name = "${terraform.workspace}-ses-send-email-policy"
  role = aws_iam_role.VH_email_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "ses:SendEmail",
          "ses:SendTemplatedEmail",
          "ses:SendRawEmail"
        ]
        Resource = [var.ses-domain-arn, var.ses_config_set_arn]
      }
    ]
  })
}
resource "aws_iam_role_policy" "VH_s3_bucket_access" {
  name = "${terraform.workspace}-send-email-s3-read-templates-policy"
  role = aws_iam_role.VH_email_lambda_role.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "s3:GetObject",
          "s3:ListBucket"
        ]
        Resource = [
          var.template_bucket_arn,
          "${var.template_bucket_arn}/*"
        ]
      }
    ]
  })
}
resource "aws_iam_role" "VH_email_lambda_role" {
  name = "${terraform.workspace}-vibraheka-send-email-lambda-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Action = "sts:AssumeRole"
        Effect = "Allow"
        Principal = {
          Service = "lambda.amazonaws.com"
        }
      }
    ]
  })
  tags = merge(local.tags, {
    Component = "IAM"
  })
}

resource "aws_iam_policy" "kms_policy" {
  name = "${terraform.workspace}-SendEmail-KMSPolicy"
  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect   = "Allow",
        Action   = ["kms:Decrypt"],
        Resource = [var.kms_arn, var.kms_alias_arn],
      }
    ]
  })
  tags = merge(local.tags, {
    Component = "IAM"
  })
}


