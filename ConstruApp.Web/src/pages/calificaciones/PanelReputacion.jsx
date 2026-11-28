import { useEffect, useState } from 'react';
import {
  Box, Card, CardContent, Typography, Grid, Avatar, Chip,
  CircularProgress, Alert, Rating, LinearProgress, Divider,
} from '@mui/material';
import EmojiEventsIcon  from '@mui/icons-material/EmojiEvents';
import StarIcon         from '@mui/icons-material/Star';
import TrendingUpIcon   from '@mui/icons-material/TrendingUp';
import AssignmentTurnedInIcon from '@mui/icons-material/AssignmentTurnedIn';
import { calificacionesApi } from '../../api/endpoints';

const GOLD  = '#F59E0B';
const DARK  = '#0F172A';
const ACCENT = '#2563EB';

const scoreColor = (n) => {
  if (n >= 4.5) return '#16a34a';
  if (n >= 3.5) return '#d97706';
  return '#dc2626';
};

const fmtMes = (ym) => {
  const [y, m] = ym.split('-');
  return new Date(Number(y), Number(m) - 1).toLocaleDateString('es-CR', { month: 'short', year: '2-digit' });
};

const AVATAR_COLORS = ['#4F46E5','#0EA5E9','#10B981','#2563EB','#7C3AED','#DB2777'];
const avatarBg = (name) => AVATAR_COLORS[(name?.charCodeAt(0) ?? 0) % AVATAR_COLORS.length];

function KpiCard({ label, value, icon, color = ACCENT }) {
  return (
    <Card elevation={0} sx={{ border: '1px solid #E2E8F0', borderRadius: 2 }}>
      <CardContent sx={{ display: 'flex', alignItems: 'center', gap: 2, py: '12px !important' }}>
        <Avatar sx={{ bgcolor: `${color}20`, color, width: 44, height: 44 }}>{icon}</Avatar>
        <Box>
          <Typography variant="h5" fontWeight={700}>{value}</Typography>
          <Typography variant="caption" color="text.secondary">{label}</Typography>
        </Box>
      </CardContent>
    </Card>
  );
}

function DistribucionBar({ distribucion }) {
  const max = Math.max(...distribucion.map(d => d.cantidad), 1);
  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 1 }}>
      {[5, 4, 3, 2, 1].map(p => {
        const item = distribucion.find(d => d.puntuacion === p);
        const cant = item?.cantidad ?? 0;
        return (
          <Box key={p} sx={{ display: 'flex', alignItems: 'center', gap: 1.5 }}>
            <Box sx={{ display: 'flex', alignItems: 'center', gap: 0.5, width: 40, flexShrink: 0 }}>
              <StarIcon sx={{ fontSize: 13, color: GOLD }} />
              <Typography fontSize={12} fontWeight={600}>{p}</Typography>
            </Box>
            <LinearProgress
              variant="determinate"
              value={(cant / max) * 100}
              sx={{
                flex: 1, height: 8, borderRadius: 4,
                bgcolor: '#F1F5F9',
                '& .MuiLinearProgress-bar': { bgcolor: cant > 0 ? GOLD : '#E2E8F0', borderRadius: 4 },
              }}
            />
            <Typography fontSize={12} color="text.secondary" width={24} textAlign="right">{cant}</Typography>
          </Box>
        );
      })}
    </Box>
  );
}

