# Corrección acumulativa de catálogos operativos — 2026-12-02

Base: `ACHInterbank_Proyecto_Completo_AccountTypes_CRUD.zip`. Candidato de código fuente, no certificado para producción. Este documento prevalece sobre la semántica de eliminación física descrita en las guías del 1 de diciembre.

## Contrato y decisiones

- `GET /catalog-types/account-types` y `GET /catalog-types/transaction-types` retornan todos los registros con `code`, `name`, `description` e `isActive`. Los consumidores operativos **deben filtrar `isActive == true`**. El SPA conserva las etiquetas históricas, pero no ofrece registros inactivos en altas. Por compatibilidad de análisis con respuestas anteriores, el parser Angular interpreta la ausencia del campo como activa; desplegar API, migración y SPA como una unidad.
- `POST` permite crear un código canónico ausente como activo. Con los seeds completos, los códigos ya existen: duplicado = HTTP 409. No hay códigos arbitrarios. `PUT` permite editar la descripción y, opcionalmente, `isActive`. Código y nombre operativo canónico son inmutables. `DELETE` aplica baja lógica (HTTP 204), es repetible sobre un código existente e inactivo. No elimina transacciones, terceros ni referencias históricas. Para reactivar, `PUT` con `isActive: true` y nombre canónico. Los otros catálogos conservan eliminación física.
- Un tipo con una dependencia activa explícita no puede desactivarse. Se consultan restricciones CFA, políticas internas de tipos y reglas de cámara (para transacción), y listas explícitas de cuentas de restricciones CFA (para cuenta). Se consideran activas incluso las vigencias futuras o ya finalizadas con bandera activa, deliberadamente conservador. Los seeds de políticas pueden hacer que muchos códigos no puedan darse de baja. No se deben desactivar políticas regulatorias para forzar un cambio de catálogo.
- La disponibilidad es una condición adicional para originar; no reemplaza reglas regulatorias, enrutamiento, restricciones, validación de identidad, taxonomía NACHA ni el contrato debit-only de la pantalla CFA. Para prenotificación se exige también el tipo 3 activo. Los procesamientos de devoluciones y retornos internos existentes y el backfill histórico no se someten a la disponibilidad de nuevas altas; el registro de una nueva instrucción sí. Los reintentos individuales idempotentes existentes conservan la precedencia sobre la comprobación de disponibilidad.
- `type` y `accountType` son explícitos para POST individual (`JsonRequired` y validación de enumerado). No se asigna cuenta corriente por omisión. En lotes, el enum ausente queda en 0 y el ítem se rechaza sin convertir toda la solicitud en un error de deserialización. Los formatos de archivo mantienen sus validadores estructurales previos. `transactionExternalId` / `reference` legado no cambia.

## Matriz de cambios de la auditoría

| Hallazgo | Cambio |
| --- | --- |
| A01 | `OperationalCatalogAdmission`: registro individual, masivo, preview, alta manual de terceros, restricciones activas y activación/creación de reglas por cámara. |
| A02 | No hay eliminación física. Dependencias activas explícitas de los catálogos bloquean la baja. |
| A03 | Transacción local para mutaciones de catálogo y altas administrativas; bloqueos compartidos en admisión y exclusivos en mutación sobre la fila del catálogo (`HOLDLOCK/XLOCK` en SQL Server, `FOR SHARE/FOR UPDATE` en PostgreSQL). Los bloqueos se mantienen hasta el commit; bulk revalida si revierte un savepoint y reintenta onboarding. No hay nuevas FKs porque se conserva el código y los campos transaccionales existentes. |
| A04 | Sin valores predeterminados de tipo de cuenta en solicitudes de registro; validación de enums. |
| A05 | `NavigationInformationArchitectureSeeder` repone las asociaciones faltantes de CanManageAch y roles Admin/ACH.Operator únicamente para ambas rutas nuevas, sin reescribir otros enlaces. |
| A06 | Nombres canónicos obligatorios; descripción editable. Migración normaliza nombres anteriores. |
| A07 | Restricciones operativas consulta ambos catálogos; filtros conservan tipos históricos, formularios muestran activos; permisos de lectura correspondientes. |
| A08 | Conflictos de duplicidad, concurrencia y restricciones DB se clasifican específicamente y devuelven 409. Los fallos de infraestructura no se convierten indiscriminadamente en conflictos de negocio. |

## Migración (SQL Server y PostgreSQL)

