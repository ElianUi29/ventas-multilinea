# Sistema Web de Gestión de Ventas Multilínea

Proyecto de Arquitectura de Software (UPLA). Arquitectura de 3 capas:

| Capa | Tecnología | Carpeta |
|---|---|---|
| Presentación | HTML + CSS + JavaScript (ES modules) | `frontend/` |
| API / Negocio | C# · ASP.NET Core 8 · Dapper | `backend/VentasMultilinea.Api/` |
| Datos | SQL Server (administrado con SSMS) | `database/` |

## 1. Base de datos (SSMS)
1. Abre SSMS y conéctate a tu instancia.
2. Ejecuta en este orden: `database/01_schema.sql`, `database/02_seed.sql` y `database/03_usuarios.sql` (usuarios y roles).

## 2. Backend (VS Code o Visual Studio)
1. Instala el SDK de .NET 8.
2. Ajusta `ConnectionStrings:Default` en `backend/VentasMultilinea.Api/appsettings.json`
   (autenticación SQL: `Server=...;Database=VentasMultilinea;User Id=...;Password=...;TrustServerCertificate=True;`).
3. `cd backend/VentasMultilinea.Api && dotnet restore && dotnet run` → API en http://localhost:5080 (prueba `/api/health`).
4. **Primer arranque:** la API crea el usuario `admin` y muestra en la consola una línea `CONTRASEÑA INICIAL: ...`. Cópiala, ingresa con `admin` y cámbiala en *Mi clave*.
   (Opcional: fija tu propia clave inicial con `Seed:AdminPassword`.)

## Usuarios y roles
| Rol | Dashboard | Productos | Clientes | Ventas | Usuarios |
|---|---|---|---|---|---|
| Admin | ver | crear/baja | crear | registrar y ver todas | administrar |
| Vendedor | no | solo ver | crear | registrar y ver solo las suyas | no |
| Almacen | no | crear/baja | solo ver | solo ver | no |

- Contraseñas con PBKDF2-SHA256 y sal; sesión con JWT (8 horas); login limitado a 5 intentos por minuto por IP.
- La clave JWT local está en `appsettings.Development.json` (excluido de Git). En producción define `Jwt__Key` (32+ caracteres) como variable de entorno.
- Endpoints nuevos: `POST /api/auth/login`, `GET /api/auth/me`, `POST /api/auth/cambiar-clave`, `GET|POST /api/usuarios`, `PUT /api/usuarios/{id}/estado`, `POST /api/usuarios/{id}/reset-clave`.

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
Pruebas automatizadas (xUnit), anulación de ventas, paginación, bloqueo de cuenta tras intentos fallidos.
