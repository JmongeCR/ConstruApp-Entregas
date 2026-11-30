import { useParams, Link } from 'react-router-dom';
import { Box, Typography, Stack, Alert } from '@mui/material';
import { EstadoCarga, Tarjeta } from './comunes';
import { useDatos } from './recursos';
export default function InformacionPublica() {
  const { slug } = useParams();
  const recurso = useDatos(slug ? '/sprint4/contenido/' + slug : '/sprint4/contenido');
  return <Box sx={{ maxWidth: 900, mx: 'auto', p: { xs: 2, sm: 4 } }}>
    <Stack direction="row" spacing={2} sx={{ mb: 3 }}><Link to="/">ConstruApp</Link><Link to="/informacion">Información y ayuda</Link></Stack>
    <EstadoCarga recurso={recurso} />
    {recurso.data && (slug ? <Tarjeta titulo={recurso.data.titulo}>
      <Typography sx={{ whiteSpace: 'pre-wrap' }}>{recurso.data.texto}</Typography>
    </Tarjeta> : <>
      <Typography variant="h4" sx={{ mb: 3 }}>Información y ayuda</Typography>
      {recurso.data.length === 0 && <Alert severity="info">No hay secciones publicadas.</Alert>}
      {recurso.data.map(c => <Tarjeta key={c.id}><Link to={'/informacion/' + c.slug}>{c.titulo}</Link></Tarjeta>)}
    </>)}
  </Box>;
}
