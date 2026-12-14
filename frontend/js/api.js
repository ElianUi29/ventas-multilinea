import { API_URL } from './config.js';

// ---- Sesión (se guarda solo mientras la pestaña esté abierta) ----
const KEY = 'ventas.sesion';
let sesion = null;
try { sesion = JSON.parse(sessionStorage.getItem(KEY) || 'null'); } catch { sesion = null; }

export const auth = {
  user: () => sesion?.usuario || null,
  token: () => sesion?.token || null,
  expirada: () => !sesion || new Date(sesion.expira) <= new Date(),
  guardar(s) { sesion = s; try { sessionStorage.setItem(KEY, JSON.stringify(s)); } catch { /* sin almacenamiento */ } },
  limpiar() { sesion = null; try { sessionStorage.removeItem(KEY); } catch { /* nada */ } },
};

async function req(path, opts = {}) {
  const headers = { 'Content-Type': 'application/json' };
  if (auth.token()) headers.Authorization = `Bearer ${auth.token()}`;
  const res = await fetch(API_URL + path, { ...opts, headers });
  const data = res.status === 204 ? null : await res.json().catch(() => null);
  const fallo = (msg) => Object.assign(new Error(msg), { codigo: data?.codigo, email: data?.email });

  if (res.status === 401 && auth.token()) {            // token vencido o inválido
    auth.limpiar();
    window.dispatchEvent(new Event('sesion-expirada'));
    throw fallo('Su sesión venció. Ingrese nuevamente.');
  }
  if (res.status === 403) throw fallo(data?.error || 'No tiene permiso para realizar esta acción.');
  if (res.status === 429) throw fallo(data?.error || 'Demasiados intentos. Espere un momento.');
  if (!res.ok) throw fallo(data?.error || data?.title || `Error ${res.status}`);
  return data;
}
const post = (path, body) => req(path, { method: 'POST', body: JSON.stringify(body) });
const put = (path, body) => req(path, { method: 'PUT', body: JSON.stringify(body) });

export const api = {
  // acceso y registro
  login: (usuario, password) => post('/auth/login', { usuario, password }),
  registro: (nombre, email, password) => post('/auth/registro', { nombre, email, password }),
  verificar: (email, codigo) => post('/auth/verificar', { email, codigo }),
  reenviarCodigo: (email) => post('/auth/reenviar-codigo', { email }),
  cambiarClave: (actual, nueva) => post('/auth/cambiar-clave', { actual, nueva }),
  // usuarios (Admin)
  usuarios: () => req('/usuarios'),
  crearUsuario: (u) => post('/usuarios', u),
  estadoUsuario: (id, activo) => put(`/usuarios/${id}/estado`, { activo }),
  resetClave: (id, password) => post(`/usuarios/${id}/reset-clave`, { password }),
  // negocio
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
