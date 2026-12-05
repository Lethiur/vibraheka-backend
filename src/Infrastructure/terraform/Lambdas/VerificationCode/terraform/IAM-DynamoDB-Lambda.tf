###############################
# Dynamo DB policy
###############################

resource "aws_iam_policy" "Lambda_PAM_Verification_codes_dynamodb_policy" {
  name = "${terraform.workspace}-VibraHeka-LambdaDynamoDBPolicy"
  policy = jsonencode({
    Version = "2012-10-17",
    Statement = [
      {
        Action   = ["dynamodb:PutItem"],
        Effect   = "Allow",
        Resource = var.dynamo_codes_table_arn
      }
    ]
  })
  tags = merge(local.tags, {
    Component = "IAM"
  })
}

resource "aws_iam_policy_attachment" "Lambda_PAM_Verification_codes_dynamodb_policy_attach" {
  name       = "${terraform.workspace}-lambda_dynamodb_policy_attachment"
  roles      = [aws_iam_role.PAM_IAM_lambda_exec.name]
  policy_arn = aws_iam_policy.Lambda_PAM_Verification_codes_dynamodb_policy.arn
}
