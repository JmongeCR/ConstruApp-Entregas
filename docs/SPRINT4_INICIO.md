# Inicio del Sprint 4 — ConstruApp

Fecha: 11 de noviembre de 2026, America/Costa_Rica.

## Estado confirmado en Jira

- Tablero CAPP board: 170.
- Sprint 3 (138) cerrado después de confirmar que no contiene historias pendientes.
- Sprint 4 (139) activo desde el 11 de noviembre, 10:24 p. m. de Costa Rica. Se adelantó el inicio previsto por la instrucción de comenzar ahora.
- Se conserva el cierre previsto: 5 de diciembre de 2026, 12:00 p. m. de Costa Rica.
- Objetivo registrado: completar los flujos de cierre y aceptación de proyectos, comunicación, pagos y administración de ConstruApp, con integración y pruebas de aceptación.
- Alcance: 25 historias, 126 puntos. César: 13 historias y 63 puntos; Josué: 12 historias y 63 puntos. Luis no conserva historias en este sprint.
- CAPP-41, notificaciones, pasa a En progreso. Las restantes historias conservan su estado.

## Distribución de César por Rank

| Historia | Descripción | Puntos |
| --- | --- | --- |
| CAPP-41 | Recibir notificaciones | 5 |
| CAPP-42 | Marcar finalizado el proyecto | 5 |
| CAPP-44 | Rechazar el trabajo realizado | 5 |
| CAPP-45 | Generar carta de aceptación | 3 |
| CAPP-47 | Ocultar datos personales | 3 |
| CAPP-50 | Retener pagos en custodia | 8 |
| CAPP-53 | Calificar al cliente | 5 |
| CAPP-54 | Responder reseñas | 3 |
| CAPP-56 | Revisar y aprobar portafolios | 8 |
| CAPP-57 | Administrar categorías de obra | 5 |
| CAPP-59 | Gestionar reclamos | 5 |
| CAPP-62 | Administrar contenido informativo | 3 |
| CAPP-65 | Configurar parámetros generales | 5 |

El orden de implementación posterior debe ajustarse a las dependencias: finalización, aprobación, rechazo y carta comparten estados; custodia requiere coordinar pagos, aprobación, retiros y disputas. El saldo igual de puntos no acredita por sí solo la capacidad disponible del equipo.

## Base de desarrollo

Se consultó GitHub y se actualizó origin. La base actual es origin/main, commit 677b6db9fff83750801fec43af37827ebdc04fcd, que contiene la integración del Sprint 3 (PR #19).

Se creó una copia de trabajo independiente, ConstruApp-Entregas-CAPP41, con la rama feature/CAPP-41-notificaciones. Se conservan las copias anteriores y la demo del Sprint 3. En este inicio se prepara y revisa la historia; todavía no se modificó el comportamiento de la aplicación.

La suite existente se ejecutó en esta nueva copia: 151 pruebas aprobadas, 0 fallidas y 0 omitidas. Evidencia: outputs/Sprint4-Inicio-2026-11-11/pruebas/sprint4-inicio.trx, en la carpeta del curso. Esta ejecución comprueba la base del Sprint 3; todavía no cubre los pendientes identificados de CAPP-41. La compilación conserva advertencias previas de dependencias, nulabilidad y variables sin uso.

## Revisión inicial de CAPP-41

La historia exige recibir avisos ante eventos, no mostrar alertas cuando no hay eventos y actualizar preferencias del usuario.

Hallazgos comprobados en la base actual:

1. Existe consulta y gestión de notificaciones del usuario autenticado en NotificacionesController. El listado está paginado.
2. Las preferencias de Configuracion.jsx se guardan únicamente en localStorage bajo la clave global notif_prefs. No están asociadas a la cuenta ni son consultadas por el servidor al generar avisos.
3. NotificacionesContext intenta conectarse al hub /hubs/notificaciones y consulta cada 30 segundos como respaldo. Program.cs no registra ni publica ese hub; tampoco existe NotificacionService, aunque DEVELOPMENT.md lo menciona.
4. El contador depende solo de los 40 registros cargados. La API cliente declara /notificaciones/contador, pero el controlador todavía no ofrece esa ruta.
5. La recepción repetida de un mismo evento puede incrementar el contador aun cuando la lista elimina el duplicado. Marcar de nuevo una notificación leída también puede reducirlo incorrectamente.
6. La consulta fallida se oculta y puede mostrar una lista vacía como si no existieran notificaciones. Conviene distinguir el error del estado vacío.
7. La selección de propuesta ya agrega una notificación directamente al repositorio. Debe integrarse con las preferencias sin romper la confirmación de la propuesta.

## Trabajo siguiente para CAPP-41

- Persistir preferencias por cuenta y aplicar la configuración al generar avisos.
- Completar y comprobar la entrega de eventos con aislamiento entre usuarios; resolver la conexión de tiempo real o utilizar explícitamente la consulta periódica.
- Ofrecer un contador de no leídas independiente de la página cargada y corregir las actualizaciones repetidas.
- Mostrar carga, error, reintento y estado sin eventos; comunicar correctamente si el guardado de preferencias falla.
- Verificar recepción, ausencia de eventos, preferencias persistentes, acceso ajeno y recuperación de fallos.
- Revisar migraciones, pruebas automatizadas y recorrido de aceptación antes de dar la historia por terminada.

Este documento acredita el inicio y la revisión inicial. No acredita implementación de CAPP-41, aceptación del usuario ni despliegue del Sprint 4.

## Fuentes

- [Tablero CAPP](https://ckmecr.atlassian.net/jira/software/projects/CAPP/boards/170/backlog).
- [CAPP-41 — Recibir notificaciones](https://ckmecr.atlassian.net/browse/CAPP-41).
- [PR #19 — Integración del Sprint 3](https://github.com/JmongeCR/ConstruApp-Entregas/pull/19).
