import { useState, useEffect, useRef, useCallback } from 'react';
import {
  Box, Typography, Avatar, Chip, TextField, IconButton,
  CircularProgress, Badge, Divider, Paper, Tooltip, InputAdornment,
} from '@mui/material';
import SendIcon           from '@mui/icons-material/Send';
import ArrowBackIcon      from '@mui/icons-material/ArrowBack';
import TagIcon            from '@mui/icons-material/Tag';
import FolderOpenIcon     from '@mui/icons-material/FolderOpen';
import ChatIcon           from '@mui/icons-material/Chat';
import StarIcon           from '@mui/icons-material/Star';
import StarBorderIcon     from '@mui/icons-material/StarBorder';
import ArchiveIcon        from '@mui/icons-material/Archive';
import UnarchiveIcon      from '@mui/icons-material/Unarchive';
import SearchIcon         from '@mui/icons-material/Search';
import { mensajesApi }    from '../../api/endpoints';
import { useAuth }        from '../../context/AuthContext';

const ACCENT = '#2563EB';

const CANALES = [
  { id: 'General',  label: 'General',  color: '#6B7280' },
  { id: 'Cliente',  label: 'Cliente',  color: '#2563EB' },
  { id: 'Tecnico',  label: 'Técnico',  color: '#059669' },
  { id: 'Equipo',   label: 'Equipo',   color: '#D97706' },
];

function fmtTime(iso) {
  if (!iso) return '';
  const d = new Date(iso);
  const diff = Date.now() - d;
  if (diff < 60_000)      return 'ahora';
  if (diff < 3_600_000)   return `${Math.floor(diff / 60_000)}m`;
  if (diff < 86_400_000)  return d.toLocaleTimeString('es-CR', { hour: '2-digit', minute: '2-digit' });
  return d.toLocaleDateString('es-CR', { day: 'numeric', month: 'short' });
}

const AVATAR_COLORS = ['#4F46E5','#0EA5E9','#10B981','#2563EB','#7C3AED','#DB2777'];
const avatarBg = (name) => AVATAR_COLORS[(name?.charCodeAt(0) ?? 0) % AVATAR_COLORS.length];

