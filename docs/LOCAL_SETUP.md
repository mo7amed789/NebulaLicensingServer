# Running the licensing server locally (no SQL Server)

SQL Server / LocalDB is the production provider. For a workstation you can run
the server on SQLite instead; migrations are SQL Server-specific, so a SQLite
database is created from the model with `EnsureCreated` on first start.

## 1. Signing key

The server signs licences with an RSA key of at least 3072 bits:

```bash
openssl genrsa -out private.pem 3072
openssl rsa -in private.pem -pubout -out public.pem
mkdir -p NebulaLicensingServer/bin/Release/net10.0/win-x64/Keys
cp private.pem NebulaLicensingServer/bin/Release/net10.0/win-x64/Keys/private.pem
```

Nebula clients fetch the matching public key from `/api/client/public-key`, so
nothing has to be copied to the client.

## 2. Required configuration

`Admin:InitialPassword` (16–72 bytes), `Jwt:SecretKey` (Base64 of exactly 64
bytes) and a connection string are mandatory:

```bash
export ConnectionStrings__DefaultConnection="Data Source=C:\path\to\licensing.db"
export Admin__InitialPassword="<at least 16 characters>"
export Jwt__SecretKey="$(openssl rand -base64 64 | tr -d '\r\n')"
export ASPNETCORE_ENVIRONMENT=Development
```

## 3. Run and issue a licence

```bash
dotnet run --project NebulaLicensingServer   # http://localhost:5244
```

```bash
# admin session
curl -X POST http://localhost:5244/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"Username":"admin","Password":"<InitialPassword>"}'

# issue a 12-month key
curl -X POST http://localhost:5244/api/licenses \
  -H "Authorization: Bearer <accessToken>" -H "Content-Type: application/json" \
  -d '{"ValidMonths":12,"ValidDays":0,"ValidHours":0,"ValidMinutes":0,"Notes":"desktop"}'
```

Point the client at the server (`Licensing:BaseUrl` in `appsettings.json`) and
activate with the returned `NBL-…` key through `POST /api/setup/license` or the
desktop's licence settings.

In Development the API is served over plain HTTP: `UseHttpsRedirection` is
skipped so clients do not need to trust the ASP.NET development certificate.
