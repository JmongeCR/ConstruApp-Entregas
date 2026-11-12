import { createContext, useContext, useState, useEffect, useCallback, useRef } from 'react';
import { notificacionesApi } from '../api/endpoints';
import { useAuth } from './AuthContext';

const NotificacionesContext = createContext(null);
export function NotificacionesProvider({ children }) {
  const { usuario } = useAuth();
  const [notificaciones, setNotificaciones] = useState([]);
  const [noLeidas, setNoLeidas] = useState(0);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState('');
  const generacion = useRef(0);
  const invalidar = useCallback(() => { generacion.current += 1; }, []);
  const cargarNotificaciones = useCallback(async () => {
    if (!usuario) return;
    const token = localStorage.getItem('token');
    const solicitud = ++generacion.current;
    const vigente = () => solicitud === generacion.current && localStorage.getItem('token') === token;
    setCargando(true);
    try {
      const [lista, contador] = await Promise.all([notificacionesApi.getMias(1, 100), notificacionesApi.contador()]);
      if (!vigente()) return;
      setNotificaciones(lista.data); setNoLeidas(contador.data.noLeidas); setError('');
    } catch {
      if (vigente()) setError('No se pudieron consultar las notificaciones. Intentá actualizar.');
    } finally { if (vigente()) setCargando(false); }
  }, [usuario]);
  useEffect(() => {
    const reset = Promise.resolve().then(() => {
      setNotificaciones([]); setNoLeidas(0); setError('');
      if (usuario) return cargarNotificaciones();
    });
    void reset;
    const intervalo = usuario ? window.setInterval(cargarNotificaciones, 30000) : null;
    return () => { invalidar(); if (intervalo) window.clearInterval(intervalo); };
  }, [usuario, cargarNotificaciones, invalidar]);
  const ejecutar = useCallback(async (accion) => {
    const token = localStorage.getItem('token');
    ++generacion.current;
    try {
      await accion();
      if (localStorage.getItem('token') === token) await cargarNotificaciones();
    } catch {
      if (localStorage.getItem('token') === token) setError('No se pudo guardar el cambio. Intentá de nuevo.');
    }
  }, [cargarNotificaciones]);
  return <NotificacionesContext.Provider value={{ notificaciones, noLeidas, cargando, error,
    cargarNotificaciones, marcarLeida: id => ejecutar(() => notificacionesApi.marcarLeida(id)),
    marcarTodas: () => ejecutar(notificacionesApi.marcarTodas),
    eliminar: id => ejecutar(() => notificacionesApi.eliminar(id)),
    limpiarLeidas: () => ejecutar(notificacionesApi.limpiarLeidas),
  }}>{children}</NotificacionesContext.Provider>;
}
export const useNotificaciones = () => useContext(NotificacionesContext);
