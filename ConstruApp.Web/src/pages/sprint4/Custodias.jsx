import { useState } from 'react';
import { Alert, Button, Typography } from '@mui/material';
import { useAuth } from '../../context/AuthContext';
import { Tarjeta, Formulario, EstadoCarga } from './comunes';
import { api, useDatos, useAccion } from './recursos';
export default function Custodias() {
  const { usuario } = useAuth();
  const recurso = useDatos('/sprint4/custodias'); const disponibilidad = useDatos('/sprint4/custodias/disponibilidad');
  const proyectos = useDatos('/sprint4/proyectos');
  const [valor, cambiar] = useState({ proyectoId: '', referencia: '' });
  const accion = useAccion(recurso.recargar);
  return <>
    <EstadoCarga recurso={disponibilidad} />
    {disponibilidad.data && !disponibilidad.data.disponible &&
      <Alert severity="warning" sx={{ mb: 2 }}>La custodia de dinero real todavía no está habilitada. Se requiere confirmar el servicio y las cuentas con ONVO. No se han retenido ni liberado fondos mediante este módulo.</Alert>}
    {accion.aviso && <Alert severity={accion.aviso.severity}>{accion.aviso.texto}</Alert>}
    {usuario.rol === 'Cliente' && disponibilidad.data?.disponible && <Tarjeta titulo="Verificar pago en custodia">
      <Formulario campos={[{ key: 'proyectoId', label: 'Proyecto', opciones: proyectos.data?.map(p => ({ value: p.id, label: p.titulo })) || [] },
        { key: 'referencia', label: 'Referencia del pago', max: 200 }]} valor={valor} cambiar={cambiar} ocupado={accion.ocupado}
        guardar={() => accion.ejecutar(() => api.post('/sprint4/custodias', { ...valor, proyectoId: Number(valor.proyectoId) }))} />
    </Tarjeta>}
    <EstadoCarga recurso={recurso} />
    {recurso.data?.length === 0 && <Alert severity="info">No hay fondos en custodia verificados para tu cuenta.</Alert>}
    {recurso.data?.map(c => <Tarjeta key={c.id} titulo={'Proyecto #' + c.proyectoId}>
      <Typography>{c.moneda} {c.monto.toLocaleString('es-CR', { minimumFractionDigits: 2 })} · {c.estado}</Typography>
      <Typography variant="body2">Referencia: {c.referencia}</Typography>
      {c.liberadoUtc && <Typography>Confirmación de liberación: {new Date(c.liberadoUtc).toLocaleString('es-CR')}</Typography>}
      {usuario.rol === 'Cliente' && c.estado === 'Retenido' && disponibilidad.data?.disponible &&
        <Button disabled={accion.ocupado} onClick={() => accion.ejecutar(() => api.post('/sprint4/custodias/' + c.id + '/liberar', { version: c.version }))}>Solicitar liberación del pago aprobado</Button>}
    </Tarjeta>)}
  </>;
}
