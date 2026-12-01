import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import App from './App.jsx';

// ── Service Worker (PWA Campo) — solo en producción ──────────────────────────
if ('serviceWorker' in navigator && import.meta.env.PROD) {
  window.addEventListener('load', () => {
    navigator.serviceWorker.register('/sw.js', { updateViaCache: 'none' })
      .then(registration => registration.update())
      .catch(() => {});
  });

  let recargandoPorActualizacion = false;
  navigator.serviceWorker.addEventListener('controllerchange', () => {
    if (recargandoPorActualizacion) return;
    recargandoPorActualizacion = true;
    window.location.reload();
  });
} else if ('serviceWorker' in navigator) {
  // En desarrollo: desregistrar cualquier SW previo para evitar cache stale
  navigator.serviceWorker.getRegistrations().then(regs => {
    regs.forEach(r => r.unregister());
  });
}

createRoot(document.getElementById('root')).render(
  <StrictMode>
    <App />
  </StrictMode>
);
