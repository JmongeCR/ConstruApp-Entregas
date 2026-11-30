# Resultados de validación

Fecha: 30 de noviembre de 2026.

| Control | Resultado | Evidencia resumida |
| --- | --- | --- |
| Pruebas backend | Aprobado | 195/195; 0 fallidas; 0 omitidas; duración aproximada 4 s. |
| Compilación API | Aprobado | .NET 10; 0 errores. Persisten advertencias de nulabilidad y variables sin uso anteriores al alcance. |
| Build frontend | Aprobado | 1.901 módulos transformados; build de producción finalizado. |
| Auditoría NuGet | Aprobado | El proyecto de pruebas y sus transitivas no reportan paquetes vulnerables. |
| Auditoría npm | Aprobado | 0 vulnerabilidades tras una corrección compatible, sin actualización forzada de versión mayor. |
| Integridad de diff | Aprobado | `git diff --check` sin espacios inválidos ni marcadores de conflicto. |
| Migración en base aislada | No repetido | No hay SQL Server LocalDB/Express en esta máquina. Se conserva la evidencia histórica, pero no se sustituye por una afirmación nueva. |
| Modelo EF integrado | Aprobado | `has-pending-model-changes` confirmó que no hay cambios de modelo fuera de las migraciones después de integrar `origin/main`. |
| Azure SQL | Pendiente | No se aplicaron migraciones ni se modificaron datos compartidos. |
| ONVO real | Pendiente | No se configuraron secretos ni se hicieron cobros, retenciones o transferencias. |

El build integrado transforma 1.901 módulos. El lint global no es criterio verde todavía: conserva deuda histórica y diagnósticos en componentes traídos desde `main`, aunque se corrigieron los errores de importación/identificadores que bloqueaban el build.

## Dependencias corregidas

- MailKit: 4.10.0 → 4.18.2.
- System.Security.Cryptography.Pkcs: transitiva vulnerable 9.0.4 → referencia explícita 10.0.15.
- Microsoft.AspNetCore.SignalR 1.2.11: referencia eliminada; ASP.NET Core ya aporta el framework compartido.
- Paquetes npm: lockfile actualizado por `npm audit fix`; auditoría resultante en cero.

## Integración con el trabajo del equipo

Se incorporaron los seis commits de `origin/main` publicados el 28 y 29 de noviembre. Los conflictos de administración, auditoría, mensajería, calificaciones, endpoints y snapshot EF se resolvieron conservando los controles de acceso e idempotencia más estrictos. También se corrigió el import inexistente `CheckCircleOutline` que impedía compilar el frontend integrado.

## Comandos de reproducción

```powershell
dotnet restore ConstruApp.Tests/ConstruApp.Tests.csproj --force --no-cache
dotnet build ConstruApp.API/ConstruApp.API.csproj --no-restore -m:1
dotnet test ConstruApp.Tests/ConstruApp.Tests.csproj --no-restore --no-build -m:1
dotnet list ConstruApp.Tests/ConstruApp.Tests.csproj package --vulnerable --include-transitive --no-restore
Set-Location ConstruApp.Web
npm audit --json
npm run build
```
