import { useState, useEffect, useCallback } from 'react';
import {
  Box, Typography, Card, CardContent, Grid, Avatar, Button, Dialog,
  DialogTitle, DialogContent, DialogActions, TextField, Table, TableBody,
  TableCell, TableContainer, TableHead, TableRow, Paper, Chip,
  CircularProgress, Alert, Snackbar,
} from '@mui/material';
import AccountBalanceWalletIcon from '@mui/icons-material/AccountBalanceWallet';
import SendIcon                 from '@mui/icons-material/Send';
import HistoryIcon              from '@mui/icons-material/History';
import CheckCircleIcon          from '@mui/icons-material/CheckCircle';
import HourglassEmptyIcon       from '@mui/icons-material/HourglassEmpty';
import { retirosApi }           from '../../api/endpoints';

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
  const [toast, setToast] = useState({ open: false, msg: '', severity: 'success' });
  const notify = (msg, severity = 'success') => setToast({ open: true, msg, severity });
  const [balance,   setBalance]   = useState(null);
  const [historial, setHistorial] = useState([]);
  const [loading,   setLoading]   = useState(true);
  const [modalOpen, setModalOpen] = useState(false);
  const [sending,   setSending]   = useState(false);
  const [form, setForm] = useState({ monto: '', cuentaBancaria: '', nombreBanco: '', notas: '' });

  const cargar = useCallback(async () => {
    setLoading(true);
    try {
      const [rb, rh] = await Promise.all([retirosApi.balance(), retirosApi.getHistorial()]);
      setBalance(rb.data);
      setHistorial(rh.data);
    } catch { /* ignore */ }
    finally { setLoading(false); }
  }, []);

  useEffect(() => { cargar(); }, [cargar]);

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
            <Typography variant="h5" fontWeight={800}>Balance y retiros</Typography>
            <Typography fontSize={13} color="text.secondary">Fondos recibidos y solicitudes de transferencia</Typography>
          </Box>
        </Box>
        <Button
          variant="contained"
          startIcon={<SendIcon />}
          onClick={() => setModalOpen(true)}
          disabled={!balance || balance.saldo <= 0}
          sx={{ bgcolor: ACCENT, '&:hover': { bgcolor: '#1D4ED8' }, borderRadius: 2 }}
        >
          Solicitar retiro
        </Button>
      </Box>

      {/* KPIs */}
      {balance && (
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

      {balance?.saldo <= 0 && historial.length === 0 && (
        <Alert severity="info" sx={{ mb: 2 }}>
          Aún no tienes fondos disponibles para retirar. Los fondos aparecen cuando un cliente paga una factura tuya.
        </Alert>
      )}

      {/* Historial */}
      <Typography variant="subtitle1" fontWeight={700} mb={1.5} sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
        <HistoryIcon fontSize="small" /> Historial de retiros
      </Typography>

      {historial.length === 0 ? (
        <Alert severity="info">No has realizado solicitudes de retiro aún.</Alert>
      ) : (
        <TableContainer component={Paper} variant="outlined" sx={{ borderRadius: 2 }}>
          <Table size="small">
            <TableHead>
              <TableRow sx={{ bgcolor: '#F8FAFC' }}>
                {['#', 'Monto', 'Cuenta destino', 'Banco', 'Estado', 'Solicitado', 'Ejecutado'].map(h => (
                  <TableCell key={h} sx={{ fontWeight: 700, fontSize: 12 }}>{h}</TableCell>
                ))}
              </TableRow>
            </TableHead>
            <TableBody>
              {historial.map(r => (
                <TableRow key={r.id} hover>
                  <TableCell sx={{ color: '#94A3B8', fontSize: 12 }}>#{r.id}</TableCell>
                  <TableCell sx={{ fontWeight: 700 }}>{fmtCRC(r.monto)}</TableCell>
                  <TableCell sx={{ fontFamily: 'monospace', fontSize: 12 }}>{r.cuentaBancaria}</TableCell>
                  <TableCell>{r.nombreBanco || '—'}</TableCell>
                  <TableCell>{estadoChip(r.estado)}</TableCell>
                  <TableCell>{fmtDate(r.fechaSolicitud)}</TableCell>
                  <TableCell>{fmtDate(r.fechaEjecutada)}</TableCell>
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
      <Dialog open={modalOpen} onClose={() => setModalOpen(false)} maxWidth="sm" fullWidth>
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
      </Dialog>
    </Box>
  );
}
