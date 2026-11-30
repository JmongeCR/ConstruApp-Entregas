import { useState, useEffect, useCallback } from 'react';
import {
  Box, Typography, Card, CardContent, Grid, Avatar, Button, Dialog,
  DialogTitle, DialogContent, DialogActions, TextField, Table, TableBody,
  TableCell, TableContainer, TableHead, TableRow, Paper, Chip,
  CircularProgress, Alert, Snackbar, MenuItem,
} from '@mui/material';
import AccountBalanceWalletIcon from '@mui/icons-material/AccountBalanceWallet';
import SendIcon                 from '@mui/icons-material/Send';
import HistoryIcon              from '@mui/icons-material/History';
import CheckCircleIcon          from '@mui/icons-material/CheckCircle';
import HourglassEmptyIcon       from '@mui/icons-material/HourglassEmpty';
import { retirosApi }           from '../../api/endpoints';
import { useAuth }              from '../../context/AuthContext';

const ACCENT = '#2563EB';
const fmtCRC = (n) => n == null ? '—' : `₡${Number(n).toLocaleString('es-CR', { minimumFractionDigits: 2 })}`;
const fmtDate = (d) => d ? new Date(d).toLocaleDateString('es-CR', { day: 'numeric', month: 'short', year: 'numeric' }) : '—';

const estadoChip = (estado) => {
  const map = {
    Pendiente: { color: 'warning', label: 'Pendiente' },
    Procesada: { color: 'success', label: 'Procesada' },
    Rechazada: { color: 'error',   label: 'Rechazada' },
  };
  const cfg = map[estado] ?? { color: 'default', label: estado };
  return <Chip label={cfg.label} color={cfg.color} size="small" />;
};

function KpiCard({ label, value, icon, color = ACCENT }) {
  return (
    <Card elevation={0} sx={{ border: '1px solid #E2E8F0', borderRadius: 2 }}>
      <CardContent sx={{ display: 'flex', alignItems: 'center', gap: 2, py: '12px !important' }}>
        <Avatar sx={{ bgcolor: `${color}20`, color, width: 44, height: 44 }}>{icon}</Avatar>
        <Box>
          <Typography variant="h6" fontWeight={700} fontSize={18}>{value}</Typography>
          <Typography variant="caption" color="text.secondary">{label}</Typography>
        </Box>
      </CardContent>
    </Card>
  );
}

