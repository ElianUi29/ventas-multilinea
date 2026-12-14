namespace VentasMultilinea.Api;

// ---- Entidades / DTOs (capa de dominio) ----
public class Linea { public int Id { get; set; } public string Nombre { get; set; } = ""; public string? Descripcion { get; set; } public bool Activo { get; set; } }

public class Producto
{
    public int Id { get; set; }
    public int LineaId { get; set; }
    public string? Linea { get; set; }
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public decimal PrecioVenta { get; set; }
    public decimal Costo { get; set; }
    public int Stock { get; set; }
    public int StockMinimo { get; set; }
}

public class Cliente { public int Id { get; set; } public string Documento { get; set; } = ""; public string Nombre { get; set; } = ""; public string? Email { get; set; } public string? Telefono { get; set; } }

public class VentaResumen { public int Id { get; set; } public DateTime Fecha { get; set; } public string Cliente { get; set; } = ""; public string? Vendedor { get; set; } public decimal Total { get; set; } public string Estado { get; set; } = ""; }

public class ItemVenta { public int ProductoId { get; set; } public int Cantidad { get; set; } }
public class NuevaVenta { public int ClienteId { get; set; } public List<ItemVenta> Items { get; set; } = new(); }
public class StockRow { public int Id { get; set; } public decimal PrecioVenta { get; set; } public int Stock { get; set; } public string Nombre { get; set; } = ""; }

// ---- Dashboard ----
public class Kpi { public decimal VentasTotales { get; set; } public int NumVentas { get; set; } public decimal TicketPromedio { get; set; } public int StockBajo { get; set; } }
public class VentaPorLinea { public string Linea { get; set; } = ""; public decimal Ventas { get; set; } public decimal Utilidad { get; set; } public int Unidades { get; set; } }
public class TopProducto { public string Producto { get; set; } = ""; public string Linea { get; set; } = ""; public int Unidades { get; set; } public decimal Ventas { get; set; } }
public class VentaDia { public DateTime Dia { get; set; } public decimal Total { get; set; } }

// ---- Usuarios y autenticación ----
public static class Roles
{
    public const string Admin = "Admin";
    public const string Vendedor = "Vendedor";
    public const string Almacen = "Almacen";
    public static readonly string[] Todos = { Admin, Vendedor, Almacen };
}

public class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "VentasMultilinea";
    public string Audience { get; set; } = "VentasMultilinea.Web";
    public int ExpiraMinutos { get; set; } = 480;
}

public class UsuarioDb { public int Id { get; set; } public string NombreUsuario { get; set; } = ""; public string? Email { get; set; } public bool EmailVerificado { get; set; } = true; public string NombreCompleto { get; set; } = ""; public string PasswordHash { get; set; } = ""; public string Rol { get; set; } = ""; public bool Activo { get; set; } }
public class UsuarioDto { public int Id { get; set; } public string NombreUsuario { get; set; } = ""; public string NombreCompleto { get; set; } = ""; public string Rol { get; set; } = ""; public bool Activo { get; set; } }

public class LoginRequest { public string Usuario { get; set; } = ""; public string Password { get; set; } = ""; }
public class NuevoUsuario { public string NombreUsuario { get; set; } = ""; public string NombreCompleto { get; set; } = ""; public string Rol { get; set; } = ""; public string Password { get; set; } = ""; }
public class CambioClave { public string Actual { get; set; } = ""; public string Nueva { get; set; } = ""; }
public class EstadoUsuario { public bool Activo { get; set; } }
public class ResetClave { public string Password { get; set; } = ""; }

// ---- Registro y verificación de correo ----
public class RegistroRequest { public string Nombre { get; set; } = ""; public string Email { get; set; } = ""; public string Password { get; set; } = ""; }
public class VerificarRequest { public string Email { get; set; } = ""; public string Codigo { get; set; } = ""; }
public class ReenviarRequest { public string Email { get; set; } = ""; }
public class ExistenteRow { public int Id { get; set; } public bool EmailVerificado { get; set; } }
public class UsuarioVerif
{
    public int Id { get; set; } public string NombreUsuario { get; set; } = ""; public string NombreCompleto { get; set; } = "";
    public string Rol { get; set; } = ""; public bool Activo { get; set; }
    public string? CodigoHash { get; set; } public int CodigoIntentos { get; set; } public int Vigente { get; set; }
}
