# Registro del pedido de campaña — Natural Andina (DS-FS-20261120-gffq)

Corte vertical: API .NET 9 (minimal API, EF Core, SQL Server) + pantalla Angular 20.
Documentos: [DECISIONES.md](DECISIONES.md) · [INCIDENTE.md](INCIDENTE.md) · [RIESGOS.md](RIESGOS.md) · [GUIA-EXTENSION.md](GUIA-EXTENSION.md).

## Requisitos
.NET SDK 9, Node 20+ (probado con 24), Docker (SQL Server 2022 en contenedor), Chrome o Edge (pruebas del cliente).

## Opción más simple: todo en Docker (cualquier equipo, solo requiere Docker)
```bash
cp .env.example .env            # PowerShell: Copy-Item .env.example .env
docker compose up -d --build    # SQL Server + migraciones + API (5080) + pantalla (4200)
```
Abrir **http://localhost:4200**, ingresar con `A-118230` (o `A-120775`, `A-097412`, `A-131006` suspendida) y registrar un pedido. Para apagar: `docker compose down` (agregar `-v` borra los datos).
La API del contenedor corre en modo demo (Development, reloj fijo en 2027-02-20, migraciones al iniciar). No hace falta .NET ni Node. El navegador debe poder abrir `localhost:5080` y `localhost:4200` (puertos publicados por compose).

## Instalar y ejecutar (desarrollo local)
```bash
cp .env.example .env                       # contraseña de SA del contenedor (solo desarrollo)
docker compose up -d --wait                # SQL Server en localhost:14333
dotnet ef database update --project src/Api    # migraciones + datos semilla (asesoras y catálogo 2027-03)
cd src/Api && ASPNETCORE_ENVIRONMENT=Development dotnet run --urls http://localhost:5080
# otra terminal
cd web && npm ci && npx ng serve           # http://localhost:4200
```
En Development el reloj de la API está fijo en 2027-02-20 (dentro de la campaña, que abre el 9-feb-2027) y existe `POST /dev/token/{codigo}` para la sesión de prueba. Asesoras: `A-118230`, `A-120775`, `A-097412`, `A-131006` (suspendida).

### Lo mismo en PowerShell (Windows PowerShell 5 no admite `&&` ni `VAR=valor comando`)
```powershell
Copy-Item .env.example .env
docker compose up -d --wait
dotnet ef database update --project src/Api
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project src/Api --urls http://localhost:5080
# otra terminal
cd web; npm ci; npx ng serve
```

## Probar (un solo comando)
```bash
./test.sh        # Git Bash / WSL / macOS / Linux
```
En PowerShell: `bash ./test.sh` (Git Bash instalado) o los dos comandos por separado indicados abajo.
Levanta SQL Server, corre las pruebas del servidor (xUnit, contra SQL Server real, una base temporal por ejecución) y las del cliente (Karma/Jasmine + axe-core en Chrome headless). Por separado: `dotnet test tests/Api.Tests` y `cd web && npx ng test --watch=false --browsers=ChromeHeadless`.

Cobertura: cálculo de valores con los 5 pedidos de prueba, endpoints (201/401/403/404/409/422), idempotencia y concurrencia (20 envíos paralelos), logs sin datos personales, validación espejo cliente/servidor, errores 422 junto al campo, sesión de 5 min, ausencia de almacenamiento en el navegador y revisión automática WCAG 2.2 AA (axe-core) en 4 estados de la pantalla.

## Medición de rendimiento (endpoint más exigido: POST de pedido)
```bash
# base aparte con 180.000 asesoras y 5,4 M de pedidos históricos (~4 min)
export ConnectionStrings__Default="Server=localhost,14333;Database=NaturalAndinaPerf;User Id=sa;Password=<.env>;TrustServerCertificate=True;Max Pool Size=100"
dotnet ef database update --project src/Api
sqlcmd -C -I -S localhost,14333 -U sa -P '<.env>' -d NaturalAndinaPerf -i tests/Perf/seed-historial.sql
dotnet build src/Api -c Release && (cd src/Api && Reloj__FechaFija=2027-02-20T10:00:00-05:00 dotnet bin/Release/net9.0/Api.dll --urls http://localhost:5080)
dotnet run -c Release --project tests/Perf -- http://localhost:5080 20000 64 1
```
Estado y resultados: ver DECISIONES.md (sección «Pruebas»).

## Contrato
`GET /asesoras/{codigo}` y `POST /campanas/{campana}/pedidos` según 4.2. Extensiones documentadas: cabecera opcional `Idempotency-Key`, código 409 `PEDIDO_DUPLICADO`, cabecera de respuesta `X-Token` (token renovado: sesión deslizante de 5 min).
