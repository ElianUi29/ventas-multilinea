import { API_URL } from './config.js';

async function req(path, opts = {}) {
  const res = await fetch(API_URL + path, { headers: { 'Content-Type': 'application/json' }, ...opts });
  const data = res.status === 204 ? null : await res.json().catch(() => null);
  if (!res.ok) throw new Error(data?.error || data?.title || `Error ${res.status}`);
  return data;
}
const post = (path, body) => req(path, { method: 'POST', body: JSON.stringify(body) });

export const api = {
  dashboard: () => req('/dashboard'),
  lineas: () => req('/lineas'),
  productos: (lineaId) => req('/productos' + (lineaId ? `?lineaId=${encodeURIComponent(lineaId)}` : '')),
  crearProducto: (p) => post('/productos', p),
  eliminarProducto: (id) => req(`/productos/${id}`, { method: 'DELETE' }),
  clientes: () => req('/clientes'),
  crearCliente: (c) => post('/clientes', c),
  ventas: () => req('/ventas'),
  crearVenta: (v) => post('/ventas', v),
};
