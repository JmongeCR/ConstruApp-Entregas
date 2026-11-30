import { Alert, Box, Button, CircularProgress, Stack, TextField, FormControlLabel, Switch, MenuItem, Paper, Typography } from '@mui/material';
export function EstadoCarga({ recurso }) {
  if (recurso.error) return <Alert severity="error" action={<Button onClick={recurso.recargar}>Reintentar</Button>}>{recurso.error}</Alert>;
  return recurso.data === null ? <CircularProgress aria-label="Cargando" /> : null;
}
export function Tarjeta({ titulo, children }) {
  return <Paper variant="outlined" sx={{ p: { xs: 2, sm: 3 }, mb: 2, overflowWrap: 'anywhere' }}>
    {titulo && <Typography variant="h6" sx={{ mb: 2 }}>{titulo}</Typography>}{children}</Paper>;
}
export function Formulario({ campos, valor, cambiar, guardar, ocupado, cancelar, boton = 'Guardar' }) {
  return <Box component="form" onSubmit={e => { e.preventDefault(); guardar(); }} sx={{ my: 2 }}>
    <Stack spacing={2}>
      {campos.map(c => c.tipo === 'boolean'
        ? <FormControlLabel key={c.key} label={c.label} control={<Switch checked={!!valor[c.key]} disabled={ocupado}
            onChange={e => cambiar({ ...valor, [c.key]: e.target.checked })} />} />
        : <TextField key={c.key} label={c.label} value={valor[c.key] ?? ''} disabled={ocupado}
            required={c.requerido !== false} multiline={c.tipo === 'texto'} minRows={c.tipo === 'texto' ? 3 : undefined}
            type={c.tipo === 'numero' ? 'number' : 'text'} select={!!c.opciones}
            onChange={e => cambiar({ ...valor, [c.key]: c.tipo === 'numero' ? Number(e.target.value) : e.target.value })}
            fullWidth helperText={c.ayuda} slotProps={{ htmlInput: { maxLength: c.max ?? 30000, min: c.min, max: c.maximo } }}>
            {c.opciones?.map(o => <MenuItem key={o.value} value={o.value}>{o.label}</MenuItem>)}
          </TextField>)}
      <Stack direction="row" spacing={1}><Button type="submit" variant="contained" disabled={ocupado}>{ocupado ? 'Guardando…' : boton}</Button>
        {cancelar && <Button onClick={cancelar} disabled={ocupado}>Cancelar</Button>}</Stack>
    </Stack>
  </Box>;
}
export function Historial({ json }) {
  let filas;
  try { filas = JSON.parse(json || '[]'); } catch { return null; }
  if (!filas.length) return null;
  return <Box component="details" sx={{ mt: 2 }}><summary>Ver historial</summary>
    {filas.map((h, i) => <Typography component="p" variant="body2" key={i} sx={{ my: 1, whiteSpace: 'pre-wrap' }}>
      {h.fecha ? new Date(h.fecha).toLocaleString('es-CR') : ''} · {h.accion || h.EstadoRevision || h.Titulo || 'Versión anterior'}
      {h.motivo || h.MotivoRevision || h.Resolucion || h.resolucion ? ': ' + (h.motivo || h.MotivoRevision || h.Resolucion || h.resolucion) : ''}
      {h.Texto && '\n' + h.Texto}
    </Typography>)}</Box>;
}
