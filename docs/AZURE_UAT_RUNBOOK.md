# ConstruApp — runbook del ambiente UAT en Azure

## Recursos

| Recurso | Valor |
| --- | --- |
| Grupo de recursos | `admin` |
| App Service Plan | `asp-construapp-uat` (Linux F1) |
| Web App | `construapp-uat-cmuri` |
| URL | `https://construapp-uat-cmuri.azurewebsites.net` |
| Azure SQL Server | `ckmecr-admin-server` |
| Base de datos | `ConstruAppDB` |
| Copia previa | `ConstruAppDB-PreSprint4-20261130` |

La Web App usa identidad administrada. El usuario externo `construapp-uat-cmuri` tiene `db_owner` en UAT porque la aplicación ejecuta migraciones EF Core durante el arranque. No se almacena una contraseña SQL. Revisar y reducir este permiso antes de considerar un ambiente productivo.

## Configuración

La configuración de App Service contiene los nombres siguientes. No registrar sus valores sensibles en el repositorio:

- `ASPNETCORE_ENVIRONMENT`
- `CONNECTION_STRING`
- `JWT_SECRET_KEY`
- `SCM_DO_BUILD_DURING_DEPLOYMENT`

ONVO, correo e inteligencia artificial no tienen credenciales productivas configuradas en UAT. Sus recorridos reales no se consideran aprobados.

Controles activos: HTTPS obligatorio, TLS mínimo 1.2, HTTP/2, FTPS deshabilitado, logging al sistema de archivos y health check `/api/health`.

## Compilación y publicación

1. Compilar el frontend con `VITE_API_URL=/api`.
2. Publicar `ConstruApp.API` en Release e incluir el contenido de `ConstruApp.Web/dist` en `wwwroot`.
3. Comprimir el contenido de la carpeta publicada en la raíz del ZIP.
4. Publicar el ZIP con `az webapp deploy` y reiniciar la aplicación.
5. No declarar el despliegue correcto hasta completar los controles posteriores.

El `Dockerfile` también contiene etapas separadas para construir el frontend y publicar la API sin ejecutar npm dos veces.

## Verificación posterior

Comprobar en este orden:

1. `GET /api/health`: HTTP 200, `status: ok` y `db: connected`.
2. `GET /`: HTTP 200 y documento HTML de la aplicación.
3. `GET /swagger/v1/swagger.json`: HTTP 200 y especificación JSON.
4. Ejecutar los recorridos UAT por rol y registrar responsable, fecha y resultado. Los tres controles técnicos anteriores no sustituyen esta aceptación.

## Fallos y recuperación

- Si el health check no conecta a SQL, revisar el estado serverless de `ConstruAppDB`, la identidad administrada y los logs antes de cambiar credenciales o firewall.
- Si el proceso no inicia, detener el despliegue y revisar StartupLogs y los logs de aplicación. No repetir migraciones manuales sin identificar primero el estado de `__EFMigrationsHistory`.
- Para una regresión solo de código, volver a publicar el último ZIP conocido como correcto, siempre que el esquema siga siendo compatible.
- Si una migración altera datos de forma incompatible, detener la Web App y evaluar la copia `ConstruAppDB-PreSprint4-20261130`. La restauración no ha sido ensayada y no debe describirse como recuperación garantizada.
- No borrar la base actual ni intercambiar nombres hasta que el equipo confirme el alcance, el punto de recuperación y una verificación posterior.

## Limitaciones del plan

El plan F1 puede entrar en reposo y tener un primer arranque lento. Es adecuado para revisión académica y UAT ocasional, no para disponibilidad productiva ni carga sostenida.
