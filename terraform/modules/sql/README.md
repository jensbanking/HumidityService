# SQL module

An Azure SQL server with Microsoft Entra-only authentication (the admin is `aad_admin_object_id`, a
person) and one serverless database. The server accepts connections from the Function App's subnet
only (VNet rule); there are no standing IP firewall rules.

## Database access

| Who | How it gets in | Rights |
|---|---|---|
| The SQL admin (a person) | Entra admin of the server | everything |
| The deploy pipeline's service principal (`spn-humidity-<env>`) | contained database user, granted once by the admin (below) | `db_owner` - applies migrations, creates the Function App's user |
| The Function App's managed identity | contained database user, created by the pipeline on every deploy (`scripts/sql/function-app-db-user.sql`) | `db_datareader`, `db_datawriter` |

The pipeline reaches the server by adding a firewall rule for the runner's IP for the duration of
the migrate job, and removing it again whatever happens (`.github/workflows/deploy-development.yml`).

### One-time grant for the pipeline (per environment)

The pipeline can't grant itself access, so the SQL admin runs this once per environment, in the
environment's database (e.g. the portal's Query editor, signed in as the admin - it offers to allow
your IP; or SSMS with "Microsoft Entra MFA", after allowing your IP under the server's Networking):

```sql
CREATE USER [spn-humidity-development] FROM EXTERNAL PROVIDER;
ALTER ROLE db_owner ADD MEMBER [spn-humidity-development];
```

Use the environment's App registration name (`spn-humidity-<env>`, see `terraform/README.md`). Run it
again after the database is recreated (e.g. a collation change, below); until then the migrate job
fails with a login error.

### Why the Function App's user is created from its client id

`CREATE USER ... FROM EXTERNAL PROVIDER` makes Azure SQL look the identity up in Entra ID. That works
when a person runs it, but when a service principal (the pipeline) runs it, the SQL server's own
identity needs the Directory Readers role. The pipeline therefore creates the user from the
identity's client id instead (`CREATE USER ... WITH SID = <client id as bytes>, TYPE = E`), which
needs no lookup. It reads the client id from ARM
(`<function app id>/providers/Microsoft.ManagedIdentity/identities/default`), which its Contributor
role allows. If the Function App is recreated (new identity), the script replaces the stale user.

## Database collation

The database is created with `database_collation` (default `Danish_Norwegian_CI_AS`), so text in the
data warehouse sorts and compares in Danish order. Azure SQL can't change a database's collation in
place: changing the variable makes Terraform destroy and recreate the database, losing its data and
every contained database user - re-run the pipeline's one-time grant above, then the next deploy
migrates the empty database and recreates the Function App's user.