function TrendChart({ tendencia }) {
  if (!tendencia?.length) return null;
  const max = Math.max(...tendencia.map(t => t.promedio), 5);
  const h   = 100;
  return (
    <Box>
      <Typography fontSize={13} fontWeight={700} color="text.secondary" mb={1.5} sx={{ textTransform: 'uppercase', letterSpacing: 0.5 }}>
        Tendencia mensual
      </Typography>
      <Box sx={{ display: 'flex', alignItems: 'flex-end', gap: 0.75, height: h + 32 }}>
        {tendencia.map(t => {
          const barH = Math.round((t.promedio / max) * h);
          return (
            <Box key={t.mes} sx={{ display: 'flex', flexDirection: 'column', alignItems: 'center', flex: 1, minWidth: 32 }}>
              <Typography fontSize={10} fontWeight={700} color={scoreColor(t.promedio)} mb={0.5}>
                {t.promedio.toFixed(1)}
              </Typography>
              <Box
                sx={{
                  width: '100%', borderRadius: '4px 4px 0 0',
                  height: barH,
                  bgcolor: ACCENT,
                  opacity: 0.7 + (t.promedio / 5) * 0.3,
                }}
              />
              <Typography fontSize={9.5} color="text.secondary" mt={0.5} textAlign="center" noWrap>
                {fmtMes(t.mes)}
              </Typography>
            </Box>
          );
        })}
      </Box>
    </Box>
  );
}

