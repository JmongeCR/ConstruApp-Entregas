import { useState } from 'react';
import { Box, Typography, Tabs, Tab } from '@mui/material';
import { useAuth } from '../../context/AuthContext';
import ProyectosCierre from './ProyectosCierre';
import Preferencias from './Preferencias';
import Resenas from './Resenas';
import Reclamos from './Reclamos';
import Portafolios from './Portafolios';
import Administracion from './Administracion';
import Custodias from './Custodias';
export default function Operaciones() {
  const { usuario } = useAuth();
  const [tab, setTab] = useState('proyectos');
  const tabs = [{ id: 'proyectos', nombre: 'Entregas y aceptación' }, { id: 'resenas', nombre: 'Calificaciones' },
    { id: 'reclamos', nombre: 'Reclamos' }, { id: 'custodias', nombre: 'Custodia de pagos' },
    { id: 'preferencias', nombre: 'Privacidad y avisos' }];
  if (['Constructor', 'Admin'].includes(usuario.rol)) tabs.push({ id: 'portafolios', nombre: 'Portafolios' });
  if (usuario.rol === 'Admin') tabs.push({ id: 'administracion', nombre: 'Administración' });
  return <Box>
    <Typography variant="h4" fontWeight={700} sx={{ mb: 1 }}>Centro de proyectos</Typography>
    <Typography color="text.secondary" sx={{ mb: 2 }}>Gestioná entregas, revisiones y las operaciones de tu cuenta.</Typography>
    <Tabs value={tab} onChange={(_, v) => setTab(v)} variant="scrollable" scrollButtons="auto" sx={{ mb: 3 }}>
      {tabs.map(t => <Tab key={t.id} value={t.id} label={t.nombre} />)}
    </Tabs>
    {tab === 'proyectos' && <ProyectosCierre />}
    {tab === 'resenas' && <Resenas />}
    {tab === 'reclamos' && <Reclamos />}
    {tab === 'custodias' && <Custodias />}
    {tab === 'preferencias' && <Preferencias />}
    {tab === 'portafolios' && <Portafolios />}
    {tab === 'administracion' && usuario.rol === 'Admin' && <Administracion />}
  </Box>;
}
