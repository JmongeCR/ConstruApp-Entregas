import { useState } from 'react';
import { Typography, Button, Alert, Stack, Tabs, Tab, Chip } from '@mui/material';
import { Tarjeta, Formulario, EstadoCarga, Historial } from './comunes';
import { api, useDatos, useAccion } from './recursos';

const VACIA = '00000000-0000-0000-0000-000000000000';
export default function Administracion() {
  const [tab, setTab] = useState('categorias');
  return <><Tabs value={tab} onChange={(_, v) => setTab(v)} variant="scrollable" scrollButtons="auto" sx={{ mb: 2 }}>
    <Tab value="categorias" label="Categorías" /><Tab value="contenido" label="Contenido público" /><Tab value="parametros" label="Parámetros" />
  </Tabs>{tab === 'parametros' ? <Parametros /> : <Catalogo key={tab} tipo={tab} />}</>;
}
function Catalogo({ tipo }) {
  const contenido = tipo === 'contenido';
  const recurso = useDatos('/sprint4/admin/' + tipo);
  const [edicion, editar] = useState(null);
  const accion = useAccion(recurso.recargar);
  const campos = contenido
    ? [{ key: 'titulo', label: 'Título', max: 200 }, { key: 'slug', label: 'Dirección de la página', max: 100, ayuda: 'Ejemplo: preguntas-frecuentes' },
      { key: 'texto', label: 'Contenido', tipo: 'texto' }, { key: 'activo', label: 'Publicado en el menú público', tipo: 'boolean' }]
    : [{ key: 'nombre', label: 'Nombre', max: 100 }, { key: 'descripcion', label: 'Descripción', tipo: 'texto', max: 1000 },
      { key: 'activa', label: 'Disponible para nuevas selecciones', tipo: 'boolean' }];
  return <>
    {accion.aviso && <Alert severity={accion.aviso.severity}>{accion.aviso.texto}</Alert>}
    <Button variant="contained" sx={{ mb: 2 }} onClick={() => editar(contenido
      ? { version: VACIA, titulo: '', slug: '', texto: '', activo: true }
      : { version: VACIA, nombre: '', descripcion: '', activa: true })}>Crear {contenido ? 'página' : 'categoría'}</Button>
    {edicion && <Tarjeta titulo={edicion.id ? 'Editar' : 'Crear'}>
      <Formulario campos={campos} valor={edicion} cambiar={editar} ocupado={accion.ocupado} cancelar={() => editar(null)}
        guardar={async () => {
          const url = '/sprint4/admin/' + tipo + (edicion.id ? '/' + edicion.id : '');
          if (await accion.ejecutar(() => edicion.id ? api.put(url, edicion) : api.post(url, edicion))) {
            editar(null);
            if (contenido) window.dispatchEvent(new Event('construapp:contenido-publico'));
          }
        }} />
    </Tarjeta>}
    <EstadoCarga recurso={recurso} />
    {recurso.data?.length === 0 && <Alert severity="info">No hay registros.</Alert>}
    {recurso.data?.map(r => <Tarjeta key={r.id} titulo={r.titulo || r.nombre}>
      <Chip label={(r.activo ?? r.activa) ? 'Activo' : 'Inactivo'} size="small" sx={{ mb: 1 }} />
      <Typography sx={{ whiteSpace: 'pre-wrap' }}>{r.texto || r.descripcion}</Typography>
      <Button onClick={() => editar(r)}>Editar</Button>
      {contenido && <><Button href={'/informacion/' + r.slug}>Ver página</Button><Historial json={r.historialJson} /></>}
    </Tarjeta>)}
  </>;
}
const nombres = {
  'negocio.comision_porcentaje': 'Comisión de la plataforma (%)',
  'negocio.max_pago_crc': 'Límite por pago en colones',
  'reclamos.plazo_dias': 'Plazo de resolución de reclamos (días)',
  'proyectos.max_propuestas': 'Máximo de propuestas por proyecto',
};
function Parametros() {
  const recurso = useDatos('/sprint4/admin/parametros');
  const accion = useAccion(recurso.recargar);
  const [confirmar, setConfirmar] = useState(false);
  return <>
    <Alert severity="info" sx={{ mb: 2 }}>Los cambios se aplican a nuevas operaciones. Los pagos existentes conservan la comisión registrada. Los campos vacíos requieren configuración.</Alert>
    {accion.aviso && <Alert severity={accion.aviso.severity}>{accion.aviso.texto}</Alert>}<EstadoCarga recurso={recurso} />
    {recurso.data?.map(r => <Parametro key={r.clave + r.version} parametro={r} recargar={recurso.recargar} />)}
    {!confirmar ? <Button color="warning" onClick={() => setConfirmar(true)}>Restaurar valores originales</Button>
      : <Tarjeta titulo="Confirmar restauración"><Typography>Se restaurarán los valores originales de todos los parámetros operativos y métodos de pago. La acción quedará registrada.</Typography>
        <Stack direction="row"><Button disabled={accion.ocupado} color="warning" onClick={async () => {
          if (await accion.ejecutar(() => api.post('/sprint4/admin/parametros/restaurar'))) setConfirmar(false);
        }}>Confirmar restauración</Button><Button onClick={() => setConfirmar(false)}>Cancelar</Button></Stack></Tarjeta>}
  </>;
}
function Parametro({ parametro: p, recargar }) {
  const [valor, cambiar] = useState({ valor: p.valor });
  const accion = useAccion(recargar);
  const metodo = p.clave.startsWith('pagos.');
  const nombre = nombres[p.clave] || ('Permitir pagos por ' + p.clave.split('.')[1]);
  return <Tarjeta titulo={nombre}>{accion.aviso && <Alert severity={accion.aviso.severity}>{accion.aviso.texto}</Alert>}
    <Formulario campos={[{ key: 'valor', label: metodo ? 'Estado' : 'Valor',
      opciones: metodo ? [{ value: 'true', label: 'Habilitado' }, { value: 'false', label: 'Deshabilitado' }] : undefined,
      ayuda: metodo ? undefined : 'Usá punto para decimales.' }]}
      valor={valor} cambiar={cambiar} ocupado={accion.ocupado}
      guardar={() => accion.ejecutar(() => api.put('/sprint4/admin/parametros/' + encodeURIComponent(p.clave), { version: p.version, valor: valor.valor }))} />
  </Tarjeta>;
}