export default function PanelReputacion() {
  const [data,    setData]    = useState(null);
  const [loading, setLoading] = useState(true);
  const [error,   setError]   = useState('');

  useEffect(() => {
    calificacionesApi.miPanel()
      .then(r => setData(r.data))
      .catch(() => setError('No se pudo cargar el panel de reputación.'))
      .finally(() => setLoading(false));
  }, []);

  if (loading) return (
    <Box sx={{ display: 'flex', justifyContent: 'center', mt: 8 }}>
      <CircularProgress />
    </Box>
  );

  if (error) return <Alert severity="error" sx={{ m: 3 }}>{error}</Alert>;

  /* ── Estado vacío ── */
  if (!data || data.sinDatos) return (
    <Box sx={{ display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', mt: 10, gap: 2 }}>
      <EmojiEventsIcon sx={{ fontSize: 72, color: '#E2E8F0' }} />
      <Typography variant="h6" fontWeight={700} color="text.secondary">
        Aún no tienes calificaciones
      </Typography>
      <Typography fontSize={14} color="text.secondary" textAlign="center" maxWidth={360}>
        Cuando completes tu primer proyecto y recibas una evaluación, aquí verás tu panel de reputación.
      </Typography>
    </Box>
  );

  return (
    <Box>
      {/* ── Header ── */}
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 2, mb: 3 }}>
        <Box sx={{ bgcolor: ACCENT, borderRadius: 2, p: 1, display: 'flex' }}>
          <EmojiEventsIcon sx={{ color: 'white', fontSize: 22 }} />
        </Box>
        <Box>
          <Typography variant="h5" fontWeight={800} color={DARK}>Panel de reputación</Typography>
          <Typography fontSize={13} color="text.secondary">Tu desempeño en la plataforma</Typography>
        </Box>
        {/* Badge promedio */}
        <Box sx={{ ml: 'auto', display: 'flex', alignItems: 'center', gap: 1,
          border: '1px solid #E2E8F0', borderRadius: 2.5, px: 2.5, py: 1 }}>
          <StarIcon sx={{ color: GOLD, fontSize: 24 }} />
          <Box>
            <Typography fontSize={22} fontWeight={800} color={DARK} lineHeight={1}>
              {data.promedio}
            </Typography>
            <Typography fontSize={11} color="text.secondary">{data.totalEvaluaciones} reseñas</Typography>
          </Box>
        </Box>
      </Box>

      {/* ── KPIs ── */}
      <Grid container spacing={2} mb={3}>
        <Grid size={{ xs: 6, sm: 3 }}>
          <KpiCard label="Promedio general" value={data.promedio} icon={<StarIcon />} color={GOLD} />
        </Grid>
        <Grid size={{ xs: 6, sm: 3 }}>
          <KpiCard label="Evaluaciones" value={data.totalEvaluaciones} icon={<EmojiEventsIcon />} />
        </Grid>
        <Grid size={{ xs: 6, sm: 3 }}>
          <KpiCard label="Proyectos completados" value={data.proyectosCompletados} icon={<AssignmentTurnedInIcon />} color="#16a34a" />
        </Grid>
        <Grid size={{ xs: 6, sm: 3 }}>
          <KpiCard label="Proyectos evaluados" value={data.proyectosCalificados} icon={<TrendingUpIcon />} color="#9333ea" />
        </Grid>
      </Grid>

      <Grid container spacing={3} mb={3}>
        {/* ── Distribución ── */}
        <Grid size={{ xs: 12, md: 5 }}>
          <Card elevation={0} sx={{ border: '1px solid #E2E8F0', borderRadius: 2, p: 2.5, height: '100%' }}>
            <Typography fontSize={13} fontWeight={700} color="text.secondary" mb={2}
              sx={{ textTransform: 'uppercase', letterSpacing: 0.5 }}>
              Distribución de puntuaciones
            </Typography>
            <Box sx={{ display: 'flex', alignItems: 'center', gap: 2, mb: 2.5 }}>
              <Typography fontSize={42} fontWeight={900} color={scoreColor(data.promedio)} lineHeight={1}>
                {data.promedio}
              </Typography>
              <Box>
                <Rating value={data.promedio} max={5} precision={0.1} readOnly
                  sx={{ '& .MuiRating-iconFilled': { color: GOLD } }} />
                <Typography fontSize={12} color="text.secondary">{data.totalEvaluaciones} evaluaciones</Typography>
              </Box>
            </Box>
            <DistribucionBar distribucion={data.distribucion ?? []} />
          </Card>
        </Grid>

        {/* ── Tendencia ── */}
        <Grid size={{ xs: 12, md: 7 }}>
          <Card elevation={0} sx={{ border: '1px solid #E2E8F0', borderRadius: 2, p: 2.5, height: '100%' }}>
            <TrendChart tendencia={data.tendenciaMensual} />
          </Card>
        </Grid>
      </Grid>

      {/* ── Últimas reseñas ── */}
      {data.resenas?.length > 0 && (
        <Card elevation={0} sx={{ border: '1px solid #E2E8F0', borderRadius: 2, p: 2.5 }}>
          <Typography fontSize={13} fontWeight={700} color="text.secondary" mb={2}
            sx={{ textTransform: 'uppercase', letterSpacing: 0.5 }}>
            Últimas reseñas
          </Typography>
          <Box sx={{ display: 'flex', flexDirection: 'column', gap: 1.5 }}>
            {data.resenas.map((r, i) => (
              <Box key={r.id}>
                {i > 0 && <Divider sx={{ mb: 1.5 }} />}
                <Box sx={{ display: 'flex', gap: 1.5 }}>
                  <Avatar sx={{ bgcolor: avatarBg(r.nombreEvaluador), width: 36, height: 36, fontSize: 13, fontWeight: 700, flexShrink: 0 }}>
                    {(r.nombreEvaluador || 'C')[0].toUpperCase()}
                  </Avatar>
                  <Box sx={{ flex: 1, minWidth: 0 }}>
                    <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 0.5 }}>
                      <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
                        <Typography fontSize={13} fontWeight={700}>{r.nombreEvaluador}</Typography>
                        <Chip label={r.tituloProyecto} size="small" sx={{ fontSize: 11 }} />
                      </Box>
                      <Box sx={{ display: 'flex', alignItems: 'center', gap: 0.5 }}>
                        <Rating value={r.puntuacion} max={5} size="small" readOnly
                          sx={{ '& .MuiRating-iconFilled': { color: GOLD } }} />
                        <Typography fontSize={11} color="text.secondary">
                          {r.fecha ? new Date(r.fecha).toLocaleDateString('es-CR', { day: 'numeric', month: 'short', year: 'numeric' }) : ''}
                        </Typography>
                      </Box>
                    </Box>
                    {r.comentario && (
                      <Typography fontSize={13} color="text.secondary" mt={0.5} sx={{ lineHeight: 1.5 }}>
                        {r.comentario}
                      </Typography>
                    )}
                  </Box>
                </Box>
              </Box>
            ))}
          </Box>
        </Card>
      )}
    </Box>
  );
}
