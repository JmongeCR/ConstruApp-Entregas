# Checklist de despliegue — Sprint 4

## Antes

- [ ] PR revisado y aprobado; rama actualizada con `main`.
- [ ] Respaldo o punto de restauración de Azure SQL confirmado.
- [ ] Duplicados de calificaciones revisados antes de crear la restricción única.
- [ ] Migraciones ensayadas en una copia aislada con datos representativos.
- [ ] Configuración contractual validada: comisión, límites, métodos de pago y plazo de reclamos.
- [ ] Secreto ONVO de prueba almacenado en configuración segura; nunca en Git, logs o capturas.
- [ ] `Onvo__Marketplace__PermitirModoLive=false`.

## Ejecución

- [ ] Aplicar `Sprint4Cesar`.
- [ ] Aplicar `Sprint4Mensajeria`.
- [ ] Aplicar `OnvoMarketplaceConnectedAccounts`.
- [ ] Publicar API y frontend del mismo commit.
- [ ] Verificar health check, autenticación, autorización y conectividad con Azure SQL.

## Después

- [ ] Ejecutar smoke tests de cliente, constructor, proveedor y administrador.
- [ ] Confirmar auditoría, avisos y tareas periódicas.
- [ ] Ejecutar UAT y registrar aceptación.
- [ ] Revisar logs sin secretos ni datos sensibles.
- [ ] Confirmar plan de reversa y conservar el punto de restauración hasta cerrar UAT.

No habilitar dinero real ni custodia con una llave live hasta contar con aprobación contractual, operativa y técnica.
