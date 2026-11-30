import { useState } from 'react';
import { Alert, Box, Button, Chip, Typography, FormControlLabel, Checkbox } from '@mui/material';
import { useAuth } from '../../context/AuthContext';
import { Tarjeta, Formulario, EstadoCarga, Historial } from './comunes';
import { api, useDatos, useAccion } from './recursos';
export default function Portafolios() {
  const { usuario } = useAuth(); const admin = usuario.rol === 'Admin';
  const recurso = useDatos('/sprint4/portafolios');
  const [edicion, editar] = useState(null); const [revision, revisar] = useState(null);
  const [motivo, cambiarMotivo] = useState({ motivo: '' }); const accion = useAccion(recurso.recargar);
  return <>
    {!admin && usuario.rol === 'Constructor' && <Especialidades />}
    {accion.aviso && <Alert severity={accion.aviso.severity}>{accion.aviso.texto}</Alert>}
    {!admin && usuario.rol === 'Constructor' && <Button variant="contained" onClick={() => editar({ titulo: '', descripcion: '', imagenUrl: '', version: '00000000-0000-0000-0000-000000000000' })}>Enviar evidencia de trabajo</Button>}
    {edicion && <Tarjeta titulo={edicion.id ? 'Corregir y reenviar evidencia' : 'Nueva evidencia'}>
      <Formulario campos={[{ key: 'titulo', label: 'Título', max: 200 }, { key: 'descripcion', label: 'Descripción del trabajo', tipo: 'texto', max: 1000 },
        { key: 'imagenUrl', label: 'Dirección HTTPS de la fotografía', max: 500 }]} valor={edicion} cambiar={editar}
        ocupado={accion.ocupado} cancelar={() => editar(null)} guardar={async () => {
          if (await accion.ejecutar(() => edicion.id ? api.put('/sprint4/portafolios/' + edicion.id, edicion) : api.post('/sprint4/portafolios', edicion))) editar(null);
        }} />
    </Tarjeta>}
    <EstadoCarga recurso={recurso} />
    {recurso.data?.length === 0 && <Alert severity="info">No hay evidencias de portafolio.</Alert>}
    {recurso.data?.map(r => <Tarjeta key={r.id} titulo={r.titulo}>
      <Chip label={r.estadoRevision === 'Aprobado' ? 'Verificado y publicado' : r.estadoRevision} sx={{ mb: 1 }} />
      <Typography>{r.descripcion}</Typography>
      <Box component="img" src={r.imagenUrl} alt={r.titulo} loading="lazy" referrerPolicy="no-referrer" sx={{ display: 'block', my: 2, maxWidth: '100%', maxHeight: 240, objectFit: 'contain' }} />
      {r.motivoRevision && <Alert severity="warning">{r.motivoRevision}</Alert>}
      <Historial json={r.historialJson} />
      {!admin && <Button onClick={() => editar(r)}>Editar y reenviar</Button>}
      {admin && r.estadoRevision === 'Pendiente' && <>
        <Button disabled={accion.ocupado} onClick={() => accion.ejecutar(() => api.post('/sprint4/admin/portafolios/' + r.id + '/revisar', { version: r.version, aprobar: true }))}>Verificar y publicar</Button>
        <Button color="warning" onClick={() => { revisar(r.id); cambiarMotivo({ motivo: '' }); }}>Rechazar con motivo</Button>
      </>}
      {revision === r.id && <Formulario campos={[{ key: 'motivo', label: 'Motivo del rechazo', tipo: 'texto', max: 1000 }]}
        valor={motivo} cambiar={cambiarMotivo} ocupado={accion.ocupado} cancelar={() => revisar(null)} guardar={async () => {
          if (await accion.ejecutar(() => api.post('/sprint4/admin/portafolios/' + r.id + '/revisar', { version: r.version, aprobar: false, ...motivo }))) revisar(null);
        }} />}
    </Tarjeta>)}
  </>;
}

function Especialidades() {
  const catalogo = useDatos('/sprint4/categorias');
  const seleccion = useDatos('/sprint4/especialidades');
  return <><EstadoCarga recurso={catalogo} /><EstadoCarga recurso={seleccion} />
    {catalogo.data && seleccion.data && <SeleccionEspecialidades key={seleccion.data.join(',')} catalogo={catalogo.data} originales={seleccion.data} recargar={seleccion.recargar} />}</>;
}
function SeleccionEspecialidades({ catalogo, originales, recargar }) {
  const [elegidas, elegir] = useState(originales);
  const accion = useAccion(recargar);
  return <Tarjeta titulo="Categorías de especialidad">
    {accion.aviso && <Alert severity={accion.aviso.severity}>{accion.aviso.texto}</Alert>}
    {catalogo.map(c => <FormControlLabel key={c.id} label={c.nombre} control={<Checkbox checked={elegidas.includes(c.id)} disabled={accion.ocupado}
      onChange={e => elegir(e.target.checked ? [...elegidas, c.id] : elegidas.filter(id => id !== c.id))} />} />)}
    <Box><Button disabled={accion.ocupado} onClick={() => accion.ejecutar(() => api.put('/sprint4/especialidades', elegidas))}>Guardar especialidades</Button></Box>
  </Tarjeta>;
}
