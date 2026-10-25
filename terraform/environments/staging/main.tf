module "environment" {
  source = "../../modules/environment"

  environment = "staging"
  location    = "westeurope"

  vnet_address_space     = ["10.30.0.0/16"]
  function_subnet_prefix = "10.30.1.0/24"

  function_app_sku_name = "FC1"
  database_sku_name     = "GP_S_Gen5_1" # serverless; bump to a provisioned SKU if staging needs to mirror production load
  manage_database_user  = false         # see modules/sql/README.md for the manual fallback

  tenant_id                = var.tenant_id
  sql_aad_admin_login_name = var.sql_aad_admin_login_name
  sql_aad_admin_object_id  = var.sql_aad_admin_object_id

  shared_key_vault_id  = var.shared_key_vault_id
  shared_key_vault_uri = var.shared_key_vault_uri

  danfoss_client_id     = var.danfoss_client_id
  danfoss_client_secret = var.danfoss_client_secret

  humidity_alert_recipients = var.humidity_alert_recipients

  locations = [
    {
      slug             = "lyngby"
      danfossGatewayId = "your-danfoss-gateway-id"
      latitude         = 56.1629
      longitude        = 10.2039
      humidityThresholds = {
        "Kælder" = 75
      }
    },
  ]

  tags = {
    project     = "HumidityService"
    environment = "staging"
    managed_by  = "terraform"
  }
}
