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

public class VentaResumen { public int Id { get; set; } public DateTime Fecha { get; set; } public string Cliente { get; set; } = ""; public decimal Total { get; set; } public string Estado { get; set; } = ""; }

public class ItemVenta { public int ProductoId { get; set; } public int Cantidad { get; set; } }
public class NuevaVenta { public int ClienteId { get; set; } public List<ItemVenta> Items { get; set; } = new(); }
public class StockRow { public int Id { get; set; } public decimal PrecioVenta { get; set; } public int Stock { get; set; } public string Nombre { get; set; } = ""; }

// ---- Dashboard ----
public class Kpi { public decimal VentasTotales { get; set; } public int NumVentas { get; set; } public decimal TicketPromedio { get; set; } public int StockBajo { get; set; } }
public class VentaPorLinea { public string Linea { get; set; } = ""; public decimal Ventas { get; set; } public decimal Utilidad { get; set; } public int Unidades { get; set; } }
public class TopProducto { public string Producto { get; set; } = ""; public string Linea { get; set; } = ""; public int Unidades { get; set; } public decimal Ventas { get; set; } }
public class VentaDia { public DateTime Dia { get; set; } public decimal Total { get; set; } }