export default function BalanceRetiros() {
  const { usuario } = useAuth();
  const esAdmin = usuario?.rol === 'Admin';
  const [toast, setToast] = useState({ open: false, msg: '', severity: 'success' });
  const notify = (msg, severity = 'success') => setToast({ open: true, msg, severity });
  const [balance,   setBalance]   = useState(null);
  const [historial, setHistorial] = useState([]);
  const [loading,   setLoading]   = useState(true);
  const [modalOpen, setModalOpen] = useState(false);
  const [sending,   setSending]   = useState(false);
  const [estadoFiltro, setEstadoFiltro] = useState('Pendiente');
  const [retiroAdmin, setRetiroAdmin] = useState(null);
  const [decision, setDecision] = useState({ estado: 'Procesada', comprobante: '', notas: '' });
  const [form, setForm] = useState({ monto: '', cuentaBancaria: '', nombreBanco: '', notas: '' });

  const cargar = useCallback(async () => {
    setLoading(true);
    try {
      if (esAdmin) {
        const response = await retirosApi.adminGetAll(estadoFiltro || undefined);
        setHistorial(response.data);
        return;
      }
      const [rb, rh] = await Promise.all([retirosApi.balance(), retirosApi.getHistorial()]);
      setBalance(rb.data);
      setHistorial(rh.data);
    } catch { /* ignore */ }
    finally { setLoading(false); }
  }, [esAdmin, estadoFiltro]);

  useEffect(() => {
    const cargaProgramada = window.setTimeout(cargar, 0);
    return () => window.clearTimeout(cargaProgramada);
  }, [cargar]);

  const handleSolicitar = async () => {
    const monto = parseFloat(form.monto);
    if (!monto || monto <= 0) return notify('Ingrese un monto válido.', 'error');
    if (!form.cuentaBancaria.trim()) return notify('Ingrese la cuenta bancaria destino.', 'error');

    setSending(true);
    try {
      await retirosApi.solicitar({
        monto:          monto,
        cuentaBancaria: form.cuentaBancaria.trim(),
        nombreBanco:    form.nombreBanco.trim() || undefined,
        notas:          form.notas.trim() || undefined,
      });
      notify('Solicitud de retiro registrada correctamente.', 'success');
      setModalOpen(false);
      setForm({ monto: '', cuentaBancaria: '', nombreBanco: '', notas: '' });
      cargar();
    } catch (err) {
      notify(err.response?.data?.message || 'Error al procesar la solicitud.', 'error');
    } finally { setSending(false); }
  };

  const abrirDecision = (retiro, estado) => {
    setRetiroAdmin(retiro);
    setDecision({ estado, comprobante: '', notas: '' });
  };

  const handleDecision = async () => {
    if (decision.estado === 'Procesada' && !decision.comprobante.trim()) {
      return notify('Ingrese el comprobante de la transferencia.', 'error');
    }
    setSending(true);
    try {
      await retirosApi.cambiarEstado(retiroAdmin.id, {
        estado: decision.estado,
        comprobante: decision.comprobante.trim() || undefined,
        notas: decision.notas.trim() || undefined,
      });
      notify(decision.estado === 'Procesada' ? 'Retiro marcado como procesado.' : 'Retiro rechazado.', 'success');
      setRetiroAdmin(null);
      await cargar();
    } catch (err) {
      notify(err.response?.data?.message || 'No fue posible actualizar el retiro.', 'error');
    } finally { setSending(false); }
  };

  if (loading) return (
    <Box sx={{ display: 'flex', justifyContent: 'center', mt: 8 }}><CircularProgress /></Box>
  );

  return (
    <Box>
      {/* Header */}
      <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', mb: 3, flexWrap: 'wrap', gap: 1 }}>
        <Box sx={{ display: 'flex', alignItems: 'center', gap: 2 }}>
          <Box sx={{ bgcolor: ACCENT, borderRadius: 2, p: 1, display: 'flex' }}>
            <AccountBalanceWalletIcon sx={{ color: 'white', fontSize: 22 }} />
          </Box>
          <Box>
            <Typography variant="h5" fontWeight={800}>{esAdmin ? 'Administración de retiros' : 'Balance y retiros'}</Typography>
            <Typography fontSize={13} color="text.secondary">
              {esAdmin ? 'Revisión y ejecución de solicitudes de transferencia' : 'Fondos recibidos y solicitudes de transferencia'}
            </Typography>
          </Box>
        </Box>
        {!esAdmin && <Button
          variant="contained"
          startIcon={<SendIcon />}
          onClick={() => setModalOpen(true)}
          disabled={!balance || balance.saldo <= 0}
          sx={{ bgcolor: ACCENT, '&:hover': { bgcolor: '#1D4ED8' }, borderRadius: 2 }}
        >
          Solicitar retiro
        </Button>}
      </Box>

      {esAdmin && (
        <TextField select size="small" label="Estado" value={estadoFiltro}
          onChange={e => setEstadoFiltro(e.target.value)} sx={{ minWidth: 210, mb: 3 }}>
          <MenuItem value="">Todos</MenuItem>
          <MenuItem value="Pendiente">Pendientes</MenuItem>
          <MenuItem value="Procesada">Procesados</MenuItem>
          <MenuItem value="Rechazada">Rechazados</MenuItem>
        </TextField>
      )}

      {/* KPIs */}
      {!esAdmin && balance && (
        <Grid container spacing={2} mb={3}>
          <Grid size={{ xs: 6, sm: 3 }}>
            <KpiCard label="Saldo disponible"   value={fmtCRC(balance.saldo)}           icon={<AccountBalanceWalletIcon />} color="#16a34a" />
          </Grid>
          <Grid size={{ xs: 6, sm: 3 }}>
            <KpiCard label="Total cobrado"       value={fmtCRC(balance.totalCobrado)}    icon={<CheckCircleIcon />} />
          </Grid>
          <Grid size={{ xs: 6, sm: 3 }}>
            <KpiCard label="Ya retirado"         value={fmtCRC(balance.totalRetirado)}   icon={<HistoryIcon />} color="#6B7280" />
          </Grid>
          <Grid size={{ xs: 6, sm: 3 }}>
            <KpiCard label="Retiro pendiente"    value={fmtCRC(balance.pendienteRetiro)} icon={<HourglassEmptyIcon />} color="#d97706" />
          </Grid>
        </Grid>
      )}

      {!esAdmin && balance?.saldo <= 0 && historial.length === 0 && (
        <Alert severity="info" sx={{ mb: 2 }}>
          Aún no tienes fondos disponibles para retirar. Los fondos aparecen cuando un cliente paga una factura tuya.
        </Alert>
      )}

      {/* Historial */}
      <Typography variant="subtitle1" fontWeight={700} mb={1.5} sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
        <HistoryIcon fontSize="small" /> {esAdmin ? 'Solicitudes de retiro' : 'Historial de retiros'}
      </Typography>

      {historial.length === 0 ? (
        <Alert severity="info">{esAdmin ? 'No hay solicitudes para el filtro seleccionado.' : 'No has realizado solicitudes de retiro aún.'}</Alert>
      ) : (
        <TableContainer component={Paper} variant="outlined" sx={{ borderRadius: 2 }}>
          <Table size="small">
            <TableHead>
              <TableRow sx={{ bgcolor: '#F8FAFC' }}>
                {['#', ...(esAdmin ? ['Proveedor'] : []), 'Monto', 'Cuenta destino', 'Banco', 'Estado', 'Solicitado', 'Ejecutado', ...(esAdmin ? ['Acciones'] : [])].map(h => (
                  <TableCell key={h} sx={{ fontWeight: 700, fontSize: 12 }}>{h}</TableCell>
                ))}
              </TableRow>
            </TableHead>
            <TableBody>
              {historial.map(r => (
                <TableRow key={r.id} hover>
                  <TableCell sx={{ color: '#94A3B8', fontSize: 12 }}>#{r.id}</TableCell>
                  {esAdmin && <TableCell>{r.proveedorId}</TableCell>}
                  <TableCell sx={{ fontWeight: 700 }}>{fmtCRC(r.monto)}</TableCell>
                  <TableCell sx={{ fontFamily: 'monospace', fontSize: 12 }}>{r.cuentaBancaria}</TableCell>
                  <TableCell>{r.nombreBanco || '—'}</TableCell>
                  <TableCell>{estadoChip(r.estado)}</TableCell>
                  <TableCell>{fmtDate(r.fechaSolicitud)}</TableCell>
                  <TableCell>{fmtDate(r.fechaEjecutada)}</TableCell>
                  {esAdmin && <TableCell>
                    {r.estado === 'Pendiente' ? (
                      <Box sx={{ display: 'flex', gap: 1 }}>
                        <Button size="small" variant="contained" color="success" onClick={() => abrirDecision(r, 'Procesada')}>Procesar</Button>
                        <Button size="small" variant="outlined" color="error" onClick={() => abrirDecision(r, 'Rechazada')}>Rechazar</Button>
                      </Box>
                    ) : '—'}
                  </TableCell>}
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableContainer>
      )}

      <Snackbar open={toast.open} autoHideDuration={4000} onClose={() => setToast(t => ({ ...t, open: false }))}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}>
        <Alert severity={toast.severity} onClose={() => setToast(t => ({ ...t, open: false }))} sx={{ width: '100%' }}>
          {toast.msg}
        </Alert>
      </Snackbar>

      {/* Modal solicitar retiro */}
      {!esAdmin && <Dialog open={modalOpen} onClose={() => setModalOpen(false)} maxWidth="sm" fullWidth>
        <DialogTitle sx={{ fontWeight: 700 }}>Solicitar retiro</DialogTitle>
        <DialogContent>
          <Box sx={{ pt: 1, display: 'flex', flexDirection: 'column', gap: 2 }}>
            {balance && (
              <Alert severity="info" sx={{ mb: 1 }}>
                Saldo disponible: <strong>{fmtCRC(balance.saldo)}</strong>
              </Alert>
            )}
            <TextField
              label="Monto a retirar (CRC)" type="number" fullWidth required
              value={form.monto}
              onChange={e => setForm(f => ({ ...f, monto: e.target.value }))}
              inputProps={{ min: 1, max: balance?.saldo }}
            />
            <TextField
              label="IBAN / Cuenta bancaria" fullWidth required
              placeholder="CR00 0000 0000 0000 0000 00"
              value={form.cuentaBancaria}
              onChange={e => setForm(f => ({ ...f, cuentaBancaria: e.target.value }))}
            />
            <TextField
              label="Nombre del banco (opcional)" fullWidth
              value={form.nombreBanco}
              onChange={e => setForm(f => ({ ...f, nombreBanco: e.target.value }))}
            />
            <TextField
              label="Notas (opcional)" multiline rows={2} fullWidth
              value={form.notas}
              onChange={e => setForm(f => ({ ...f, notas: e.target.value }))}
            />
          </Box>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2 }}>
          <Button onClick={() => setModalOpen(false)}>Cancelar</Button>
          <Button variant="contained" onClick={handleSolicitar} disabled={sending}
            sx={{ bgcolor: ACCENT, '&:hover': { bgcolor: '#1D4ED8' } }}>
            {sending ? <CircularProgress size={18} sx={{ color: 'inherit' }} /> : 'Solicitar'}
          </Button>
        </DialogActions>
      </Dialog>}

      {esAdmin && <Dialog open={Boolean(retiroAdmin)} onClose={() => !sending && setRetiroAdmin(null)} maxWidth="sm" fullWidth>
        <DialogTitle sx={{ fontWeight: 700 }}>
          {decision.estado === 'Procesada' ? 'Procesar retiro' : 'Rechazar retiro'}
        </DialogTitle>
        <DialogContent>
          <Box sx={{ pt: 1, display: 'flex', flexDirection: 'column', gap: 2 }}>
            <Alert severity={decision.estado === 'Procesada' ? 'info' : 'warning'}>
              Solicitud #{retiroAdmin?.id} por {fmtCRC(retiroAdmin?.monto)}
            </Alert>
            {decision.estado === 'Procesada' && <TextField label="Comprobante de transferencia" required fullWidth
              value={decision.comprobante} onChange={e => setDecision(d => ({ ...d, comprobante: e.target.value }))} />}
            <TextField label={decision.estado === 'Procesada' ? 'Notas (opcional)' : 'Motivo del rechazo'}
              required={decision.estado === 'Rechazada'} multiline rows={3} fullWidth value={decision.notas}
              onChange={e => setDecision(d => ({ ...d, notas: e.target.value }))} />
          </Box>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2 }}>
          <Button onClick={() => setRetiroAdmin(null)} disabled={sending}>Cancelar</Button>
          <Button variant="contained" color={decision.estado === 'Procesada' ? 'success' : 'error'}
            onClick={handleDecision} disabled={sending || (decision.estado === 'Rechazada' && !decision.notas.trim())}>
            {sending ? <CircularProgress size={18} sx={{ color: 'inherit' }} /> : 'Confirmar'}
          </Button>
        </DialogActions>
      </Dialog>}
    </Box>
  );
}
