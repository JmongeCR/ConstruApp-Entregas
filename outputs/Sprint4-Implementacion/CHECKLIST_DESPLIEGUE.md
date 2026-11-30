# Checklist de despliegue — Sprint 4

## Antes

- [ ] PR revisado y aprobado; rama actualizada con `main`.
- [x] Respaldo o punto de restauración de Azure SQL confirmado.
- [x] Duplicados de calificaciones revisados antes de crear la restricción única.
- [x] Migraciones ensayadas en una copia aislada con datos representativos.
- [ ] Configuración contractual validada: comisión, límites, métodos de pago y plazo de reclamos.
- [ ] Secreto ONVO de prueba almacenado en configuración segura; nunca en Git, logs o capturas.
- [ ] `Onvo__Marketplace__PermitirModoLive=false`.

## Ejecución

- [x] Aplicar `Sprint4Cesar`.
- [x] Aplicar `Sprint4Mensajeria`.
- [x] Aplicar `OnvoMarketplaceConnectedAccounts`.
- [x] Publicar API y frontend del mismo corte.
- [x] Verificar conectividad, historial e integridad de Azure SQL.

## Después

- [ ] Ejecutar smoke tests de cliente, constructor, proveedor y administrador.
- [x] Ejecutar smoke técnico de interfaz, health check con SQL y Swagger.
- [ ] Confirmar auditoría, avisos y tareas periódicas.
- [ ] Ejecutar UAT y registrar aceptación.
- [x] Revisar la salida del despliegue sin exponer secretos ni datos sensibles.
- [x] Confirmar plan de reversa y conservar `ConstruAppDB-PreSprint4-20261130` hasta cerrar UAT.

No habilitar dinero real ni custodia con una llave live hasta contar con aprobación contractual, operativa y técnica.
