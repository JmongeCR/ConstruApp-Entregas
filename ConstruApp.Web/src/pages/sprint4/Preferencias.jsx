import { useState } from 'react';
import { Alert } from '@mui/material';
import { Tarjeta, Formulario, EstadoCarga } from './comunes';
import { api, useDatos, useAccion } from './recursos';

const etiquetas = { proyectos: 'Proyectos y entregas', propuestas: 'Propuestas', chat: 'Mensajes',
  facturacion: 'Facturación y pagos', avances: 'Avances de obra', ordenesCambio: 'Órdenes de cambio',
  cronograma: 'Cronograma', documentos: 'Documentos', sistema: 'Reclamos, portafolios y otros avisos' };
export default function Preferencias() {
  const recurso = useDatos('/sprint4/preferencias');
  return <><EstadoCarga recurso={recurso} />{recurso.data && <Edicion key={recurso.data.version} original={recurso.data} recargar={recurso.recargar} />}</>;
}
function Edicion({ original, recargar }) {
  const [valor, cambiar] = useState({ ...original.notificaciones, ocultarDatosPersonales: original.ocultarDatosPersonales });
  const accion = useAccion(recargar);
  return <Tarjeta titulo="Privacidad y notificaciones">
    <Alert severity="info">Al ocultar tus datos, tus contactos e identificación dejan de mostrarse a otros usuarios y visitantes. Vos y administración pueden seguir consultándolos.</Alert>
    {accion.aviso && <Alert severity={accion.aviso.severity}>{accion.aviso.texto}</Alert>}
    <Formulario campos={[{ key: 'ocultarDatosPersonales', label: 'Ocultar mis datos personales', tipo: 'boolean' },
      ...Object.entries(etiquetas).map(([key, label]) => ({ key, label, tipo: 'boolean' }))]}
      valor={valor} cambiar={cambiar} ocupado={accion.ocupado} guardar={() => {
        const { ocultarDatosPersonales, ...notificaciones } = valor;
        accion.ejecutar(() => api.put('/sprint4/preferencias', { version: original.version, ocultarDatosPersonales, notificaciones }));
      }} />
    <Alert severity="info">Los avisos se actualizan automáticamente cada 30 segundos. Las preferencias se guardan en tu cuenta y se aplican a eventos futuros.</Alert>
  </Tarjeta>;
}
