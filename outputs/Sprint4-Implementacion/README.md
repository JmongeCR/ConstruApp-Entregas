# Evidencia local — Sprint 4

Fecha de corte: 30 de noviembre de 2026.

Este directorio documenta el cierre técnico y la publicación UAT. No prueba aceptación humana ni movimiento real de fondos.

## Estado reproducible

- Backend: 196 pruebas aprobadas, 0 fallidas y 0 omitidas.
- E2E contra Azure UAT: 19 pruebas aprobadas, 0 fallidas y 0 omitidas, en 9 min 21 s. No sustituyen la aceptación UAT humana.
- API: compilación correcta en .NET 10.
- Frontend: build de producción correcto con Vite 8.4.0.
- Seguridad .NET: 0 paquetes vulnerables en la consulta actual de NuGet.
- Seguridad npm: 0 vulnerabilidades después de `npm audit fix` sin `--force`.
- Formato Git: `git diff --check` sin errores.
- Migraciones: cadena completa validada en base vacía, actualización validada sobre restauración con datos y aplicada en `ConstruAppDB` el 30 de noviembre de 2026.
- Integración de equipo: la rama incorpora `origin/main` hasta `5e98743`; el snapshot de EF combina las migraciones de César y Josué sin cambios pendientes de modelo.
- Respaldo previo: `ConstruAppDB-PreSprint4-20261130`, restaurado y verificado con 26 usuarios, 23 proyectos, 4 portafolios y 10 migraciones anteriores al despliegue.
- Publicación: rama `feature/sprint4-cesar` y PR #20 en GitHub. API y frontend quedaron publicados juntos en `https://construapp-uat-cmuri.azurewebsites.net`, dentro del grupo `admin`.
- Smoke técnico remoto: interfaz HTTP 200, `/api/health` HTTP 200 con base conectada y Swagger HTTP 200.

## Evidencia histórica no repetida en este corte

La entrega principal registra 62 recorridos HTTP y una prueba de actualización de base aislada realizados anteriormente. Esos resultados no se volvieron a ejecutar porque esta máquina no tiene SQL Server LocalDB/Express disponible. No se presentan como una validación nueva.

## Archivos de cierre

- `RESULTADOS_VALIDACION.md`: comandos y resultados del corte actual.
- `CHECKLIST_UAT.md`: aceptación que debe realizar una persona.
- `CHECKLIST_DESPLIEGUE.md`: pasos seguros para Azure.
- `CAPP50_DECISION_PENDIENTE.md`: decisión contractual y técnica para ONVO.
