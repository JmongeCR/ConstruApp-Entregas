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
| Migración desde cero | Aprobado | 18 migraciones aplicadas en una base Azure SQL temporal vacía; 57 tablas y ocho objetos principales de Sprint 4 verificados. |
| Actualización con datos | Aprobado | Restauración de `ConstruAppDB` actualizada de 10 a 20 entradas de historial; 26 usuarios, 23 proyectos y 4 portafolios preservados. |
| Modelo EF integrado | Aprobado | `has-pending-model-changes` confirmó que no hay cambios de modelo fuera de las migraciones después de integrar `origin/main`. |
| Azure SQL | Aprobado | Migraciones aplicadas a `ConstruAppDB`; 20 entradas de historial, datos preservados, cero JSON inválidos, duplicados o violaciones de restricciones. |
| ONVO real | Pendiente | No se configuraron secretos ni se hicieron cobros, retenciones o transferencias. |

El build integrado transforma 1.901 módulos. El lint global no es criterio verde todavía: conserva deuda histórica y diagnósticos en componentes traídos desde `main`, aunque se corrigieron los errores de importación/identificadores que bloqueaban el build.

## Despliegue Azure del 30 de noviembre de 2026

- Se creó y verificó `ConstruAppDB-PreSprint4-20261130` antes de producción.
- La restauración conservó 26 usuarios, 23 proyectos, 4 portafolios y las 10 migraciones previas.
- `ConstruAppDB` pasó de 10 a 20 entradas en `__EFMigrationsHistory`.
- La última migración aplicada es `20261129043545_AddTerminosCondiciones`.
- `DBCC CHECKCONSTRAINTS` no reportó violaciones.
- La regla temporal de firewall `Codex-S4-20261130` fue retirada después de la verificación.
- No se desplegó un binario de aplicación: el grupo de recursos `admin` no contiene Azure Web App ni Container App. El código quedó en el PR #20.
- Las tres bases de ensayo (`ConstruAppDB-S4-UAT-20261130`, `ConstruAppDB-S4-MigrationTest-20261130` y `ConstruAppDB-S4-MigrationTest-20261130-2`) fueron eliminadas tras autorización explícita. Se conservaron únicamente producción y el respaldo previo del Sprint 4.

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
