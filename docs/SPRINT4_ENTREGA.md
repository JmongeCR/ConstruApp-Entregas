# Sprint 4 — entrega de implementación de César

## Alcance y estado

Se implementan las historias asignadas a César en una rama independiente sobre main. La entrega incluye interfaz, servicios, persistencia, migración, pruebas y un ambiente UAT compartido en Azure. El despliegue técnico no equivale a aceptación humana: los recorridos UAT siguen pendientes.

| Historia | Implementación |
| --- | --- |
| CAPP-41 | Preferencias por cuenta, generación de avisos respetando preferencias, contador de todas las páginas, consulta periódica, aislamiento entre usuarios y errores con reintento. |
| CAPP-42 | Entrega por el constructor contratado; validación de fases, tareas y avance; estado Entregado y aviso al cliente. |
| CAPP-43 | Aprobación expresa del trabajo por el cliente tras revisar la entrega; registra fecha, completa el proyecto, notifica a la empresa y deja auditoría. |
| CAPP-44 | Rechazo exclusivo del cliente con motivo obligatorio, historial, aviso y retorno a EnCurso. |
| CAPP-45 | Carta posterior a aprobación, documento conservado, generación idempotente y descarga PDF autenticada. Se preservan aceptaciones históricas registradas. |
| CAPP-46 | Mensajería autenticada por proyecto y canal, con control de participantes, mensajes no leídos, notificación al destinatario, auditoría y adjuntos PDF validados hasta 5 MB. |
| CAPP-47 | Privacidad por cuenta aplicada en el servidor a los contactos e identificación de perfiles públicos. El propietario y administración conservan acceso. |
| CAPP-48 | Bandeja de conversaciones activas/archivadas, filtro por proyecto y prioridad por usuario. El archivado se habilita únicamente al completar el proyecto. |
| CAPP-50 | Motor de verificación, retención, liberación, límites, comisión registrada, idempotencia y aviso tras 15 días. Se agregó la integración de ONVO Marketplaces en modo seguro: cuenta primaria del servidor, cuenta conectada única por constructor, onboarding alojado y sincronización de estado. **La custodia real permanece bloqueada: ONVO liquida un cobro exitoso automáticamente y la captura manual es una autorización de tarjeta que puede expirar, no custodia contractual.** |
| CAPP-53 | Calificación del cliente por el constructor contratado tras cierre aprobado; estrellas 1–5, comentario, edición durante siete días y visibilidad restringida a proveedores/administración. |
| CAPP-54 | Una respuesta pública por reseña, exclusiva del proveedor evaluado y con texto obligatorio. |
| CAPP-56 | Cola de revisión por antigüedad, aprobación/publicación, rechazo con motivo, corrección y reenvío con historial. Los portafolios anteriores requieren revisión. |
| CAPP-57 | Categorías persistentes, nombres únicos, edición y desactivación conservando referencias. Catálogo integrado en proyectos y especialidades del constructor. |
| CAPP-58 | Cambio de rol desde administración, con validación del rol, protección del último administrador activo, aviso al usuario y auditoría del valor anterior y nuevo. Cada solicitud autenticada revalida estado, rol y permisos contra la base para aplicar cambios incluso a JWT ya emitidos. |
| CAPP-59 | Reclamos entre las partes contratadas, evidencias, resolución con acción tomada, historial y avisos. Proceso periódico de escalamiento de vencidos con prioridad alta. |
| CAPP-62 | Edición, publicación y desactivación de páginas de texto; menú y rutas públicas; historial de versiones. |
| CAPP-64 | Bitácora administrativa paginada, búsqueda, filtro exacto por acción y módulo, y exportación CSV con neutralización de fórmulas. |
| CAPP-65 | Parámetros operativos validados, métodos de pago, límites, máximo de propuestas, plazo de reclamos y restauración auditada de originales. |

## Interfaz y contratos de integración

- Centro de proyectos: /operaciones. Incluye entregas, revisiones, calificaciones, reclamos, custodia, preferencias y administración según el rol.
- Privacidad y avisos también se integran en Configuración.
- Las páginas /informacion y /informacion/:slug son públicas; el perfil /constructor/:id también es consultable sin sesión.
- Los formularios de proyectos consultan las categorías activas; las referencias históricas se mantienen al desactivarlas.
- Los métodos de pago deshabilitados dejan de ofrecerse en el formulario y se rechazan en el servidor.
- Las mutaciones nuevas usan permisos del servidor, versiones y transacciones serializables en SQL. Las restricciones únicas complementan las comprobaciones de aplicación.
- El servicio de notificaciones guarda avisos dentro de la misma unidad de persistencia de la operación; el contexto aplica las preferencias a productores existentes y nuevos. La entrega usa consulta cada 30 segundos, sin anunciar una conexión SignalR inexistente.

