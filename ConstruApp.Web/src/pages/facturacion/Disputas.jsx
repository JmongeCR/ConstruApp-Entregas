import { useState, useEffect, useCallback } from 'react';
import {
  Box, Typography, Card, CardContent, Button, Dialog, DialogTitle,
  DialogContent, DialogActions, TextField, Table, TableBody, TableCell,
  TableContainer, TableHead, TableRow, Paper, Chip, CircularProgress,
  Alert, Snackbar, Accordion, AccordionSummary, AccordionDetails,
  MenuItem, Select, FormControl, InputLabel,
} from '@mui/material';
import GppMaybeIcon      from '@mui/icons-material/GppMaybe';
import ExpandMoreIcon    from '@mui/icons-material/ExpandMore';
import { disputasApi }   from '../../api/endpoints';
import { useAuth }       from '../../context/AuthContext';

const ACCENT = '#2563EB';
const fmtDate = (d) => d ? new Date(d).toLocaleDateString('es-CR', { day: 'numeric', month: 'short', year: 'numeric' }) : '—';

const estadoChip = (estado) => {
  const map = {
    Abierta:    { color: 'error',   label: 'Abierta' },
    EnRevision: { color: 'warning', label: 'En revisión' },
    Resuelta:   { color: 'success', label: 'Resuelta' },
    Cerrada:    { color: 'default', label: 'Cerrada' },
  };
  const cfg = map[estado] ?? { color: 'default', label: estado };
  return <Chip label={cfg.label} color={cfg.color} size="small" />;
};

