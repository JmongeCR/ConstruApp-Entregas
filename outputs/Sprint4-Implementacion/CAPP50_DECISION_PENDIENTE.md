# CAPP-50 — decisión pendiente

Jira marca la historia como terminada, pero el criterio de aceptación exige custodia y liberación reales. El código actual bloquea esa operación con 503 de forma intencional y segura.

## Lo implementado

- Contrato de proveedor de custodia y validaciones de negocio.
- Idempotencia, límites, comisión registrada, avisos y bloqueo por reclamos.
- Cuenta primaria de ONVO en servidor.
- Cuenta conectada única por constructor.
- Onboarding alojado y sincronización de estado.
- Bloqueo de llaves live por defecto.

## Lo que falta para aceptación real

1. Confirmación escrita de ONVO sobre retención de fondos durante una obra y liberación posterior.
2. Propiedad y custodia de la cuenta primaria y de la llave secreta de prueba.
3. Definición de reembolsos, disputas, conciliación, comisiones y responsabilidades.
4. Prueba UAT con cuenta de prueba y evidencias de recepción/liberación.

## Decisión requerida

Elegir una de estas rutas:

- Reabrir CAPP-50 hasta completar la custodia real.
- Aceptar formalmente una excepción académica que limite el alcance a onboarding, cuentas conectadas y contrato técnico, dejando la custodia bloqueada.

No se debe presentar el estado interno de una transacción como prueba de fondos retenidos.