### Estados de cierre compartidos con Josué

Se incorpora el contrato mínimo de aprobación necesario para integrar las historias de César:

EnCurso → Entregado → Completado (aprobación expresa del cliente).

Un rechazo devuelve Entregado → EnCurso. La propuesta se marca Finalizada al aprobar, no al entregar. Las rutas antiguas que completaban la obra sin revisión ya no permiten saltarse esta validación.

POST /api/sprint4/proyectos/:id/aprobar recibe version, revisado y comentario. Esto sirve como integración para HU-032; no cambia su asignación en Jira ni acredita que Josué haya aceptado esa historia.

## Custodia real: condición pendiente

El usuario eligió dinero real, sujeto a confirmar condiciones y cuentas con ONVO. No se implementa una simulación en el producto y no se han realizado cargos ni transferencias.

La documentación pública de ONVO describe cuentas marketplace, liquidaciones y autorizaciones de tarjeta con captura posterior. No se encontró un contrato confirmado para mantener un pago cobrado en custodia durante una obra y liberarlo por aceptación. Una autorización requires_capture no se registra como dinero retenido.

Por ello, IProveedorCustodia define el contrato verificable requerido y CustodiaPendienteOnvo rechaza las operaciones con 503. No existe un interruptor de administración que pueda convertir registros internos en fondos reales. El proveedor concreto debe implementarse y validarse después de que ONVO confirme:

1. Cuenta de plataforma y cuentas de constructores, con alta y liquidaciones habilitadas.
2. Mecanismo de retención real y límites de tiempo; confirmaciones de recepción y liberación.
3. API, autenticación, conciliación, reintentos e idempotencia; manejo de devoluciones y disputas.
4. Acuerdo operativo y responsabilidades para estos fondos.

El motor exige referencia, proyecto, cliente, constructor, moneda y monto verificados por el proveedor. Rechaza reservas sin cobro, referencias ajenas y liberación sin aprobación o con reclamos abiertos. La clave estable de liberación debe ser respetada por el futuro proveedor para recuperar respuestas perdidas sin repetir transferencias.

Las pruebas usan un proveedor sustituido únicamente en el proyecto de pruebas, sin registrarlo en la aplicación. No acreditan custodia ni conexión bancaria real.

### Integración de ONVO Marketplaces

El backend incorpora un cliente tipado para crear y consultar cuentas conectadas y regenerar el enlace de onboarding. El constructor abre el onboarding alojado por ONVO desde su perfil; ConstruApp conserva únicamente el identificador, estado y fecha de sincronización de la cuenta. El enlace de onboarding no se registra en logs.

La cuenta primaria usa una Secret API Key mantenida exclusivamente en la configuración del servidor. Variables esperadas:

- `Onvo__Marketplace__SecretKey`: llave secreta de la cuenta primaria. Para validación local debe ser `onvo_test_secret_key_...`.
- `Onvo__Marketplace__BaseUrl`: opcional; por defecto `https://api.onvopay.com/v1/`.
- `Onvo__Marketplace__PermitirModoLive`: `false` por defecto. No cambiar a `true` antes de aprobación operativa y contractual.

La comisión enviada al crear la cuenta conectada proviene de `negocio.comision_porcentaje`; si no está configurada o está fuera de 0–100, el onboarding se bloquea. La migración `OnvoMarketplaceConnectedAccounts` agrega la referencia única y el estado. El arranque UAT del 30 de noviembre de 2026 verificó que `ConstruAppDB` estaba al día; no se configuró una llave ONVO ni se hicieron operaciones reales.

### Cobros ONVO existentes

Se conserva el flujo de enlaces existente, con control del cliente de la factura, método habilitado y límite. La confirmación antigua que aceptaba una referencia del navegador sin comprobar el cobro se sustituye por consulta al servidor de ONVO: exige intención exitosa, monto recibido, moneda y metadata.facturaId coincidentes. Si la pasarela no devuelve esa vinculación, se rechaza el registro.

La referencia PaymentIntentId se requiere para esa verificación. Un enlace, una redirección o un clic no acreditan pago ni custodia. El contrato y la propagación de metadata del flujo de enlaces deben verificarse con la cuenta ONVO antes de habilitar su uso real; no se hicieron llamadas de pago con credenciales reales. Coordinarlo con CAPP-49.

