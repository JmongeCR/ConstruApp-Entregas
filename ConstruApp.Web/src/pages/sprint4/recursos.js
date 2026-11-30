import { useEffect, useState, useCallback } from 'react';
import api from '../../api/axios';
export { api };
export const mensajeError = e => e.response?.data?.message || 'No fue posible completar la operación. Intentá de nuevo.';
export function useDatos(ruta) {
  const [data, setData] = useState(null);
  const [error, setError] = useState('');
  const [revision, setRevision] = useState(0);
  const recargar = useCallback(() => setRevision(x => x + 1), []);
  useEffect(() => {
    let vigente = true;
    api.get(ruta).then(r => { if (vigente) { setData(r.data); setError(''); } })
      .catch(e => { if (vigente) setError(mensajeError(e)); });
    return () => { vigente = false; };
  }, [ruta, revision]);
  return { data, error, recargar };
}
export function useAccion(recargar) {
  const [ocupado, setOcupado] = useState(false);
  const [aviso, setAviso] = useState(null);
  const ejecutar = async fn => {
    if (ocupado) return false;
    setOcupado(true); setAviso(null);
    try {
      const r = await fn(); setAviso({ severity: 'success', texto: r?.data?.message || 'Cambio guardado.' });
      recargar?.(); return true;
    } catch (e) { setAviso({ severity: 'error', texto: mensajeError(e) }); return false; }
    finally { setOcupado(false); }
  };
  return { ocupado, ejecutar, aviso };
}
