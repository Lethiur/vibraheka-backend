variable "user_pool_arn" {

}

variable "dynamo_codes_table_name" {

}

variable "dynamo_codes_table_arn" {

}

variable "kms_arn" {

}

variable "kms_alias_arn" {

}

variable "kms_alias_name" {

}

variable "password_reset_token_secret" {

}

locals {
  tags = {
    Module     = "Verification"
    Persistent = "false"
  }
}
