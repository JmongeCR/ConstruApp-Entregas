import { useState } from 'react';
import { Typography, Button, Alert, Chip } from '@mui/material';
import { useAuth } from '../../context/AuthContext';
import { Tarjeta, Formulario, EstadoCarga, Historial } from './comunes';
import { api, useDatos, useAccion } from './recursos';
export default function Reclamos() {
  const { usuario } = useAuth(); const admin = usuario.rol === 'Admin';
  const recurso = useDatos('/sprint4/reclamos'); const proyectos = useDatos('/sprint4/proyectos');
  const [nuevo, setNuevo] = useState(null); const [elegido, elegir] = useState(null);
  const [resolucion, cambiarResolucion] = useState({ resolucion: '', accionTomada: '', revisionEvidencias: '' });
  const accion = useAccion(recurso.recargar);
  return <>
    {accion.aviso && <Alert severity={accion.aviso.severity}>{accion.aviso.texto}</Alert>}
    {!admin && <Button variant="contained" onClick={() => setNuevo({ proyectoId: '', tipo: '', descripcion: '', evidencia: '' })}>Presentar reclamo</Button>}
    {nuevo && <Tarjeta titulo="Nuevo reclamo"><Formulario valor={nuevo} cambiar={setNuevo} ocupado={accion.ocupado} cancelar={() => setNuevo(null)}
      campos={[{ key: 'proyectoId', label: 'Proyecto', opciones: proyectos.data?.filter(p => ['EnCurso', 'Entregado', 'Completado'].includes(p.estado))
        .map(p => ({ value: p.id, label: p.titulo })) || [] }, { key: 'tipo', label: 'Tipo', max: 100 },
        { key: 'descripcion', label: 'Descripción', tipo: 'texto', max: 3000 },
        { key: 'evidencia', label: 'Evidencias y referencias a documentos', tipo: 'texto', max: 5000 }]}
      guardar={async () => { if (await accion.ejecutar(() => api.post('/sprint4/reclamos', { ...nuevo, proyectoId: Number(nuevo.proyectoId) }))) setNuevo(null); }} /></Tarjeta>}
    <EstadoCarga recurso={recurso} />
    {recurso.data?.length === 0 && <Alert severity="info">No hay reclamos registrados.</Alert>}
    {recurso.data?.map(r => <Tarjeta key={r.id} titulo={'Reclamo #' + r.id + ' · ' + r.tipo}>
      <Chip color={r.estado === 'Escalado' ? 'error' : 'default'} label={r.estado === 'Escalado' ? 'Escalado · prioridad alta' : r.estado} />
      <Typography sx={{ my: 1 }}>Proyecto #{r.proyectoId} · Partes #{r.autorId} y #{r.contraparteId}</Typography>
      <Typography variant="body2">Registrado: {new Date(r.creadoUtc).toLocaleString('es-CR')} · Plazo: {new Date(r.venceUtc).toLocaleString('es-CR')}</Typography>
      <Typography sx={{ my: 1, whiteSpace: 'pre-wrap' }}>{r.descripcion}</Typography>
      <Typography fontWeight={600}>Evidencia presentada</Typography><Typography sx={{ whiteSpace: 'pre-wrap' }}>{r.evidencia}</Typography>
      {r.resolucion && <Alert severity="success" sx={{ mt: 2 }}>{r.resolucion}<br />Acción tomada: {r.accionTomada}</Alert>}
      <Historial json={r.historialJson} />
      {admin && r.estado !== 'Resuelto' && <Button onClick={() => elegir(r.id)}>Registrar resolución</Button>}
      {elegido === r.id && <Formulario valor={resolucion} cambiar={cambiarResolucion} ocupado={accion.ocupado} cancelar={() => elegir(null)}
        campos={[{ key: 'revisionEvidencias', label: 'Resultado de la revisión de evidencias', tipo: 'texto', max: 3000 },
          { key: 'resolucion', label: 'Resolución', tipo: 'texto', max: 3000 }, { key: 'accionTomada', label: 'Acción tomada', tipo: 'texto', max: 3000 }]}
        guardar={async () => { if (await accion.ejecutar(() => api.post('/sprint4/admin/reclamos/' + r.id + '/resolver',
          { version: r.version, ...resolucion }))) elegir(null); }} />}
    </Tarjeta>)}
  </>;
}
