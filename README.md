# Sistema Web de Gestión de Ventas Multilínea

Proyecto de Arquitectura de Software (UPLA). Arquitectura de 3 capas:

| Capa | Tecnología | Carpeta |
|---|---|---|
| Presentación | HTML + CSS + JavaScript (ES modules) | `frontend/` |
| API / Negocio | C# · ASP.NET Core 8 · Dapper | `backend/VentasMultilinea.Api/` |
| Datos | SQL Server (administrado con SSMS) | `database/` |

## 1. Base de datos (SSMS)
1. Abre SSMS y conéctate a tu instancia.
2. Ejecuta `database/01_schema.sql` y luego `database/02_seed.sql`.

## 2. Backend (VS Code o Visual Studio)
1. Instala el SDK de .NET 8.
2. Ajusta `ConnectionStrings:Default` en `backend/VentasMultilinea.Api/appsettings.json`
   (autenticación SQL: `Server=...;Database=VentasMultilinea;User Id=...;Password=...;TrustServerCertificate=True;`).
3. `cd backend/VentasMultilinea.Api && dotnet run` → API en http://localhost:5080 (prueba `/api/health`).

## 3. Frontend
- VS Code → extensión *Live Server* → clic derecho en `frontend/index.html` → *Open with Live Server* (puerto 5500, ya permitido por CORS).

## 4. Git y GitHub
```bash
git init && git add . && git commit -m "feat: versión inicial"
git branch -M main
git remote add origin https://github.com/TU_USUARIO/ventas-multilinea.git
git push -u origin main
```

## 5. Despliegue
**Importante:** Vercel aloja el frontend estático, pero no ejecuta aplicaciones .NET ni SQL Server.
1. Publica la API (usa `backend/VentasMultilinea.Api/Dockerfile`) en Azure App Service / Container Apps, Railway o Render, con su base de datos SQL Server (p. ej. Azure SQL).
2. Edita `frontend/js/config.js` con la URL pública de la API y agrega el dominio de Vercel en `AllowedOrigins` (`appsettings.json` o variable `AllowedOrigins__0`).
3. En Vercel: *Add New → Project → importa el repo de GitHub*. `vercel.json` ya apunta a `frontend/`. Cada `git push` redepliega.

## Endpoints
`GET /api/health` · `GET|POST /api/lineas` · `GET|POST /api/productos` · `PUT|DELETE /api/productos/{id}` · `GET|POST /api/clientes` · `GET|POST /api/ventas` · `GET /api/dashboard`

## Pendientes recomendados
Autenticación JWT y roles, pruebas automatizadas (xUnit), anulación de ventas, paginación.
