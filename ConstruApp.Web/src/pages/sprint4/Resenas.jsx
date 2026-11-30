import { useState } from 'react';
import { Typography, Button, Stack, Alert } from '@mui/material';
import { Tarjeta, Formulario, EstadoCarga } from './comunes';
import { api, useDatos, useAccion } from './recursos';
export default function Resenas() {
  const recurso = useDatos('/calificaciones'); const proyectos = useDatos('/sprint4/proyectos');
  const [valor, cambiar] = useState({ proyectoId: '', puntuacion: 5, comentario: '' });
  const [edicion, editar] = useState(null);
  const [respuesta, setRespuesta] = useState({ respuesta: '' });
  const accion = useAccion(recurso.recargar);
  const campos = [{ key: 'puntuacion', label: 'Estrellas (1 a 5)', tipo: 'numero', min: 1, maximo: 5 },
    { key: 'comentario', label: 'Comentario', tipo: 'texto', max: 1000 }];
  return <>
    <Tarjeta titulo={edicion?.tipo === 'editar' ? 'Editar calificación' : 'Calificar proyecto cerrado'}>
      <Alert severity="info">Las calificaciones de clientes son internas y solo están disponibles para proveedores. Podés editar tu calificación durante siete días.</Alert>
      {accion.aviso && <Alert severity={accion.aviso.severity}>{accion.aviso.texto}</Alert>}
      <Formulario valor={valor} cambiar={cambiar} ocupado={accion.ocupado}
        cancelar={edicion?.tipo === 'editar' ? () => { editar(null); cambiar({ proyectoId: '', puntuacion: 5, comentario: '' }); } : undefined}
        campos={[...(edicion?.tipo === 'editar' ? [] : [{ key: 'proyectoId', label: 'Proyecto',
          opciones: proyectos.data?.filter(p => p.aprobadoUtc).map(p => ({ value: p.id, label: p.titulo })) || [] }]), ...campos]}
        guardar={async () => {
          const ok = await accion.ejecutar(() => edicion?.tipo === 'editar'
            ? api.put('/calificaciones/' + edicion.id, { version: edicion.version, puntuacion: valor.puntuacion, comentario: valor.comentario })
            : api.post('/calificaciones', { ...valor, proyectoId: Number(valor.proyectoId) }));
          if (ok) { editar(null); cambiar({ proyectoId: '', puntuacion: 5, comentario: '' }); }
        }} />
    </Tarjeta>
    <EstadoCarga recurso={recurso} />
    {recurso.data?.length === 0 && <Alert severity="info">Todavía no hay calificaciones disponibles.</Alert>}
    {recurso.data?.map(r => <Tarjeta key={r.id} titulo={r.puntuacion + ' ★ · Proyecto #' + r.proyectoId}>
      <Typography>{r.comentario}</Typography>
      <Typography variant="caption">{new Date(r.fecha).toLocaleDateString('es-CR')}{r.esEvaluacionCliente ? ' · Evaluación interna del cliente' : ' · Reseña del proveedor'}</Typography>
      {r.respuestaComentario && <Alert severity="info" sx={{ mt: 1 }}>Respuesta del proveedor: {r.respuestaComentario}</Alert>}
      <Stack direction="row">{r.puedeEditar && <Button onClick={() => { editar({ ...r, tipo: 'editar' }); cambiar({ puntuacion: r.puntuacion, comentario: r.comentario }); }}>Editar</Button>}
        {r.puedeResponder && <Button onClick={() => { editar({ ...r, tipo: 'responder' }); setRespuesta({ respuesta: '' }); }}>Responder</Button>}</Stack>
      {edicion?.id === r.id && edicion.tipo === 'responder' && <Formulario campos={[{ key: 'respuesta', label: 'Respuesta pública', tipo: 'texto', max: 1000 }]}
        valor={respuesta} cambiar={setRespuesta} ocupado={accion.ocupado} cancelar={() => editar(null)} guardar={async () => {
          if (await accion.ejecutar(() => api.post('/calificaciones/' + r.id + '/respuesta', { version: r.version, ...respuesta }))) editar(null);
        }} />}
    </Tarjeta>)}
  </>;
}
