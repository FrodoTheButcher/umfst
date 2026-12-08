# UMFST Document Validation

## Configure before starting

Replace the following placeholders before running Docker Compose:

- `REPLACE_WITH_POSTGRES_PASSWORD` in `docker-compose.yml`:
  - `services.postgres.environment.POSTGRES_PASSWORD`
  - `services.api.environment.ConnectionStrings__DefaultConnection`
- `REPLACE_WITH_AZURE_OPENAI_API_KEY` in `docker-compose.yml`:
  - `services.api.environment.AzureOpenAI__ApiKey`
- `REPLACE_WITH_TEST_CLIENT_PASSWORD` in:
  - `DocumentValidation/Migrations/SeedTestClientMigration.cs`
  - `frontend/src/main.jsx` (the displayed testing-account hint)

For local non-Docker execution, use the same PostgreSQL password in:

- `DocumentValidation/appsettings.json`
- `DocumentValidation/appsettings.Development.json` for the Azure API key

The Compose file uses the named volume `umfst_postgres_data`. If it already exists
on a machine, its data is reused; otherwise Docker creates it automatically.

## Start

```powershell
docker compose up --build
```

- Frontend: http://localhost:5173
- API: http://localhost:8080

## Test dataset

The synthetic compliance dataset is in `compliance_test_dataset/`. It contains
three clients, policy PDFs, document PDFs, credentials, and expected results.
Use each client's `policies.pdf` to store policies before validating that
client's documents. The files are synthetic test data only.
