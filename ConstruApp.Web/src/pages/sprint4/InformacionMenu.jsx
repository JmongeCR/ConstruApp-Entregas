import { useEffect } from 'react';
import { Link } from 'react-router-dom';
import { Box } from '@mui/material';
import { useDatos } from './recursos';
export function InformacionMenu() {
  const recurso = useDatos('/sprint4/contenido');
  useEffect(() => {
    window.addEventListener('construapp:contenido-publico', recurso.recargar);
    return () => window.removeEventListener('construapp:contenido-publico', recurso.recargar);
  }, [recurso.recargar]);
  return <Box component="nav" aria-label="Información pública" sx={{ p: 2, display: 'flex', gap: 2, justifyContent: 'center', flexWrap: 'wrap' }}>
    <Link to="/informacion">Información y ayuda</Link>
    {recurso.data?.map(c => <Link key={c.id} to={'/informacion/' + c.slug}>{c.titulo}</Link>)}
  </Box>;
}
