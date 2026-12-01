# Azure SQL Database for the data warehouse (Feature 7). Access is Managed-Identity-only:
# SQL native authentication is disabled server-wide (azuread_authentication_only), and the
# standing network path in is the VNet the Function App integrates into. The deploy pipeline's
# migrate job adds an IP firewall rule for its runner while it runs and always removes it again;
# Terraform defines no IP rules.

locals {
  # Serverless SKUs (e.g. "GP_S_Gen5_1") require min_capacity/auto_pause_delay_in_minutes to be
  # set explicitly - the provider's zero-value default is rejected by Azure ("does not support
  # min capacity '0'"). Provisioned SKUs (e.g. "GP_Gen5_2") reject those same arguments outright.
  database_is_serverless = can(regex("_S_", var.database_sku_name))
}

resource "azurerm_mssql_server" "this" {
  name                = "sql-${var.name_prefix}"
  resource_group_name = var.resource_group_name
  location            = var.location
  version             = "12.0"

  # No administrator_login/administrator_login_password: AAD-only auth below removes SQL
  # native authentication entirely, so there is no local admin credential to manage or leak.
  azuread_administrator {
    login_username              = var.aad_admin_login_name
    object_id                   = var.aad_admin_object_id
    tenant_id                   = var.tenant_id
    azuread_authentication_only = true
  }

  minimum_tls_version = "1.2"

  # Public access must stay enabled for IP firewall rules to work: Terraform defines none, and the
  # deploy pipeline's temporary runner rule is the only one that should ever exist (besides an
  # admin's own, added by hand for SSMS/Query editor and removed afterwards).
  public_network_access_enabled = true

  tags = var.tags
}

resource "azurerm_mssql_database" "this" {
  name           = "sqldb-${var.name_prefix}"
  server_id      = azurerm_mssql_server.this.id
  sku_name       = var.database_sku_name
  collation      = var.database_collation
  zone_redundant = false

  min_capacity                = local.database_is_serverless ? var.serverless_min_capacity : null
  auto_pause_delay_in_minutes = local.database_is_serverless ? var.serverless_auto_pause_delay_in_minutes : null

  tags = var.tags
}

# Firewalls the SQL server to the Function App's subnet only (see modules/networking).
resource "azurerm_mssql_virtual_network_rule" "function_subnet" {
  name      = "vnet-rule-function-subnet"
  server_id = azurerm_mssql_server.this.id
  subnet_id = var.function_subnet_id
}