Nueva migración `20261202180000_OperationalCatalogAvailability`. Mantiene intactas las migraciones anteriores. Agrega `IsActive` a las dos tablas. Los ocho tipos definidos por el dominio mantienen sus códigos; los registros existentes quedan activos y conservan descripción, se normaliza el nombre canónico. Si faltan códigos previamente borrados, se reconstruyen **inactivos**, no se reactivan silenciosamente. Verificar y resolver cualquier código inactivo antes de operar. `Down` elimina las columnas de estado: no puede reconstruir los nombres o ausencias anteriores; hacer copia de seguridad antes de migrar.

Desde CMD en la raíz, seleccionar conexión de pruebas/local, nunca producción:

```cmd
set Database__Provider=SqlServer
dotnet ef database update --project src/Cfa.ACHInterbank.Persistence.Migrations.SqlServer --startup-project src/Cfa.ACHInterbank.Api --context AchDbContext
```

Para PostgreSQL:

```cmd
set Database__Provider=Postgres
dotnet ef database update --project src/Cfa.ACHInterbank.Persistence --startup-project src/Cfa.ACHInterbank.Api --context AchDbContext
```

Verificar ambos catálogos (SQL Server):

```sql
SELECT Code, Name, Description, IsActive FROM AccountTypes ORDER BY Code;
SELECT Code, Name, Description, IsActive FROM TransactionTypes ORDER BY Code;
```

En PostgreSQL usar comillas dobles para identificadores con mayúsculas. Revisar valores inactivos y políticas antes de reactivar. Ejecutar el seed general de menú en ventana de mantenimiento controlada (`POST /Maintenance/seed` con autorización de mantenimiento o `Database:ApplySeed=true` según configuración existente). El seed general ejecuta otros seeders: no ejecutarlo concurrentemente con cambios administrativos/operación. El seed regulatorio sigue siendo una fuente de configuración independiente; no modifica sus reglas para adaptarlas a la disponibilidad del catálogo. Cerrar sesión y entrar nuevamente para recargar navegación.

## Pruebas y liberación

```cmd
dotnet build ACHInterbank.sln -c Release
dotnet test tests/Cfa.ACHInterbank.Tests/Cfa.ACHInterbank.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~Catalog|FullyQualifiedName~AchTransactionNachaTests|FullyQualifiedName~AchBulkTransactionServiceTests|FullyQualifiedName~CfaOperationalTransactionRestrictionAdminServiceTests|FullyQualifiedName~ClearingHouseTransactionRuleServiceTests"
dotnet test tests/Cfa.ACHInterbank.Tests/Cfa.ACHInterbank.Tests.csproj -c Release --no-build
cd web\ach-interbank-ui
npm ci
npm run build
```

Ejecutar además la suite Angular según los scripts del package.json. Desde raíz, `node scripts/validate-operational-catalog-parsers.cjs` verifica funciones puras reales de parseo y compatibilidad, no sustituye pruebas Angular. Resultado obtenido en la preparación de esta entrega: 24/24 checks aislados; 9 archivos TS modificados sin errores sintácticos; 4 bloques de modelo (dos catálogos x dos proveedores) idénticos entre snapshot y diseñador y con seeds correctos.

Prueba integral pendiente en cada motor: (1) migración desde versión anterior con código ausente y nombre no canónico; (2) GET y CRUD de ambos catálogos desde SPA con permisos diferenciados; (3) recuperar enlace de menú borrado con seed; (4) baja de código referenciado por política activa debe responder 409; (5) baja de código sin dependencia activa mantiene historial, reintento individual idéntico conserva ID, nuevas altas rechazadas; (6) lote mixto acepta solo ítems válidos; (7) activar restricción con código inactivo debe rechazarse; (8) dos sesiones: alta individual o masiva frente a baja del mismo código y creación/activación de restricción frente a baja, comprobar que la segunda operación espera y reevalúa estado tras commit; (9) dos POST simultáneos del mismo código ausente: uno crea y otro 409; (10) error de infraestructura no debe reportar falso "registro en uso"; (11) rollback y actualización de los dos motores en un entorno desechable. No simular movimientos monetarios reales.

Limitaciones: SDK .NET 10 y dependencias Angular no instalados en el entorno de generación. No se ejecutó compilación, suite backend/Angular, migraciones reales ni pruebas de locking/concurrencia multi-motor; las nuevas migraciones y snapshots fueron elaborados manualmente. No se agregó una FK hacia los históricos ni se protege contra mutaciones directas por SQL/seed fuera de los servicios; bloquear escrituras directas y ejecutar semillas en ventana controlada. La ejecución de las pruebas de concurrencia y regresión es condición de aprobación. NO-GO productivo hasta obtener evidencia.
