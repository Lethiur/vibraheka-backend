
resource "aws_iam_policy" "stripe_put_events" {
  name        = "${terraform.workspace}-StripeEventBridgePolicy"
  description = "Allow Stripe to put events on EventBridge"

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = "events:PutEvents"
        Resource = var.stripe_event_bus_arn
      }
    ]
  })

  tags = merge(local.tags, {
    Component = "IAM"
  })
}

resource "aws_iam_policy" "notifications_put_events" {
  name        = "${terraform.workspace}-NotificationsEventBridgePolicy"
  description = "Allow the payments lambda to publish notification events on the notifications bus"

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = "events:PutEvents"
        Resource = var.notification_event_bus_arn
      }
    ]
  })

  tags = merge(local.tags, {
    Component = "IAM"
  })
}


# Policy para DynamoDB

resource "aws_iam_policy" "stripe_lambda_dynamodb_policy" {
  name        = "${terraform.workspace}-StripeLambdaDynamoDBPolicy"
  description = "Permite a la Lambda leer y escribir en la tabla DynamoDB específica"
  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Effect = "Allow",
        Action = [
          "dynamodb:GetItem",
          "dynamodb:BatchGetItem",
          "dynamodb:Query",
          "dynamodb:Scan",
          "dynamodb:PutItem",
          "dynamodb:UpdateItem",
          "dynamodb:DeleteItem"
        ],
        Resource = [
          var.dynamodb_table_arn,
          "${var.dynamodb_table_arn}/index/*"
        ]
      }
    ]
  })

  tags = merge(local.tags, {
    Component = "IAM"
  })
}

resource "aws_iam_role_policy_attachment" "lambda_notifications_put_events_attachment" {
  role       = aws_iam_role.lambda_role.name
  policy_arn = aws_iam_policy.notifications_put_events.arn
}
