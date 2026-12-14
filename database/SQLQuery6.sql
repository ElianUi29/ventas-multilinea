USE VentasMultilinea;
GO
INSERT INTO LineaNegocio(Nombre,Descripcion) VALUES
 (N'Tecnología', N'Computo, celulares y accesorios'),
 (N'Hogar',      N'Electrodomésticos y menaje'),
 (N'Oficina',    N'Útiles y mobiliario de oficina');

INSERT INTO Producto(LineaId,Codigo,Nombre,PrecioVenta,Costo,Stock,StockMinimo) VALUES
 (1,'TEC-001',N'Laptop 15" 8GB',        2499.00,1900.00,15,3),
 (1,'TEC-002',N'Mouse inalámbrico',       45.00,  28.00,60,10),
 (1,'TEC-003',N'Monitor 24"',            699.00, 520.00,20,4),
 (2,'HOG-001',N'Licuadora 600W',         159.00, 105.00,25,5),
 (2,'HOG-002',N'Hervidor eléctrico',      89.00,  58.00,30,5),
 (2,'HOG-003',N'Set de ollas 7 piezas',  299.00, 210.00,12,3),
 (3,'OFI-001',N'Silla ergonómica',       420.00, 290.00,10,2),
 (3,'OFI-002',N'Resma papel A4',          19.00,  13.00,200,40),
 (3,'OFI-003',N'Escritorio 120cm',       350.00, 245.00, 8,2);

INSERT INTO Cliente(Documento,Nombre,Email,Telefono) VALUES
 ('20123456789',N'Comercial Andina SAC','compras@andina.pe','064-555-101'),
 ('45678912',   N'María Quispe',        'mquispe@mail.com','987654321'),
 ('20987654321',N'Distribuidora Sol EIRL','ventas@sol.pe','064-555-202');

-- Ventas de ejemplo
INSERT INTO Venta(Fecha,ClienteId,Total) VALUES
 (DATEADD(DAY,-6,SYSDATETIME()),1,2608.00),
 (DATEADD(DAY,-4,SYSDATETIME()),2, 248.00),
 (DATEADD(DAY,-2,SYSDATETIME()),3,1119.00),
 (DATEADD(DAY,-1,SYSDATETIME()),1, 808.00);

INSERT INTO VentaDetalle(VentaId,ProductoId,Cantidad,PrecioUnitario) VALUES
 (1,1,1,2499.00),(1,2,2,45.00),(1,8,1,19.00)
 ,(2,4,1,159.00),(2,5,1,89.00)
 ,(3,3,1,699.00),(3,7,1,420.00)
 ,(4,7,1,420.00),(4,9,1,350.00),(4,8,2,19.00);
GO
