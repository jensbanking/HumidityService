variable "name_prefix" {
  description = "Naming prefix used to derive the SQL server/database names."
  type        = string
}

variable "resource_group_name" {
  description = "Resource group the SQL server is created in."
  type        = string
}

variable "location" {
  description = "Azure region for the SQL server."
  type        = string
}

variable "database_sku_name" {
  description = "SKU of the Azure SQL Database, e.g. \"GP_S_Gen5_1\" (serverless) or \"GP_Gen5_2\"."
  type        = string
  default     = "GP_S_Gen5_1"
}

variable "database_collation" {
  description = "Default collation of the database: Danish, so text sorts and compares in Danish order. Changing it destroys and recreates the database (all data is lost)."
  type        = string
  default     = "Danish_Norwegian_CI_AS"
}

variable "serverless_min_capacity" {
  description = "Minimum vCores when database_sku_name is a serverless (\"..._S_...\") SKU. Ignored for provisioned SKUs."
  type        = number
  default     = 0.5
}

variable "serverless_auto_pause_delay_in_minutes" {
  description = "Minutes of inactivity before a serverless database auto-pauses (billing drops to storage-only). Ignored for provisioned SKUs. Set to -1 to disable auto-pause."
  type        = number
  default     = 60
}

variable "aad_admin_login_name" {
  description = "Display name of the Entra ID group or user that is Azure AD administrator for this SQL server. Should be a group of engineers, not a service principal."
  type        = string
}

variable "aad_admin_object_id" {
  description = "Object ID of the Entra ID group or user that is Azure AD administrator for this SQL server."
  type        = string
}

variable "tenant_id" {
  description = "Entra ID tenant ID."
  type        = string
}

variable "function_subnet_id" {
  description = "Resource ID of the Function App's delegated/service-endpoint-enabled subnet. The only network path allowed to reach this SQL server."
  type        = string
}

variable "tags" {
  description = "Common tags applied to SQL resources."
  type        = map(string)
  default     = {}
}
