import { api, auth } from './api.js';

// Si ya hay una sesión válida, se va directo a la página principal
if (!auth.expirada()) location.replace('inicio.html');

const $ = (s) => document.querySelector(s);
const GMAIL = /^(?=.{6,30}@)[a-z0-9]+(\.[a-z0-9]+)*@gmail\.com$/i;   // misma regla que la API

const formularios = { login: $('#formLogin'), registro: $('#formRegistro'), codigo: $('#formCodigo') };
const textos = {
  login: ['¡Bienvenido de nuevo!', 'Ingrese con su correo y contraseña.'],
  registro: ['¡Bienvenido!', 'Cree su cuenta con su correo de Gmail.'],
  codigo: ['Verifique su correo', 'Un último paso para activar su cuenta.'],
};
let correoPendiente = '';

const mensaje = (form, texto, tipo = 'error') => {
  const m = form.querySelector('.msg');
  m.textContent = texto;
  m.className = 'msg' + (texto ? ' ' + tipo : '');
};
const ocupado = (form, si) => form.querySelectorAll('button[type=submit]').forEach((b) => (b.disabled = si));

function mostrar(modo) {
  for (const [k, f] of Object.entries(formularios)) { f.hidden = k !== modo; mensaje(f, ''); }
  $('#titulo').textContent = textos[modo][0];
  $('#subtitulo').textContent = textos[modo][1];
  formularios[modo].querySelector('input')?.focus();
}
document.querySelectorAll('[data-ir]').forEach((b) => (b.onclick = () => mostrar(b.dataset.ir)));

// Mostrar / ocultar contraseña
document.querySelectorAll('.ojo').forEach((b) => {
  b.onclick = () => {
    const input = b.parentElement.querySelector('input');
    const ver = input.type === 'password';
    input.type = ver ? 'text' : 'password';
    b.setAttribute('aria-label', ver ? 'Ocultar contraseña' : 'Mostrar contraseña');
  };
});

// Indicador de fortaleza (3 niveles, como en la imagen de referencia)
function nivelFuerza(p) {
  if (!p) return 0;
  let pts = 0;
  if (p.length >= 8) pts++;
  if (p.length >= 12) pts++;
  if (/[a-z]/.test(p) && /[A-Z]/.test(p)) pts++;
  if (/\d/.test(p)) pts++;
  if (/[^A-Za-z0-9]/.test(p)) pts++;
  return pts <= 2 ? 1 : pts <= 3 ? 2 : 3;
}
$('#regPassword').addEventListener('input', (e) => {
  const n = nivelFuerza(e.target.value);
  $('#fuerza').dataset.nivel = n;
  $('#fuerzaTxt').textContent = ['', 'Débil', 'Media', 'Fuerte'][n];
});

// Enfriamiento del botón "Reenviar código"
let temporizador;
function enfriar(seg = 30) {
  const b = $('#reenviar');
  clearInterval(temporizador);
  let t = seg;
  b.disabled = true; b.textContent = `Reenviar (${t}s)`;
  temporizador = setInterval(() => {
    t--;
    if (t <= 0) { clearInterval(temporizador); b.disabled = false; b.textContent = 'Reenviar código'; }
    else b.textContent = `Reenviar (${t}s)`;
  }, 1000);
}
function irACodigo(email, texto, tipo) {
  correoPendiente = email;
  $('#correoDestino').textContent = email;
  mostrar('codigo');
  mensaje(formularios.codigo, texto, tipo);
}

// ---- Crear cuenta ----
formularios.registro.onsubmit = async (e) => {
  e.preventDefault();
  const f = e.target, d = Object.fromEntries(new FormData(f));
  const nombre = d.nombre.trim(), email = d.email.trim().toLowerCase();
  if (nombre.length < 3) return mensaje(f, 'Ingrese su nombre (mínimo 3 caracteres).');
  if (!GMAIL.test(email)) return mensaje(f, 'Use un correo Gmail válido, por ejemplo nombre@gmail.com.');
  if (d.password.length < 8 || !/[A-Za-z]/.test(d.password) || !/\d/.test(d.password))
    return mensaje(f, 'La contraseña debe tener 8 o más caracteres, con letras y números.');
  ocupado(f, true);
  try {
    await api.registro(nombre, email, d.password);
    irACodigo(email, 'Le enviamos un código de 6 dígitos.', 'ok');
    enfriar();
  } catch (err) { mensaje(f, err.message); }
  finally { ocupado(f, false); }
};

// ---- Verificar código: si es correcto, entra directo a la página principal ----
formularios.codigo.onsubmit = async (e) => {
  e.preventDefault();
  const f = e.target, codigo = new FormData(f).get('codigo').trim();
  if (!/^\d{6}$/.test(codigo)) return mensaje(f, 'Ingrese los 6 dígitos del código.');
  ocupado(f, true);
  try {
    auth.guardar(await api.verificar(correoPendiente, codigo));
    location.replace('inicio.html');
  } catch (err) { mensaje(f, err.message); ocupado(f, false); }
};

$('#reenviar').onclick = async () => {
  const f = formularios.codigo;
  try { await api.reenviarCodigo(correoPendiente); mensaje(f, 'Enviamos un código nuevo.', 'ok'); enfriar(); }
  catch (err) { mensaje(f, err.message); }
};

// ---- Iniciar sesión ----
formularios.login.onsubmit = async (e) => {
  e.preventDefault();
  const f = e.target, d = Object.fromEntries(new FormData(f));
  const usuario = d.usuario.trim();
  if (!usuario || !d.password) return mensaje(f, 'Ingrese su correo y contraseña.');
  ocupado(f, true);
  try {
    auth.guardar(await api.login(usuario, d.password));
    location.replace('inicio.html');
  } catch (err) {
    if (err.codigo === 'email_no_verificado') irACodigo(err.email || usuario, 'Su correo aún no está verificado. Pida un código nuevo si venció.', 'error');
    else mensaje(f, err.message);
    ocupado(f, false);
  }
};

// Si el navegador restaura esta página desde caché después de ingresar, se revisa la sesión
window.addEventListener('pageshow', (e) => { if (e.persisted && !auth.expirada()) location.replace('inicio.html'); });
