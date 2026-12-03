> **Actualización 2026-12-02:** Este documento describe la entrega anterior. Para la semántica vigente de baja lógica, nombres, `isActive`, migración y validación consulte [OPERATIONAL_CATALOG_HARDENING_20261202.md](OPERATIONAL_CATALOG_HARDENING_20261202.md).

# Catálogo de tipos internos de transacción — 2026-12-01

Base: entrega completa `ACHInterbank_Proyecto_Completo_AccountTypes_SPA.zip`. No reemplaza el catálogo de códigos NACHA-M, las políticas regulatorias ni `TransactionTypeEnum`.

## Contrato REST

| Método | Ruta | Permiso | Respuesta exitosa |
|---|---|---|---|
| GET | `/catalog-types/transaction-types` | CanReadTransactionTypes | 200, lista ordenada |
| POST | `/catalog-types/transaction-types` | CanManageAch | 200, registro creado |
| PUT | `/catalog-types/transaction-types/{code}` | CanManageAch | 200, registro actualizado |
| DELETE | `/catalog-types/transaction-types/{code}` | CanManageAch | 204 |

CanReadTransactionTypes acepta CanReadAch, CanManageAch, Transactions.Read o Transactions.Create. Todos requieren autenticación. Las mutaciones reutilizan las rutas genéricas existentes. JSON de creación: `{"code":"5","name":"Devolución","description":null}`; PUT permite editar nombre y descripción, sin cambiar el código. Códigos canónicos 1–5 exclusivamente; 400 ante valores inválidos, 409 ante duplicados o eliminación de un tipo utilizado por transacciones existentes, 404 para actualización/eliminación inexistente. La comprobación de uso consulta AchTransactions antes de borrar; no es una FK ni una garantía de exclusión concurrente. El catálogo es metadato de presentación; no sustituye ni desactiva reglas operativas o códigos en transacciones históricas. La API transaccional conserva su contrato y validaciones previas, sin exigir presencia del registro en este catálogo. No habilita nuevos tipos operativos por configuración. Los cinco códigos están sembrados, por lo que crear sirve para reponer un tipo eliminado que no estaba en uso. Eliminar un tipo permitido puede impedir su selección en el SPA hasta reponerlo. No borrar tipos necesarios para operación.

## Persistencia

Tabla `TransactionTypes`, clave `Code` (string, 5), `Name` (100, requerido), `Description` (200, opcional). EF `HasData` y migración `20261201160000_AddTransactionTypeCatalog` para SQL Server y PostgreSQL (posterior a AccountTypes). Datos: 1 Crédito, 2 Débito, 3 Prenotificación, 4 Reversión, 5 Devolución. Semilla versionada: no sobreescribe cambios administrativos al ejecutar el seeder del menú. Migraciones y snapshots se editaron manualmente; validar contra EF CLI.

## SPA y menú

Administración de parámetros > Catálogos > Tipos de transacción (`/catalogs/transaction-types`). El editor compartido ofrece listado, búsqueda, alta, edición, confirmación de eliminación y errores/reintento; aplica código 1–5. El reconciliador `NavigationInformationArchitectureSeeder` crea la ruta activa con orden 100, icono category, permiso CanManageAch, roles Admin y ACH.Operator (según el patrón de los otros catálogos). El seed es idempotente, preserva autorizaciones preexistentes. La landing de catálogos también muestra el enlace para gestores.

En creación de transacciones, `TransactionTypesCatalogService` consume el GET mediante `CatalogTypesApiService`, convierte los códigos a números y filtra únicamente Débito (2), igual que la regla del formulario preexistente. Prenotificación conserva el booleano `isPrenotification`. Si falta Débito o falla la consulta, muestra el error, permite reintentar y bloquea el envío; no usa etiquetas locales. Los listados históricos y otros selectores no se modificaron.

## Instalación y comprobación local (CMD)

Extraer en directorio nuevo; conservar configuración y secretos locales fuera del ZIP. Configurar la conexión de pruebas correspondiente, no productiva. Ejecutar desde la raíz:

```cmd
dotnet tool restore
dotnet build ACHInterbank.sln -c Release
dotnet test tests\Cfa.ACHInterbank.Tests\Cfa.ACHInterbank.Tests.csproj -c Release --filter "FullyQualifiedName~TransactionTypesCatalogTests|FullyQualifiedName~AccountTypesCatalogTests|FullyQualifiedName~NavigationMenuNav210BCatalogsCoverageTests|FullyQualifiedName~OpenApiDocumentGenerationTests"
```

Para SQL Server:

```cmd
set Database__Provider=SqlServer
dotnet ef database update --project src/Cfa.ACHInterbank.Persistence.Migrations.SqlServer --startup-project src/Cfa.ACHInterbank.Api --context AchDbContext
```

Para PostgreSQL:

```cmd
set Database__Provider=Postgres
dotnet ef database update --project src/Cfa.ACHInterbank.Persistence --startup-project src/Cfa.ACHInterbank.Api --context AchDbContext
```

**Menú:** después de aplicar migración, ejecutar el seed de aplicación en ambiente local: configurar temporalmente `Database:ApplySeed=true` (variable `Database__ApplySeed=true`) y arrancar API, o llamar `POST /Maintenance/seed` con autorización de mantenimiento. Restablecer ApplySeed a false tras completar. Este paso es necesario incluso en una base ya migrada, dado que el menú se reconcilia por runtime seed y no por migración de esquema. Volver a iniciar sesión/recargar menú. Verificar que se ejecuta el reconciliador final sin errores.

```cmd
cd web\ach-interbank-ui
npm ci
npm run build
npm test -- --watch=false --browsers=ChromeHeadless --include=src/app/features/catalogs/components/catalogs-material-ux.component.spec.ts --include=src/app/features/transactions/components/transaction-create/transaction-create.component.spec.ts
```

Pruebas manuales (base local): GET retorna cinco registros inicialmente; confirmar que cuenta autorizada de lectura no puede mutar. Con CanManageAch entrar por menú, modificar temporalmente nombre de Débito, confirmar que el formulario transaccional muestra el nuevo nombre y mantiene valor numérico 2, restaurarlo. Probar CRUD con un tipo no utilizado y reponerlo; intentar duplicado o código 6, comprobar errores. Ejecutar seed de menú dos veces y verificar una sola entrada activa. Simular fallo GET y comprobar bloqueo de envío/reintento. No originar movimientos reales.

## Validación de entrega

Se incluyen pruebas de SQLite, scripts de migración, contratos, menú y Angular. No se ejecutó compilación .NET, compilación Angular, pruebas unitarias ni prueba integral con base real; faltan SDK y dependencias Angular. Se verificó sintaxis de los siete archivos TypeScript nuevos/modificados, coincidencia del bloque TransactionTypeCatalog en ambos snapshots y diseñadores, y presencia de los siete proyectos de código fuente/pruebas en la solución. No está incluido el script validate-solution-projects.py mencionado en AGENTS.md; se comprobó la correspondencia de proyectos directamente. No se aplicó ninguna migración a una base de datos. La entrega requiere verificación local antes de despliegue.