// ── Panel izquierdo: lista de conversaciones ──────────────────────────────────
function ConversationSidebar({ convs, loading, activeRoom, prefs, onSelect, onTogglePref }) {
  const [buscar,       setBuscar]       = useState('');
  const [verArchivadas, setVerArchivadas] = useState(false);

  if (loading) return (
    <Box sx={{ display: 'flex', justifyContent: 'center', pt: 6 }}>
      <CircularProgress size={28} />
    </Box>
  );

  const getPref = (pid) => prefs[pid] ?? { archivada: false, prioritaria: false };

  const filtradas  = convs.filter(p => !buscar || p.titulo.toLowerCase().includes(buscar.toLowerCase()));
  const activas    = filtradas.filter(p => !getPref(p.proyectoId).archivada);
  const archivadas = filtradas.filter(p =>  getPref(p.proyectoId).archivada);
  const ordenadas  = [...activas].sort((a, b) => {
    const pa = getPref(a.proyectoId).prioritaria ? 1 : 0;
    const pb = getPref(b.proyectoId).prioritaria ? 1 : 0;
    return pb - pa;
  });

  const ProyectoRow = ({ proy }) => {
    const pref      = getPref(proy.proyectoId);
    const isActive  = activeRoom?.proyectoId === proy.proyectoId;
    return (
      <Box key={proy.proyectoId}>
        <Box sx={{ px: 2, py: 1, bgcolor: '#F8FAFC', borderBottom: '1px solid #F1F5F9', display: 'flex', alignItems: 'center', gap: 1 }}>
          {pref.prioritaria && <StarIcon sx={{ fontSize: 13, color: '#D97706' }} />}
          {!pref.prioritaria && <FolderOpenIcon sx={{ fontSize: 13, color: '#94A3B8' }} />}
          <Typography fontSize={11.5} fontWeight={700} color="#475569" noWrap sx={{ flex: 1, textTransform: 'uppercase', letterSpacing: '0.04em' }}>
            {proy.titulo}
          </Typography>
          {proy.totalNoLeidos > 0 && (
            <Chip label={proy.totalNoLeidos} size="small"
              sx={{ height: 16, fontSize: 10, fontWeight: 700, bgcolor: ACCENT, color: '#fff', '& .MuiChip-label': { px: 0.75 } }} />
          )}
          <Tooltip title={pref.prioritaria ? 'Quitar prioridad' : 'Marcar prioritaria'}>
            <IconButton size="small" sx={{ p: 0.3 }}
              onClick={e => { e.stopPropagation(); onTogglePref(proy.proyectoId, 'prioritaria', !pref.prioritaria); }}>
              {pref.prioritaria
                ? <StarIcon sx={{ fontSize: 14, color: '#D97706' }} />
                : <StarBorderIcon sx={{ fontSize: 14, color: '#CBD5E1' }} />}
            </IconButton>
          </Tooltip>
          <Tooltip title={pref.archivada ? 'Desarchivar' : 'Archivar'}>
            <IconButton size="small" sx={{ p: 0.3 }}
              onClick={e => { e.stopPropagation(); onTogglePref(proy.proyectoId, 'archivada', !pref.archivada); }}>
              {pref.archivada
                ? <UnarchiveIcon sx={{ fontSize: 14, color: '#94A3B8' }} />
                : <ArchiveIcon   sx={{ fontSize: 14, color: '#CBD5E1' }} />}
            </IconButton>
          </Tooltip>
        </Box>

        {CANALES.map(c => {
          const canalData = proy.canales?.find(x => x.canal === c.id);
          const noLeidos  = canalData?.noLeidos ?? 0;
          const isAct     = isActive && activeRoom?.canal === c.id;
          return (
            <Box key={c.id}
              onClick={() => onSelect({ proyectoId: proy.proyectoId, titulo: proy.titulo, canal: c.id })}
              sx={{
                display: 'flex', alignItems: 'center', gap: 1.5,
                px: 2, py: 1.1, cursor: 'pointer',
                borderBottom: '1px solid #F8FAFC',
                bgcolor: isAct ? '#EFF6FF' : 'transparent',
                borderLeft: isAct ? `3px solid ${ACCENT}` : '3px solid transparent',
                transition: 'all .12s',
                '&:hover': { bgcolor: '#EFF6FF' },
              }}>
              <TagIcon sx={{ fontSize: 14, color: c.color, flexShrink: 0 }} />
              <Box sx={{ flex: 1, minWidth: 0 }}>
                <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
                  <Typography fontSize={12.5} fontWeight={noLeidos > 0 ? 700 : 500} color={noLeidos > 0 ? '#1E293B' : '#475569'}>
                    {c.label}
                  </Typography>
                  <Typography fontSize={10.5} color="#94A3B8" ml={0.5}>
                    {canalData?.ultimaFecha ? fmtTime(canalData.ultimaFecha) : ''}
                  </Typography>
                </Box>
                {canalData?.ultimoMensaje && (
                  <Typography fontSize={11.5} color={noLeidos > 0 ? '#334155' : '#94A3B8'} noWrap fontWeight={noLeidos > 0 ? 600 : 400}>
                    {canalData.ultimoMensaje}
                  </Typography>
                )}
              </Box>
              {noLeidos > 0 && <Box sx={{ width: 8, height: 8, borderRadius: '50%', bgcolor: ACCENT, flexShrink: 0 }} />}
            </Box>
          );
        })}
      </Box>
    );
  };

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', flex: 1, overflow: 'hidden' }}>
      {/* Búsqueda */}
      <Box sx={{ px: 1.5, py: 1, borderBottom: '1px solid #F1F5F9' }}>
        <TextField size="small" fullWidth placeholder="Filtrar por proyecto…" value={buscar}
          onChange={e => setBuscar(e.target.value)}
          InputProps={{ startAdornment: <InputAdornment position="start"><SearchIcon sx={{ fontSize: 16, color: '#94A3B8' }} /></InputAdornment>, sx: { fontSize: 13 } }} />
      </Box>

      <Box sx={{ overflowY: 'auto', flex: 1 }}>
        {ordenadas.length === 0 && archivadas.length === 0 && (
          <Box sx={{ display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', flex: 1, gap: 1.5, p: 3, mt: 4 }}>
            <ChatIcon sx={{ fontSize: 48, color: '#CBD5E1' }} />
            <Typography color="text.secondary" textAlign="center" fontSize={14}>
              {buscar ? 'Sin resultados.' : 'No hay conversaciones activas.'}
            </Typography>
          </Box>
        )}

        {ordenadas.map(proy => <ProyectoRow key={proy.proyectoId} proy={proy} />)}

        {/* Sección archivadas */}
        {archivadas.length > 0 && (
          <Box>
            <Box onClick={() => setVerArchivadas(v => !v)}
              sx={{ px: 2, py: 1, bgcolor: '#F1F5F9', cursor: 'pointer', display: 'flex', alignItems: 'center', gap: 1, borderTop: '1px solid #E2E8F0' }}>
              <ArchiveIcon sx={{ fontSize: 13, color: '#94A3B8' }} />
              <Typography fontSize={11} fontWeight={700} color="#94A3B8" sx={{ textTransform: 'uppercase', letterSpacing: '0.05em' }}>
                Archivadas ({archivadas.length})
              </Typography>
            </Box>
            {verArchivadas && archivadas.map(proy => <ProyectoRow key={proy.proyectoId} proy={proy} />)}
          </Box>
        )}
      </Box>
    </Box>
  );
}

// ── Panel derecho: mensajes del canal ─────────────────────────────────────────
function ChatRoom({ room, userId, onBack }) {
  const [messages, setMessages] = useState([]);
  const [loading,  setLoading]  = useState(true);
  const [text,     setText]     = useState('');
  const [sending,  setSending]  = useState(false);
  const bottomRef = useRef(null);
  const pollRef   = useRef(null);

  const canal = CANALES.find(c => c.id === room.canal);

  const fetchMessages = useCallback(async () => {
    try {
      const { data } = await mensajesApi.getCanalMensajes(room.proyectoId, room.canal);
      setMessages(data);
    } catch { /* ignore */ }
    finally { setLoading(false); }
  }, [room.proyectoId, room.canal]);

  useEffect(() => {
    setLoading(true);
    setMessages([]);
    fetchMessages();
    pollRef.current = setInterval(fetchMessages, 3000);
    return () => clearInterval(pollRef.current);
  }, [fetchMessages]);

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [messages]);

  const send = async () => {
    const content = text.trim();
    if (!content || sending) return;
    setSending(true);
    try {
      await mensajesApi.sendCanal(room.proyectoId, room.canal, { contenido: content });
      setText('');
      await fetchMessages();
    } catch { /* ignore */ }
    finally { setSending(false); }
  };

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', flex: 1, minHeight: 0 }}>
      {/* Header */}
      <Box sx={{ px: 2, py: 1.5, display: 'flex', alignItems: 'center', gap: 1.5, borderBottom: '1px solid #E2E8F0', bgcolor: '#FAFAFA', flexShrink: 0 }}>
        <IconButton size="small" onClick={onBack} sx={{ display: { md: 'none' } }}>
          <ArrowBackIcon fontSize="small" />
        </IconButton>
        <TagIcon sx={{ fontSize: 18, color: canal?.color ?? '#6B7280' }} />
        <Box>
          <Typography fontWeight={700} fontSize={15}>{canal?.label ?? room.canal}</Typography>
          <Typography fontSize={12} color="text.secondary" noWrap>{room.titulo}</Typography>
        </Box>
      </Box>

      {/* Mensajes */}
      <Box sx={{ flex: 1, overflowY: 'auto', p: 2, display: 'flex', flexDirection: 'column', gap: 1 }}>
        {loading && <Box sx={{ display: 'flex', justifyContent: 'center', pt: 4 }}><CircularProgress size={24} /></Box>}
        {!loading && messages.length === 0 && (
          <Box sx={{ textAlign: 'center', pt: 6 }}>
            <TagIcon sx={{ fontSize: 40, color: '#E2E8F0' }} />
            <Typography color="text.secondary" mt={1} fontSize={13}>Sin mensajes en este canal aún.</Typography>
          </Box>
        )}
        {messages.map(msg => {
          const mine = msg.remitenteId === userId;
          return (
            <Box key={msg.id} sx={{ display: 'flex', flexDirection: mine ? 'row-reverse' : 'row', gap: 1, alignItems: 'flex-end' }}>
              {!mine && (
                <Avatar sx={{ width: 28, height: 28, fontSize: 11, fontWeight: 700, bgcolor: avatarBg(msg.remitenteNombre), flexShrink: 0 }}>
                  {(msg.remitenteNombre || 'U')[0].toUpperCase()}
                </Avatar>
              )}
              <Box sx={{ maxWidth: '65%' }}>
                {!mine && (
                  <Typography fontSize={11} color="text.secondary" mb={0.25} ml={0.5}>{msg.remitenteNombre}</Typography>
                )}
                <Box sx={{
                  px: 1.75, py: 1,
                  bgcolor: mine ? ACCENT : '#F1F5F9',
                  color: mine ? '#fff' : '#1E293B',
                  borderRadius: mine ? '14px 14px 4px 14px' : '4px 14px 14px 14px',
                  boxShadow: mine ? '0 2px 10px rgba(37,99,235,0.2)' : 'none',
                }}>
                  <Typography fontSize={13} lineHeight={1.5} sx={{ wordBreak: 'break-word', whiteSpace: 'pre-line' }}>
                    {msg.contenido}
                  </Typography>
                </Box>
                <Typography fontSize={10} color="text.secondary" mt={0.25} sx={{ textAlign: mine ? 'right' : 'left' }}>
                  {fmtTime(msg.fechaEnvio)}
                </Typography>
              </Box>
            </Box>
          );
        })}
        <div ref={bottomRef} />
      </Box>

      {/* Input */}
      <Box sx={{ px: 2, py: 1.5, borderTop: '1px solid #E2E8F0', bgcolor: '#FAFAFA', flexShrink: 0 }}>
        <Box sx={{
          display: 'flex', alignItems: 'flex-end', gap: 1,
          bgcolor: '#fff', border: '1.5px solid', borderColor: text ? ACCENT : '#E2E8F0',
          borderRadius: '12px', px: 1.5, py: 0.75, transition: 'border-color .15s',
        }}>
          <TextField
            multiline maxRows={5} fullWidth value={text}
            onChange={e => setText(e.target.value)}
            onKeyDown={e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); send(); } }}
            placeholder={`Mensaje en #${canal?.label ?? room.canal}…`}
            variant="standard"
            InputProps={{ disableUnderline: true, sx: { fontSize: 13 } }}
          />
          <IconButton onClick={send} disabled={!text.trim() || sending} size="small"
            sx={{
              width: 34, height: 34, flexShrink: 0,
              bgcolor: text.trim() && !sending ? ACCENT : '#E2E8F0',
              color: text.trim() && !sending ? '#fff' : '#94A3B8',
              borderRadius: '8px', transition: 'all .15s',
              '&:hover': { bgcolor: '#1D4ED8' },
              '&.Mui-disabled': { bgcolor: '#E2E8F0', color: '#94A3B8' },
            }}>
            {sending ? <CircularProgress size={14} sx={{ color: 'inherit' }} /> : <SendIcon sx={{ fontSize: 15 }} />}
          </IconButton>
        </Box>
        <Typography sx={{ fontSize: 10, color: '#CBD5E1', mt: 0.5, textAlign: 'right' }}>
          Enter para enviar · Shift+Enter nueva línea
        </Typography>
      </Box>
    </Box>
  );
}

