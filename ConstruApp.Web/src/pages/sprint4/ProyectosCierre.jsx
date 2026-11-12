import { useState } from 'react';
import { Button, Stack, Typography, Chip, Alert, MenuItem, TextField } from '@mui/material';
import { useAuth } from '../../context/AuthContext';
import { Tarjeta, Formulario, EstadoCarga } from './comunes';
import { api, useDatos, useAccion } from './recursos';
const vacio = { comentario: '', revisado: false };
export default function ProyectosCierre() {
  const proyectos = useDatos('/sprint4/proyectos');
  const categorias = useDatos('/sprint4/categorias');
  const { usuario } = useAuth();
  const [elegido, elegir] = useState(null);
  const [valor, cambiar] = useState(vacio);
  const [categoria, setCategoria] = useState('');
  const accion = useAccion(proyectos.recargar);
  const operar = async (p, accionNombre, datos = {}) => {
    if (await accion.ejecutar(() => api.post('/sprint4/proyectos/' + p.id + '/' + accionNombre,
      { version: p.version, ...datos }))) { elegir(null); cambiar(vacio); }
  };
  const descargar = async p => {
    await accion.ejecutar(async () => {
      const r = await api.get('/sprint4/proyectos/' + p.id + '/carta', { responseType: 'blob' });
      const url = URL.createObjectURL(r.data);
      const a = document.createElement('a'); a.href = url; a.download = 'Carta-aceptacion-' + p.id + '.pdf'; a.click();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
      return { data: { message: 'Carta descargada.' } };
    });
  };
  return <>
    <Typography variant="body2" sx={{ mb: 2 }}>El constructor entrega la obra terminada; el cliente la revisa para aprobarla o pedir correcciones. La carta requiere aprobación.</Typography>
    {accion.aviso && <Alert severity={accion.aviso.severity}>{accion.aviso.texto}</Alert>}<EstadoCarga recurso={proyectos} />
    {proyectos.data?.length === 0 && <Alert severity="info">Todavía no tenés proyectos disponibles.</Alert>}
    {proyectos.data?.map(p => <Tarjeta key={p.id} titulo={p.titulo}>
      <Chip label={p.estado} sx={{ mb: 2 }} />
      <Stack direction="row" spacing={1} useFlexGap flexWrap="wrap">
        <Button href={'/obra/' + p.id}>Ver obra y avances</Button>
        <Button onClick={() => elegir({ ...p, accion: 'historial' })}>Historial de entrega</Button>
        {usuario.rol === 'Constructor' && p.estado === 'EnCurso' &&
          <Button variant="contained" disabled={accion.ocupado} onClick={() => operar(p, 'entregar')}>Entregar para revisión</Button>}
        {usuario.id === p.clienteId && p.estado === 'Entregado' && <>
          <Button onClick={() => { elegir({ ...p, accion: 'aprobar' }); cambiar(vacio); }}>Aprobar trabajo</Button>
          <Button color="warning" onClick={() => { elegir({ ...p, accion: 'rechazar' }); cambiar(vacio); }}>Solicitar correcciones</Button>
        </>}
        {p.aprobadoUtc && <><Button disabled={accion.ocupado} onClick={() => operar(p, 'carta')}>Generar carta</Button>
          <Button disabled={accion.ocupado} onClick={() => descargar(p)}>Descargar carta PDF</Button></>}
      </Stack>
      {p.estado === 'Borrador' && usuario.id === p.clienteId && <>
        <TextField select fullWidth label="Categoría de obra" value={categoria} sx={{ mt: 2 }} onChange={e => setCategoria(e.target.value)}>
          {categorias.data?.map(c => <MenuItem key={c.id} value={c.id}>{c.nombre}</MenuItem>)}
        </TextField>
        <Button disabled={!categoria || accion.ocupado} onClick={() => accion.ejecutar(() => api.put('/sprint4/proyectos/' + p.id + '/categoria',
          { version: p.version, categoriaId: Number(categoria) }))}>Asignar categoría</Button>
      </>}
      {elegido?.id === p.id && elegido.accion !== 'historial' && <Formulario valor={valor} cambiar={cambiar}
        ocupado={accion.ocupado} cancelar={() => elegir(null)} boton={elegido.accion === 'aprobar' ? 'Confirmar aprobación' : 'Registrar observaciones'}
        campos={[{ key: 'comentario', label: elegido.accion === 'aprobar' ? 'Observaciones (opcional)' : 'Motivos de rechazo',
          requerido: elegido.accion !== 'aprobar', tipo: 'texto', max: 3000 },
          ...(elegido.accion === 'aprobar' ? [{ key: 'revisado', label: 'Revisé el trabajo y confirmo su aceptación', tipo: 'boolean' }] : [])]}
        guardar={() => operar(p, elegido.accion, valor)} />}
      {elegido?.id === p.id && elegido.accion === 'historial' && <HistorialProyecto id={p.id} />}
    </Tarjeta>)}
  </>;
}
function HistorialProyecto({ id }) {
  const recurso = useDatos('/sprint4/proyectos/' + id + '/historial');
  return <><EstadoCarga recurso={recurso} />{recurso.data?.map(h =>
    <Typography key={h.id} variant="body2" sx={{ mt: 1 }}>{new Date(h.fechaUtc).toLocaleString('es-CR')} · {h.accion} {h.comentario}</Typography>)}
    {recurso.data?.length === 0 && <Typography variant="body2">Sin entregas registradas.</Typography>}</>;
}
