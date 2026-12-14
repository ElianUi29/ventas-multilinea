using System.Data;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Dapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Tokens;
using VentasMultilinea.Api;

var builder = WebApplication.CreateBuilder(args);

var cs = builder.Configuration.GetConnectionString("Default")
         ?? throw new InvalidOperationException("Falta ConnectionStrings:Default");
var origins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
    throw new InvalidOperationException("Configure Jwt:Key con al menos 32 caracteres (appsettings.Development.json, dotnet user-secrets o la variable de entorno Jwt__Key).");

builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddScoped<IDbConnection>(_ => new SqlConnection(cs));

// ---- Autenticación JWT ----
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<TokenService>();

// ---- Correo (verificación de cuenta) ----
builder.Services.AddSingleton(builder.Configuration.GetSection("Smtp").Get<SmtpOptions>() ?? new SmtpOptions());
builder.Services.AddSingleton<EmailService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = jwt.Issuer,
        ValidateAudience = true, ValidAudience = jwt.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
        ValidateLifetime = true, ClockSkew = TimeSpan.FromMinutes(1),
        NameClaimType = "name", RoleClaimType = "role"
    };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("registro", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(10) }));
});

var app = builder.Build();

await Bootstrap.CrearAdminSiNoExisteAsync(cs, app.Logger, builder.Configuration["Seed:AdminPassword"]);

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Todo /api exige sesión, salvo lo marcado con AllowAnonymous (health y login)
var api = app.MapGroup("/api").RequireAuthorization();

// Roles por tipo de operación
const string Inventario = $"{Roles.Admin},{Roles.Almacen}";
const string Comercial = $"{Roles.Admin},{Roles.Vendedor}";
static AuthorizeAttribute Solo(string roles) => new() { Roles = roles };
static int UsuarioId(ClaimsPrincipal u) => int.Parse(u.FindFirstValue("sub")!);

api.MapGet("/health", () => Results.Ok(new { status = "ok", time = DateTime.UtcNow })).AllowAnonymous();
api.MapAuth();

// ---------- Líneas de negocio ----------
api.MapGet("/lineas", async (IDbConnection db) =>
    Results.Ok(await db.QueryAsync<Linea>("SELECT Id, Nombre, Descripcion, Activo FROM LineaNegocio WHERE Activo = 1 ORDER BY Nombre")));

api.MapPost("/lineas", async (Linea l, IDbConnection db) =>
{
    if (string.IsNullOrWhiteSpace(l.Nombre)) return Results.BadRequest(new { error = "El nombre es obligatorio." });
    var id = await db.ExecuteScalarAsync<int>(
        "INSERT INTO LineaNegocio(Nombre, Descripcion) OUTPUT INSERTED.Id VALUES(@Nombre, @Descripcion)", l);
    return Results.Created($"/api/lineas/{id}", new { id });
}).RequireAuthorization(Solo(Roles.Admin));