Fuentes oficiales consultadas: [marketplaces](https://docs.onvopay.com/payments/marketplaces), [autorización y captura](https://docs.onvopay.com/payments/manual-capture), [intenciones de pago](https://docs.onvopay.com/payments/payment-intents), [eventos](https://docs.onvopay.com/webhooks/events) y [esquema de API](https://docs.onvopay.com/openapi.yaml).

## Configuración y datos

La migración Sprint4Cesar agrega tablas de preferencias, categorías, especialidades, reclamos, revisiones, contenido y custodia, junto con columnas y versiones en entidades existentes. El ambiente UAT usa `ConstruAppDB` en Azure SQL; el inicio de la aplicación comprobó mediante EF Core que no había migraciones pendientes. Existe la copia previa `ConstruAppDB-PreSprint4-20261130`, pero su restauración no se ha ensayado.

Antes de aplicarla sobre datos reales, revisar duplicados de Calificaciones por ProyectoId, EvaluadorId y EvaluadoId: la nueva restricción es única y la migración rechaza duplicados sin eliminarlos. Los portafolios existentes quedan Pendiente con historial JSON válido. Solo se conserva como aprobación una carta previamente aceptada y fechada, asociada a un proyecto Completado; no se aprueban proyectos por inferencia.

La inicialización conserva los valores originales de parámetros existentes. Comisión, límite monetario y plazo de reclamos quedan vacíos hasta configurarlos: no se inventan tarifas ni plazos contractuales. El aviso de inactividad de custodia usa los 15 días definidos en la historia. Los pagos existentes conservan su comisión y los reclamos su vencimiento de creación.

La fábrica de contexto para herramientas de diseño no requiere claves de JWT, correo o pagos. Usa CONSTRUAPP_DESIGN_CONNECTION o un destino local de diseño; para aplicar migraciones, indicar expresamente la conexión del ambiente autorizado.

## Validación y límites

- Suite backend: 196 aprobadas, 0 fallidas y 0 omitidas; incluye regresiones del Sprint 3, mensajería, gestión de conversaciones, auditoría administrativa, revalidación inmediata de permisos y contrato de ONVO Marketplaces.
- Suite E2E restaurada y ejecutada contra Azure UAT: 19 aprobadas, 0 fallidas y 0 omitidas, en 9 min 21 s. Este resultado automatizado no equivale a aceptación UAT humana.
- Recorridos HTTP con SQL Server Express aislado: 62 comprobaciones aprobadas, incluyendo controles de acceso, cierre/rechazo/aprobación, PDF, privacidad, reseñas, reclamos, contenido y portafolios.
- Migración de actualización probada desde RevisionPr19Generaciones en otra base aislada con datos ficticios: aprobaciones conservadas, portafolios pendientes con JSON válido y evaluaciones de cliente protegidas.
- Escalamiento periódico probado con un reclamo ficticio vencido: se marcó Escalado y se generaron avisos para administración.
- PDF abierto, extraído y renderizado; publicación de contenido y actualización del menú comprobadas en navegador.
- Publicación completa de Release aprobada, con aplicación y recursos web incluidos. Modelo EF sin cambios pendientes de migración.
- Ambiente UAT publicado en `https://construapp-uat-cmuri.azurewebsites.net` sobre App Service Linux F1, con identidad administrada para Azure SQL, HTTPS obligatorio, TLS 1.2, HTTP/2, FTPS deshabilitado y health check en `/api/health`.
- Verificación posterior al despliegue: interfaz 200, health 200 con `db: connected` y especificación Swagger 200. Se corrigió el contrato multipart de fotografías que impedía generar Swagger.
- Migración Sprint4Mensajeria generada para conservar por usuario el archivado y la prioridad de cada conversación.
- CAPP-58 revalida las cuentas autenticadas antes de autorización: una desactivación corta la sesión y los cambios de rol o permisos sustituyen los claims del JWT para la solicitud actual.
- El widget de mensajería y los contratos API propios pasan ESLint; el build de producción finaliza correctamente. El lint global conserva deuda previa y diagnósticos adicionales en los componentes incorporados desde `main`; no se declaran resueltos en esta entrega.
- Las dependencias auditadas quedaron sin vulnerabilidades conocidas: se actualizó MailKit a 4.18.2, se fijó System.Security.Cryptography.Pkcs 10.0.15 y se eliminó la referencia obsoleta a SignalR 1.2.11. `npm audit` quedó en 0 vulnerabilidades. El build web conserva únicamente advertencias por tamaño de algunos paquetes.

Las evidencias locales del curso están en `outputs/Sprint4-Implementacion`. Contienen datos ficticios y distinguen las verificaciones repetidas el 30 de noviembre de 2026 de evidencias históricas. El procedimiento operativo del ambiente se documenta en `docs/AZURE_UAT_RUNBOOK.md`. Quedan pendientes la revisión humana del código, los recorridos UAT y la confirmación/integración real de ONVO para CAPP-50.
