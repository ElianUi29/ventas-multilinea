import { api } from './api.js';

const $ = (s, r = document) => r.querySelector(s);
const fmt = (n) => new Intl.NumberFormat('es-PE', { style: 'currency', currency: 'PEN' }).format(n || 0);
const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

function toast(msg, err = false) {
  const t = $('#toast');
  t.textContent = msg;
  t.className = 'show' + (err ? ' err' : '');
  setTimeout(() => (t.className = ''), 2800);
}

// ---------------- Dashboard ----------------
async function dashboard(el) {
  const { kpi, porLinea, top, dias } = await api.dashboard();
  const maxL = Math.max(...porLinea.map((l) => l.ventas), 1);
  const maxD = Math.max(...dias.map((d) => d.total), 1);
  el.innerHTML = `
    <div class="grid">
      <div class="card kpi"><small>Ventas totales</small><strong>${fmt(kpi.ventasTotales)}</strong></div>
      <div class="card kpi"><small>N.º de ventas</small><strong>${kpi.numVentas}</strong></div>
      <div class="card kpi"><small>Ticket promedio</small><strong>${fmt(kpi.ticketPromedio)}</strong></div>
      <div class="card kpi"><small>Productos con stock bajo</small><strong class="${kpi.stockBajo ? 'low' : ''}">${kpi.stockBajo}</strong></div>
    </div>
    <div class="card"><h2>Ventas y utilidad por línea de negocio</h2>
      ${porLinea.map((l) => `<div class="bar-row"><span>${esc(l.linea)}</span>
        <div class="bar"><span style="width:${(l.ventas / maxL) * 100}%"></span></div>
        <span class="num">${fmt(l.ventas)}</span></div>
        <div class="muted" style="font-size:.78rem;margin:-4px 0 6px 120px">Utilidad ${fmt(l.utilidad)} · ${l.unidades} uds.</div>`).join('')}
    </div>
    <div class="card"><h2>Ventas últimos 14 días</h2>
      <div class="spark">${dias.map((d) => `<span title="${esc(d.dia.slice(0, 10))}: ${fmt(d.total)}" style="height:${(d.total / maxD) * 100}%"></span>`).join('') || '<span class="muted">Sin datos</span>'}</div>
    </div>
    <div class="card"><h2>Top 5 productos</h2><div class="table-wrap"><table>
      <tr><th>Producto</th><th>Línea</th><th class="num">Unidades</th><th class="num">Ventas</th></tr>
      ${top.map((t) => `<tr><td>${esc(t.producto)}</td><td>${esc(t.linea)}</td><td class="num">${t.unidades}</td><td class="num">${fmt(t.ventas)}</td></tr>`).join('')}
    </table></div></div>`;
}

// ---------------- Productos ----------------
async function productos(el) {
  const lineas = await api.lineas();
  el.innerHTML = `
    <div class="card"><h2>Nuevo producto</h2>
      <form id="f">
        <label>Línea<select name="lineaId" required>${lineas.map((l) => `<option value="${l.id}">${esc(l.nombre)}</option>`).join('')}</select></label>
        <label>Código<input name="codigo" required maxlength="30"></label>
        <label>Nombre<input name="nombre" required maxlength="120"></label>
        <label>Precio venta<input name="precioVenta" type="number" step="0.01" min="0" required></label>
        <label>Costo<input name="costo" type="number" step="0.01" min="0" required></label>
        <label>Stock<input name="stock" type="number" min="0" value="0" required></label>
        <button class="primary">Guardar</button>
      </form></div>
    <div class="card"><h2>Inventario</h2>
      <label style="max-width:240px;margin-bottom:10px">Filtrar por línea
        <select id="flt"><option value="">Todas</option>${lineas.map((l) => `<option value="${l.id}">${esc(l.nombre)}</option>`).join('')}</select></label>
      <div class="table-wrap" id="tbl"></div></div>`;

  const draw = async () => {
    const list = await api.productos($('#flt').value);
    $('#tbl').innerHTML = `<table><tr><th>Código</th><th>Producto</th><th>Línea</th><th class="num">Precio</th><th class="num">Stock</th><th></th></tr>
      ${list.map((p) => `<tr><td>${esc(p.codigo)}</td><td>${esc(p.nombre)}</td><td>${esc(p.linea)}</td>
      <td class="num">${fmt(p.precioVenta)}</td><td class="num ${p.stock <= p.stockMinimo ? 'low' : ''}">${p.stock}</td>
      <td><button class="ghost" data-del="${p.id}">Baja</button></td></tr>`).join('')}</table>`;
  };
  $('#flt').onchange = draw;
  $('#tbl').onclick = async (e) => {
    const id = e.target.dataset.del;
    if (id && confirm('¿Dar de baja este producto?')) { await api.eliminarProducto(id); toast('Producto dado de baja'); draw(); }
  };
  $('#f').onsubmit = async (e) => {
    e.preventDefault();
    const d = Object.fromEntries(new FormData(e.target));
    try {
      await api.crearProducto({ lineaId: +d.lineaId, codigo: d.codigo.trim(), nombre: d.nombre.trim(), precioVenta: +d.precioVenta, costo: +d.costo, stock: +d.stock, stockMinimo: 5 });
      e.target.reset(); toast('Producto creado'); draw();
    } catch (err) { toast(err.message, true); }
  };
  draw();
}

