
resource "aws_cloudwatch_event_rule" "stripe_rule" {
  name           = "${terraform.workspace}-stripe-subscriptions-rule"
  event_bus_name = terraform.workspace == "main" ? "aws.partner/stripe.com/ed_61UVaMeHyCfrgJPlT16PJ3we90CQ4242m36qvV5kGV0y" : "aws.partner/stripe.com/ed_test_61U8OhWNACpdhq6GG16U8LJp90CQBOsqL618O7RCiVVA"

  event_pattern = jsonencode({
    "source" : [
      { "prefix" : "aws.partner/stripe.com" }
    ],
    "detail-type" : [
      "checkout.session.completed",
      "checkout.session.expired",
      "invoice.paid",
      "invoice.payment_failed",
      "invoice.payment_succeeded",
      "customer.subscription.deleted",
      "customer.subscription.updated",
      "customer.subscription.trial_will_end"
    ]
  })

  tags = merge(local.tags, {
    Component = "EventBridge"
  })
}

resource "aws_cloudwatch_event_target" "stripe_lambda_target" {
  rule           = aws_cloudwatch_event_rule.stripe_rule.name
  event_bus_name = terraform.workspace == "main" ? "aws.partner/stripe.com/ed_61UVaMeHyCfrgJPlT16PJ3we90CQ4242m36qvV5kGV0y" : "aws.partner/stripe.com/ed_test_61U8OhWNACpdhq6GG16U8LJp90CQBOsqL618O7RCiVVA"
  target_id      = "stripeLambda"
  arn            = aws_lambda_function.stripe_lambda.arn
}

resource "aws_lambda_permission" "allow_eventbridge" {
  statement_id  = "AllowExecutionFromEventBridge"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.stripe_lambda.function_name
  principal     = "events.amazonaws.com"
  source_arn    = aws_cloudwatch_event_rule.stripe_rule.arn
}