export default function Disputas() {
  const { usuario }         = useAuth();
  const [toast, setToast]   = useState({ open: false, msg: '', severity: 'success' });
  const notify = (msg, severity = 'success') => setToast({ open: true, msg, severity });

  const [disputas, setDisputas] = useState([]);
  const [loading,  setLoading]  = useState(true);
  const [selected, setSelected] = useState(null); // disputa activa para acciones

  // Modales
  const [modalAbrir,    setModalAbrir]    = useState(false);
  const [modalResponder,setModalResponder] = useState(false);
  const [modalResolver, setModalResolver]  = useState(false);

  const [formAbrir,    setFormAbrir]    = useState({ facturaId: '', motivo: '', evidenciaUrl: '' });
  const [formResponder,setFormResponder] = useState({ respuesta: '', evidenciaUrl: '' });
  const [formResolver, setFormResolver]  = useState({ resolucion: '', tipoResolucion: 'LiberacionTotal', montoResolucion: '' });
  const [sending, setSending] = useState(false);

  const isAdmin      = usuario?.rol === 'Admin';
  const isConstructor = usuario?.rol === 'Constructor';
  const isCliente     = usuario?.rol === 'Cliente';

  const cargar = useCallback(async () => {
    setLoading(true);
    try {
      const { data } = await disputasApi.getAll();
      setDisputas(data);
    } catch { /* ignore */ }
    finally { setLoading(false); }
  }, []);

  useEffect(() => { cargar(); }, [cargar]);

  const handleAbrir = async () => {
    if (!formAbrir.facturaId) return notify('Ingrese el ID de la factura.', 'error');
    if (!formAbrir.motivo.trim()) return notify('Ingrese el motivo de la disputa.', 'error');
    setSending(true);
    try {
      await disputasApi.abrir({ facturaId: parseInt(formAbrir.facturaId), motivo: formAbrir.motivo, evidenciaUrl: formAbrir.evidenciaUrl || undefined });
      notify('Disputa abierta correctamente. Se notificará al proveedor y al administrador.');
      setModalAbrir(false);
      setFormAbrir({ facturaId: '', motivo: '', evidenciaUrl: '' });
      cargar();
    } catch (err) {
      notify(err.response?.data?.message || 'Error al abrir la disputa.', 'error');
    } finally { setSending(false); }
  };

  const handleResponder = async () => {
    if (!formResponder.respuesta.trim()) return notify('Ingrese su descargo.', 'error');
    setSending(true);
    try {
      await disputasApi.responder(selected.id, { respuesta: formResponder.respuesta, evidenciaUrl: formResponder.evidenciaUrl || undefined });
      notify('Respuesta enviada al administrador.');
      setModalResponder(false);
      setFormResponder({ respuesta: '', evidenciaUrl: '' });
      cargar();
    } catch (err) {
      notify(err.response?.data?.message || 'Error al enviar la respuesta.', 'error');
    } finally { setSending(false); }
  };

  const handleResolver = async () => {
    if (!formResolver.resolucion.trim()) return notify('Ingrese la resolución.', 'error');
    setSending(true);
    try {
      await disputasApi.resolver(selected.id, {
        resolucion:      formResolver.resolucion,
        tipoResolucion:  formResolver.tipoResolucion,
        montoResolucion: formResolver.montoResolucion ? parseFloat(formResolver.montoResolucion) : undefined,
      });
      notify('Disputa resuelta. Se notificará a ambas partes.');
      setModalResolver(false);
      setFormResolver({ resolucion: '', tipoResolucion: 'LiberacionTotal', montoResolucion: '' });
      cargar();
    } catch (err) {
      notify(err.response?.data?.message || 'Error al resolver la disputa.', 'error');
    } finally { setSending(false); }
  };

  return (
    <Box>
      {/* Header */}
      <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', mb: 3, flexWrap: 'wrap', gap: 1 }}>
        <Box sx={{ display: 'flex', alignItems: 'center', gap: 2 }}>
          <Box sx={{ bgcolor: '#dc2626', borderRadius: 2, p: 1, display: 'flex' }}>
            <GppMaybeIcon sx={{ color: 'white', fontSize: 22 }} />
          </Box>
          <Box>
            <Typography variant="h5" fontWeight={800}>Disputas de pago</Typography>
            <Typography fontSize={13} color="text.secondary">Desacuerdos sobre trabajo entregado y pagos</Typography>
          </Box>
        </Box>
        {isCliente && (
          <Button variant="contained" startIcon={<GppMaybeIcon />}
            onClick={() => setModalAbrir(true)}
            sx={{ bgcolor: '#dc2626', '&:hover': { bgcolor: '#b91c1c' }, borderRadius: 2 }}>
            Abrir disputa
          </Button>
        )}
      </Box>

      {loading && <Box sx={{ display: 'flex', justifyContent: 'center', mt: 4 }}><CircularProgress /></Box>}

      {!loading && disputas.length === 0 && (
        <Alert severity="success">No hay disputas activas.</Alert>
      )}

      {/* Lista de disputas */}
      {!loading && disputas.map(d => (
        <Accordion key={d.id} sx={{ mb: 1, borderRadius: '8px !important', '&:before': { display: 'none' }, border: '1px solid #E2E8F0' }}>
          <AccordionSummary expandIcon={<ExpandMoreIcon />}>
            <Box sx={{ display: 'flex', alignItems: 'center', gap: 2, flex: 1, mr: 1, flexWrap: 'wrap' }}>
              <Typography fontWeight={700} fontSize={14}>Disputa #{d.id}</Typography>
              <Chip label={`Factura #${d.facturaId}`} size="small" variant="outlined" />
              {estadoChip(d.estado)}
              <Typography fontSize={12} color="text.secondary" sx={{ ml: 'auto' }}>
                {fmtDate(d.fechaApertura)}
              </Typography>
            </Box>
          </AccordionSummary>
          <AccordionDetails>
            <Box sx={{ display: 'flex', flexDirection: 'column', gap: 1.5 }}>
              <Box>
                <Typography fontSize={12} fontWeight={700} color="text.secondary">MOTIVO</Typography>
                <Typography fontSize={13}>{d.motivo}</Typography>
              </Box>

              {d.respuestaProveedor && (
                <Box sx={{ bgcolor: '#F0FDF4', borderRadius: 1.5, p: 1.5, border: '1px solid #BBF7D0' }}>
                  <Typography fontSize={12} fontWeight={700} color="#166534">RESPUESTA DEL PROVEEDOR</Typography>
                  <Typography fontSize={13} mt={0.5}>{d.respuestaProveedor}</Typography>
                </Box>
              )}

              {d.resolucion && (
                <Box sx={{ bgcolor: '#EFF6FF', borderRadius: 1.5, p: 1.5, border: '1px solid #BFDBFE' }}>
                  <Typography fontSize={12} fontWeight={700} color="#1D4ED8">RESOLUCIÓN</Typography>
                  <Typography fontSize={13} mt={0.5}>{d.resolucion}</Typography>
                  {d.tipoResolucion && <Chip label={d.tipoResolucion} size="small" color="primary" sx={{ mt: 0.75 }} />}
                  {d.montoResolucion && <Typography fontSize={13} mt={0.5}>Monto: ₡{Number(d.montoResolucion).toLocaleString('es-CR')}</Typography>}
                </Box>
              )}

              {d.evidenciaUrl && (
                <Typography fontSize={12}>
                  Evidencia: <a href={d.evidenciaUrl} target="_blank" rel="noopener noreferrer">{d.evidenciaUrl}</a>
                </Typography>
              )}

              {/* Acciones */}
              <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap', pt: 0.5 }}>
                {isConstructor && (d.estado === 'Abierta' || d.estado === 'EnRevision') && (
                  <Button size="small" variant="outlined" onClick={() => { setSelected(d); setModalResponder(true); }}>
                    Enviar descargo
                  </Button>
                )}
                {isAdmin && (d.estado === 'Abierta' || d.estado === 'EnRevision') && (
                  <Button size="small" variant="contained" color="success"
                    onClick={() => { setSelected(d); setModalResolver(true); }}>
                    Resolver
                  </Button>
                )}
              </Box>
            </Box>
          </AccordionDetails>
        </Accordion>
      ))}

      <Snackbar open={toast.open} autoHideDuration={4500} onClose={() => setToast(t => ({ ...t, open: false }))}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}>
        <Alert severity={toast.severity} onClose={() => setToast(t => ({ ...t, open: false }))} sx={{ width: '100%' }}>
          {toast.msg}
        </Alert>
      </Snackbar>

      {/* Modal: Abrir disputa */}
      <Dialog open={modalAbrir} onClose={() => setModalAbrir(false)} maxWidth="sm" fullWidth>
        <DialogTitle sx={{ fontWeight: 700 }}>Abrir disputa</DialogTitle>
        <DialogContent>
          <Box sx={{ pt: 1, display: 'flex', flexDirection: 'column', gap: 2 }}>
            <Alert severity="warning">Al abrir una disputa se pausa la liberación de fondos de esta factura.</Alert>
            <TextField label="ID de la factura" type="number" fullWidth required
              value={formAbrir.facturaId}
              onChange={e => setFormAbrir(f => ({ ...f, facturaId: e.target.value }))} />
            <TextField label="Motivo de la disputa" multiline rows={3} fullWidth required
              value={formAbrir.motivo}
              onChange={e => setFormAbrir(f => ({ ...f, motivo: e.target.value }))} />
            <TextField label="URL de evidencia (opcional)" fullWidth
              value={formAbrir.evidenciaUrl}
              onChange={e => setFormAbrir(f => ({ ...f, evidenciaUrl: e.target.value }))} />
          </Box>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2 }}>
          <Button onClick={() => setModalAbrir(false)}>Cancelar</Button>
          <Button variant="contained" onClick={handleAbrir} disabled={sending}
            sx={{ bgcolor: '#dc2626', '&:hover': { bgcolor: '#b91c1c' } }}>
            {sending ? <CircularProgress size={18} sx={{ color: 'inherit' }} /> : 'Abrir disputa'}
          </Button>
        </DialogActions>
      </Dialog>

      {/* Modal: Responder disputa */}
      <Dialog open={modalResponder} onClose={() => setModalResponder(false)} maxWidth="sm" fullWidth>
        <DialogTitle sx={{ fontWeight: 700 }}>Enviar descargo — Disputa #{selected?.id}</DialogTitle>
        <DialogContent>
          <Box sx={{ pt: 1, display: 'flex', flexDirection: 'column', gap: 2 }}>
            <Typography fontSize={13} color="text.secondary">Tu respuesta se adjuntará al caso para que el administrador la evalúe.</Typography>
            <TextField label="Tu descargo" multiline rows={4} fullWidth required
              value={formResponder.respuesta}
              onChange={e => setFormResponder(f => ({ ...f, respuesta: e.target.value }))} />
            <TextField label="URL de evidencias (opcional)" fullWidth
              value={formResponder.evidenciaUrl}
              onChange={e => setFormResponder(f => ({ ...f, evidenciaUrl: e.target.value }))} />
          </Box>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2 }}>
          <Button onClick={() => setModalResponder(false)}>Cancelar</Button>
          <Button variant="contained" onClick={handleResponder} disabled={sending}
            sx={{ bgcolor: ACCENT, '&:hover': { bgcolor: '#1D4ED8' } }}>
            {sending ? <CircularProgress size={18} sx={{ color: 'inherit' }} /> : 'Enviar'}
          </Button>
        </DialogActions>
      </Dialog>

      {/* Modal: Resolver disputa (Admin) */}
      <Dialog open={modalResolver} onClose={() => setModalResolver(false)} maxWidth="sm" fullWidth>
        <DialogTitle sx={{ fontWeight: 700 }}>Resolver disputa #{selected?.id}</DialogTitle>
        <DialogContent>
          <Box sx={{ pt: 1, display: 'flex', flexDirection: 'column', gap: 2 }}>
            <TextField label="Resolución" multiline rows={3} fullWidth required
              value={formResolver.resolucion}
              onChange={e => setFormResolver(f => ({ ...f, resolucion: e.target.value }))} />
            <FormControl fullWidth>
              <InputLabel>Tipo de resolución</InputLabel>
              <Select value={formResolver.tipoResolucion} label="Tipo de resolución"
                onChange={e => setFormResolver(f => ({ ...f, tipoResolucion: e.target.value }))}>
                <MenuItem value="LiberacionTotal">Liberación total — a favor del constructor</MenuItem>
                <MenuItem value="LiberacionParcial">Liberación parcial</MenuItem>
                <MenuItem value="Reembolso">Reembolso — a favor del cliente</MenuItem>
              </Select>
            </FormControl>
            {formResolver.tipoResolucion === 'LiberacionParcial' && (
              <TextField label="Monto a liberar (CRC)" type="number" fullWidth
                value={formResolver.montoResolucion}
                onChange={e => setFormResolver(f => ({ ...f, montoResolucion: e.target.value }))} />
            )}
          </Box>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2 }}>
          <Button onClick={() => setModalResolver(false)}>Cancelar</Button>
          <Button variant="contained" color="success" onClick={handleResolver} disabled={sending}>
            {sending ? <CircularProgress size={18} sx={{ color: 'inherit' }} /> : 'Resolver disputa'}
          </Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