// ── Página principal ──────────────────────────────────────────────────────────
export default function BandejaMensajes() {
  const { usuario }             = useAuth();
  const [convs,      setConvs]  = useState([]);
  const [loading,    setLoading] = useState(true);
  const [activeRoom, setRoom]   = useState(null);
  const [prefs,      setPrefs]  = useState({});  // { [proyectoId]: { archivada, prioritaria } }

  const userId = usuario?.id ?? usuario?.Id;

  const fetchConvs = useCallback(async () => {
    try {
      const [convRes, prefRes] = await Promise.all([
        mensajesApi.conversaciones(),
        mensajesApi.getPreferencias(),
      ]);
      setConvs(convRes.data);
      const map = {};
      (prefRes.data ?? []).forEach(p => { map[p.proyectoId] = { archivada: p.archivada, prioritaria: p.prioritaria }; });
      setPrefs(map);
    } catch { /* ignore */ }
    finally { setLoading(false); }
  }, []);

  useEffect(() => { fetchConvs(); }, [fetchConvs]);

  const handleTogglePref = async (proyectoId, campo, valor) => {
    setPrefs(prev => ({ ...prev, [proyectoId]: { ...(prev[proyectoId] ?? {}), [campo]: valor } }));
    try {
      await mensajesApi.setPreferencia(proyectoId, { [campo === 'archivada' ? 'Archivada' : 'Prioritaria']: valor });
    } catch { /* revert on error */ fetchConvs(); }
  };

  return (
    <Box sx={{ height: 'calc(100vh - 64px)', display: 'flex', overflow: 'hidden' }}>
      {/* Sidebar */}
      <Paper
        elevation={0}
        sx={{
          width: { xs: activeRoom ? 0 : '100%', md: 320 },
          borderRight: '1px solid #E2E8F0',
          display: 'flex', flexDirection: 'column',
          overflow: 'hidden', flexShrink: 0,
          transition: 'width .2s',
        }}>
        <Box sx={{ px: 2, py: 1.75, borderBottom: '1px solid #E2E8F0', bgcolor: '#fff' }}>
          <Typography fontWeight={700} fontSize={16}>Mensajes</Typography>
          <Typography fontSize={12} color="text.secondary">{convs.length} proyectos</Typography>
        </Box>
        <ConversationSidebar
          convs={convs}
          loading={loading}
          activeRoom={activeRoom}
          prefs={prefs}
          onSelect={setRoom}
          onTogglePref={handleTogglePref}
        />
      </Paper>

      {/* Main chat area */}
      <Box sx={{
        flex: 1, display: 'flex', flexDirection: 'column',
        display: { xs: activeRoom ? 'flex' : 'none', md: 'flex' },
        minWidth: 0,
      }}>
        {activeRoom
          ? <ChatRoom room={activeRoom} userId={userId} onBack={() => setRoom(null)} />
          : (
            <Box sx={{ display: 'flex', flex: 1, alignItems: 'center', justifyContent: 'center', flexDirection: 'column', gap: 2, color: 'text.secondary' }}>
              <ChatIcon sx={{ fontSize: 56, color: '#CBD5E1' }} />
              <Typography fontSize={15} color="text.secondary">
                Selecciona una conversación para comenzar
              </Typography>
            </Box>
          )
        }
      </Box>
    </Box>
  );
}
