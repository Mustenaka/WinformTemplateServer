# WinformTemplateServer

Independent .NET 8 backend for the WinformTemplate Phase II WebAPI demo.

## Run

```powershell
dotnet restore
dotnet run --project src/WinformTemplateServer/WinformTemplateServer.csproj --launch-profile https
```

The default launch profile listens on:

- `https://localhost:5001`
- `http://localhost:5000`

The client default `WebApi.BaseUrl` should point to `https://localhost:5001`. Use `http://localhost:5000` as an equivalent local development address when avoiding HTTPS certificate setup.

Swagger is enabled in Development:

- `https://localhost:5001/swagger`
- `http://localhost:5000/swagger`

## Database

The server owns its SQLite database and does not share client database files. On first run it creates:

```text
src/WinformTemplateServer/App_Data/demo-notes.db
```

If the DemoNote table is empty, startup seeds a few notes.

## Test

```powershell
dotnet build WinformTemplateServer.sln -warnaserror
dotnet test WinformTemplateServer.sln --no-build
```

Endpoint integration tests use temporary SQLite files.

## Contract

The REST contract source of truth is the client repository file:

```text
D:\Work\Code\CSharp\WinformTemplate\docs\api-contract.md
```

Implemented DemoNote endpoints:

- `GET /api/Demo/notes?page=&pageSize=&keyword=&sortBy=&desc=`
- `GET /api/Demo/notes/{id}`
- `POST /api/Demo/notes`
- `PUT /api/Demo/notes/{id}`
- `DELETE /api/Demo/notes/{id}`

All responses use the `ApiResponse<T>` envelope. Business failures return `success: false` with `isTransportError: false`; transport errors are client-side connection failures.

## Curl

```powershell
curl.exe http://localhost:5000/api/Demo/notes?page=1&pageSize=2
curl.exe -X POST http://localhost:5000/api/Demo/notes -H "Content-Type: application/json" -d '{"title":"Curl note","content":"Created from curl","pinned":false}'
curl.exe http://localhost:5000/api/Demo/notes/1
curl.exe -X PUT http://localhost:5000/api/Demo/notes/1 -H "Content-Type: application/json" -d '{"id":1,"title":"Updated note","content":"Updated from curl","pinned":true}'
curl.exe -X DELETE http://localhost:5000/api/Demo/notes/1
```