// ---------- Productos ----------
api.MapGet("/productos", async (int? lineaId, IDbConnection db) =>
    Results.Ok(await db.QueryAsync<Producto>(@"
        SELECT p.Id, p.LineaId, l.Nombre AS Linea, p.Codigo, p.Nombre, p.PrecioVenta, p.Costo, p.Stock, p.StockMinimo
        FROM Producto p JOIN LineaNegocio l ON l.Id = p.LineaId
        WHERE p.Activo = 1 AND (@lineaId IS NULL OR p.LineaId = @lineaId)
        ORDER BY l.Nombre, p.Nombre", new { lineaId })));

api.MapPost("/productos", async (Producto p, IDbConnection db) =>
{
    if (string.IsNullOrWhiteSpace(p.Codigo) || string.IsNullOrWhiteSpace(p.Nombre))
        return Results.BadRequest(new { error = "Código y nombre son obligatorios." });
    if (p.PrecioVenta < 0 || p.Costo < 0 || p.Stock < 0)
        return Results.BadRequest(new { error = "Precio, costo y stock no pueden ser negativos." });
    try
    {
        var id = await db.ExecuteScalarAsync<int>(@"
            INSERT INTO Producto(LineaId, Codigo, Nombre, PrecioVenta, Costo, Stock, StockMinimo)
            OUTPUT INSERTED.Id
            VALUES(@LineaId, @Codigo, @Nombre, @PrecioVenta, @Costo, @Stock, @StockMinimo)", p);
        return Results.Created($"/api/productos/{id}", new { id });
    }
    catch (SqlException ex) when (ex.Number is 2601 or 2627)
    {
        return Results.Conflict(new { error = "Ya existe un producto con ese código." });
    }
}).RequireAuthorization(Solo(Inventario));

api.MapPut("/productos/{id:int}", async (int id, Producto p, IDbConnection db) =>
{
    var n = await db.ExecuteAsync(@"
        UPDATE Producto SET Nombre=@Nombre, PrecioVenta=@PrecioVenta, Costo=@Costo,
                            Stock=@Stock, StockMinimo=@StockMinimo, LineaId=@LineaId
        WHERE Id=@id AND Activo=1",
        new { id, p.Nombre, p.PrecioVenta, p.Costo, p.Stock, p.StockMinimo, p.LineaId });
    return n == 0 ? Results.NotFound() : Results.NoContent();
}).RequireAuthorization(Solo(Inventario));

api.MapDelete("/productos/{id:int}", async (int id, IDbConnection db) =>
{
    var n = await db.ExecuteAsync("UPDATE Producto SET Activo = 0 WHERE Id = @id", new { id }); // baja lógica
    return n == 0 ? Results.NotFound() : Results.NoContent();
}).RequireAuthorization(Solo(Inventario));

// ---------- Clientes ----------
api.MapGet("/clientes", async (IDbConnection db) =>
    Results.Ok(await db.QueryAsync<Cliente>("SELECT Id, Documento, Nombre, Email, Telefono FROM Cliente ORDER BY Nombre")));

api.MapPost("/clientes", async (Cliente c, IDbConnection db) =>
{
    if (string.IsNullOrWhiteSpace(c.Documento) || string.IsNullOrWhiteSpace(c.Nombre))
        return Results.BadRequest(new { error = "Documento y nombre son obligatorios." });
    try
    {
        var id = await db.ExecuteScalarAsync<int>(
            "INSERT INTO Cliente(Documento, Nombre, Email, Telefono) OUTPUT INSERTED.Id VALUES(@Documento, @Nombre, @Email, @Telefono)", c);
        return Results.Created($"/api/clientes/{id}", new { id });
    }
    catch (SqlException ex) when (ex.Number is 2601 or 2627)
    {
        return Results.Conflict(new { error = "Ya existe un cliente con ese documento." });
    }
}).RequireAuthorization(Solo(Comercial));

// ---------- Ventas ----------
// Admin y Almacén ven todas; el Vendedor solo las suyas.
api.MapGet("/ventas", async (ClaimsPrincipal user, IDbConnection db) =>
{
    int? soloDe = user.IsInRole(Roles.Vendedor) ? UsuarioId(user) : null;
    return Results.Ok(await db.QueryAsync<VentaResumen>(@"
        SELECT TOP 100 v.Id, v.Fecha, c.Nombre AS Cliente, u.NombreCompleto AS Vendedor, v.Total, v.Estado
        FROM Venta v
        JOIN Cliente c ON c.Id = v.ClienteId
        LEFT JOIN Usuario u ON u.Id = v.UsuarioId
        WHERE (@soloDe IS NULL OR v.UsuarioId = @soloDe)
        ORDER BY v.Fecha DESC", new { soloDe }));
});

// Registro transaccional: valida stock, calcula total en el servidor, descuenta inventario y guarda el vendedor.
api.MapPost("/ventas", async (NuevaVenta v, ClaimsPrincipal user, IDbConnection db) =>
{
    if (v.Items.Count == 0) return Results.BadRequest(new { error = "La venta requiere al menos un ítem." });
    if (v.Items.Any(i => i.Cantidad <= 0)) return Results.BadRequest(new { error = "Las cantidades deben ser mayores a cero." });

    db.Open();
    using var tx = db.BeginTransaction();

    if (await db.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM Cliente WHERE Id = @Id", new { Id = v.ClienteId }, tx) == 0)
        return Results.BadRequest(new { error = "El cliente no existe." });

    var lineas = new List<(int ProductoId, int Cantidad, decimal Precio)>();
    foreach (var item in v.Items.GroupBy(i => i.ProductoId).Select(g => new ItemVenta { ProductoId = g.Key, Cantidad = g.Sum(x => x.Cantidad) }))
    {
        var p = await db.QuerySingleOrDefaultAsync<StockRow>(
            "SELECT Id, Nombre, PrecioVenta, Stock FROM Producto WITH (UPDLOCK, ROWLOCK) WHERE Id = @Id AND Activo = 1",
            new { Id = item.ProductoId }, tx);
        if (p is null) return Results.BadRequest(new { error = $"Producto {item.ProductoId} no existe." });
        if (p.Stock < item.Cantidad) return Results.Conflict(new { error = $"Stock insuficiente de '{p.Nombre}' (disponible: {p.Stock})." });
        lineas.Add((p.Id, item.Cantidad, p.PrecioVenta));
    }

    var total = lineas.Sum(l => l.Cantidad * l.Precio);
    var ventaId = await db.ExecuteScalarAsync<int>(
        "INSERT INTO Venta(ClienteId, UsuarioId, Total) OUTPUT INSERTED.Id VALUES(@ClienteId, @UsuarioId, @Total)",
        new { v.ClienteId, UsuarioId = UsuarioId(user), Total = total }, tx);

    foreach (var l in lineas)
    {
        await db.ExecuteAsync(
            "INSERT INTO VentaDetalle(VentaId, ProductoId, Cantidad, PrecioUnitario) VALUES(@ventaId, @ProductoId, @Cantidad, @Precio)",
            new { ventaId, l.ProductoId, l.Cantidad, l.Precio }, tx);
        await db.ExecuteAsync("UPDATE Producto SET Stock = Stock - @Cantidad WHERE Id = @ProductoId",
            new { l.Cantidad, l.ProductoId }, tx);
    }

    tx.Commit();
    return Results.Created($"/api/ventas/{ventaId}", new { id = ventaId, total });
}).RequireAuthorization(Solo(Comercial));

// ---------- Dashboard (solo Admin) ----------
api.MapGet("/dashboard", async (IDbConnection db) =>
{
    var kpi = await db.QuerySingleAsync<Kpi>(@"
        SELECT ISNULL(SUM(Total),0) AS VentasTotales, COUNT(*) AS NumVentas, ISNULL(AVG(Total),0) AS TicketPromedio,
               (SELECT COUNT(*) FROM Producto WHERE Activo = 1 AND Stock <= StockMinimo) AS StockBajo
        FROM Venta WHERE Estado = 'Completada'");

    var porLinea = await db.QueryAsync<VentaPorLinea>(@"
        SELECT l.Nombre AS Linea,
               ISNULL(SUM(d.Subtotal),0) AS Ventas,
               ISNULL(SUM(d.Subtotal - d.Cantidad * p.Costo),0) AS Utilidad,
               ISNULL(SUM(d.Cantidad),0) AS Unidades
        FROM LineaNegocio l
        LEFT JOIN Producto p ON p.LineaId = l.Id
        LEFT JOIN (SELECT d.* FROM VentaDetalle d JOIN Venta v ON v.Id = d.VentaId WHERE v.Estado = 'Completada') d ON d.ProductoId = p.Id
        WHERE l.Activo = 1
        GROUP BY l.Nombre ORDER BY Ventas DESC");

    var top = await db.QueryAsync<TopProducto>(@"
        SELECT TOP 5 p.Nombre AS Producto, l.Nombre AS Linea, SUM(d.Cantidad) AS Unidades, SUM(d.Subtotal) AS Ventas
        FROM VentaDetalle d
        JOIN Venta v ON v.Id = d.VentaId AND v.Estado = 'Completada'
        JOIN Producto p ON p.Id = d.ProductoId
        JOIN LineaNegocio l ON l.Id = p.LineaId
        GROUP BY p.Nombre, l.Nombre ORDER BY Ventas DESC");

    var dias = await db.QueryAsync<VentaDia>(@"
        SELECT CAST(Fecha AS DATE) AS Dia, SUM(Total) AS Total
        FROM Venta WHERE Estado = 'Completada' AND Fecha >= DATEADD(DAY, -14, SYSDATETIME())
        GROUP BY CAST(Fecha AS DATE) ORDER BY Dia");

    return Results.Ok(new { kpi, porLinea, top, dias });
}).RequireAuthorization(Solo(Roles.Admin));

app.Run();