// ---------------- Clientes ----------------
async function clientes(el) {
  el.innerHTML = `
    <div class="card"><h2>Nuevo cliente</h2>
      <form id="f">
        <label>Documento (DNI/RUC)<input name="documento" required maxlength="20"></label>
        <label>Nombre / Razón social<input name="nombre" required maxlength="120"></label>
        <label>Email<input name="email" type="email"></label>
        <label>Teléfono<input name="telefono"></label>
        <button class="primary">Guardar</button>
      </form></div>
    <div class="card"><h2>Clientes</h2><div class="table-wrap" id="tbl"></div></div>`;
  const draw = async () => {
    const list = await api.clientes();
    $('#tbl').innerHTML = `<table><tr><th>Documento</th><th>Nombre</th><th>Email</th><th>Teléfono</th></tr>
      ${list.map((c) => `<tr><td>${esc(c.documento)}</td><td>${esc(c.nombre)}</td><td>${esc(c.email)}</td><td>${esc(c.telefono)}</td></tr>`).join('')}</table>`;
  };
  $('#f').onsubmit = async (e) => {
    e.preventDefault();
    const d = Object.fromEntries(new FormData(e.target));
    try { await api.crearCliente(d); e.target.reset(); toast('Cliente creado'); draw(); }
    catch (err) { toast(err.message, true); }
  };
  draw();
}

// ---------------- Ventas ----------------
async function ventas(el) {
  const [cls, prods] = await Promise.all([api.clientes(), api.productos()]);
  const opts = prods.map((p) => `<option value="${p.id}" data-precio="${p.precioVenta}">${esc(p.nombre)} — ${fmt(p.precioVenta)} (stock ${p.stock})</option>`).join('');
  const rowHtml = () => `<div class="item-row"><select required>${opts}</select><input type="number" min="1" value="1" required><button type="button" class="ghost" data-rm>✕</button></div>`;

  el.innerHTML = `
    <div class="card"><h2>Registrar venta</h2>
      <form id="f" style="display:block">
        <label style="max-width:360px;margin-bottom:12px">Cliente<select name="cliente" required>${cls.map((c) => `<option value="${c.id}">${esc(c.nombre)}</option>`).join('')}</select></label>
        <div id="items">${rowHtml()}</div>
        <p><button type="button" class="ghost" id="add">+ Agregar ítem</button></p>
        <p><strong>Total estimado: <span id="tot">${fmt(0)}</span></strong></p>
        <button class="primary">Registrar venta</button>
      </form></div>
    <div class="card"><h2>Últimas ventas</h2><div class="table-wrap" id="tbl"></div></div>`;

  const recalc = () => {
    let t = 0;
    document.querySelectorAll('.item-row').forEach((r) => {
      const sel = $('select', r); const q = +$('input', r).value || 0;
      t += (+sel.selectedOptions[0]?.dataset.precio || 0) * q;
    });
    $('#tot').textContent = fmt(t);
  };
  const draw = async () => {
    const list = await api.ventas();
    $('#tbl').innerHTML = `<table><tr><th>N.º</th><th>Fecha</th><th>Cliente</th><th class="num">Total</th><th>Estado</th></tr>
      ${list.map((v) => `<tr><td>${v.id}</td><td>${new Date(v.fecha).toLocaleString('es-PE')}</td><td>${esc(v.cliente)}</td><td class="num">${fmt(v.total)}</td><td>${esc(v.estado)}</td></tr>`).join('')}</table>`;
  };
  $('#add').onclick = () => { $('#items').insertAdjacentHTML('beforeend', rowHtml()); recalc(); };
  $('#items').onchange = recalc; $('#items').oninput = recalc;
  $('#items').onclick = (e) => { if (e.target.dataset.rm !== undefined && document.querySelectorAll('.item-row').length > 1) { e.target.closest('.item-row').remove(); recalc(); } };
  $('#f').onsubmit = async (e) => {
    e.preventDefault();
    const items = [...document.querySelectorAll('.item-row')].map((r) => ({ productoId: +$('select', r).value, cantidad: +$('input', r).value }));
    try {
      const r = await api.crearVenta({ clienteId: +e.target.cliente.value, items });
      toast(`Venta #${r.id} registrada: ${fmt(r.total)}`); nav('ventas');
    } catch (err) { toast(err.message, true); }
  };
  recalc(); draw();
}

// ---------------- Navegación ----------------
const views = { dashboard, ventas, productos, clientes };
async function nav(name) {
  document.querySelectorAll('nav button').forEach((b) => b.classList.toggle('active', b.dataset.view === name));
  const el = $('#view');
  el.innerHTML = '<p class="muted">Cargando…</p>';
  try { await views[name](el); }
  catch (e) { el.innerHTML = `<p class="error">No se pudo conectar con la API: ${esc(e.message)}</p>`; }
}
document.querySelector('nav').onclick = (e) => { if (e.target.dataset.view) nav(e.target.dataset.view); };
nav('dashboard');
