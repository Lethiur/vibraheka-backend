resource "aws_iam_role" "lambda_role" {
  name = "stripe_lambda_role_${terraform.workspace}"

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

resource "aws_iam_role_policy_attachment" "lambda_dynamodb_attachment" {
  role       = aws_iam_role.lambda_role.name
  policy_arn = aws_iam_policy.stripe_lambda_dynamodb_policy.arn
}

resource "aws_iam_role_policy_attachment" "lambda_basic" {
  role       = aws_iam_role.lambda_role.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

resource "aws_lambda_function" "stripe_lambda" {
  function_name = "stripe_event_lambda_${terraform.workspace}"
  role          = aws_iam_role.lambda_role.arn
  runtime       = "nodejs24.x"
  handler       = "lambda_stripe.handler"

  filename         = "${path.module}/../lambda.zip"
  source_code_hash = filebase64sha256("${path.module}/../lambda.zip")

  environment {
    variables = {
      STRIPE_SECRET_KEY           = var.stripe_secret_key
      DYNAMO_TABLE_NAME           = var.subscription_db_table_name
      NOTIFICATION_EVENT_BUS_NAME = var.notification_event_bus_name
    }
  }

  tags = merge(local.tags, {
    Component = "Lambda"
  })

  # Ensure IAM policy attachments are fully applied before Lambda creation.
  depends_on = [
    aws_iam_role_policy_attachment.lambda_basic,
    aws_iam_role_policy_attachment.lambda_dynamodb_attachment,
    aws_iam_role_policy_attachment.lambda_notifications_put_events_attachment
  ]
}

resource "aws_cloudwatch_log_group" "stripe_lambda_logs" {
  name              = "/aws/lambda/${aws_lambda_function.stripe_lambda.function_name}"
  retention_in_days = 7

  tags = merge(local.tags, {
    Component = "CloudWatch"
  })
}

