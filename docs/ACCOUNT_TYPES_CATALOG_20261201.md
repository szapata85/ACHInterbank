> **Actualización 2026-12-02:** Este documento describe la entrega anterior. Para la semántica vigente de baja lógica, nombres, `isActive`, migración y validación consulte [OPERATIONAL_CATALOG_HARDENING_20261202.md](OPERATIONAL_CATALOG_HARDENING_20261202.md).

# Catálogo persistente de tipos de cuenta — 2026-12-01

## Alcance
`GET /catalog-types/account-types` (JWT autorizado por `CanReadAccountTypes`), lectura de `AccountTypes` vía repositorio EF Core. Contrato `CatalogTypeItemDto` existente: `code` y `name` son cadenas, `description` nullable. La ruta literal tiene prioridad sobre la ruta genérica, cuyo permiso `CanManageAch` no se cambia. POST/PUT/DELETE habilitados mediante las rutas genéricas, con permiso CanManageAch. Véase la actualización CRUD al final de este documento. Se mantienen los valores de `AccountTypeEnum` y no se modifican la codificación NACHA-M ni los modelos transaccionales. No se crean FKs hacia las tablas existentes: el catálogo expone valores de dominio fijos, no sustituye el enum operativo.

| Code | Name |
|---|---|
| 1 | Cuenta corriente |
| 2 | Cuenta de ahorros |
| 3 | Depósito electrónico |

## Aplicación local
Extraer el ZIP completo en un directorio nuevo. Conservar la configuración local de secretos fuera del ZIP. En la raíz de la solución, con SDK indicado en `global.json`:

```powershell
dotnet tool restore
dotnet build ACHInterbank.sln
dotnet test tests/Cfa.ACHInterbank.Tests --filter FullyQualifiedName~AccountTypesCatalogTests
dotnet test tests/Cfa.ACHInterbank.Tests --filter FullyQualifiedName~OpenApiDocumentGenerationTests
```

Configurar únicamente una cadena de conexión de ambiente local/pruebas en las variables de entorno de la factoría existente (`ConnectionStrings__SqlConnection` o `ConnectionStrings__PostgresConnection`); no utilizar una conexión productiva. Ejecutar según proveedor (PowerShell):

```powershell
$env:Database__Provider = 'SqlServer'
dotnet ef migrations script --idempotent --project src/Cfa.ACHInterbank.Persistence.Migrations.SqlServer --startup-project src/Cfa.ACHInterbank.Api --context AchDbContext --output account-types-sqlserver.sql
dotnet ef database update --project src/Cfa.ACHInterbank.Persistence.Migrations.SqlServer --startup-project src/Cfa.ACHInterbank.Api --context AchDbContext
```

```powershell
$env:Database__Provider = 'Postgres'
dotnet ef migrations script --idempotent --project src/Cfa.ACHInterbank.Persistence --startup-project src/Cfa.ACHInterbank.Api --context AchDbContext --output account-types-postgres.sql
dotnet ef database update --project src/Cfa.ACHInterbank.Persistence --startup-project src/Cfa.ACHInterbank.Api --context AchDbContext
```

Revisar migraciones pendientes y el SQL antes de aplicarlas. La migración `20261201153000_AddAccountTypeCatalog` crea e inserta los datos en ambos proveedores. No requiere `Database:ApplySeed=true`, porque utiliza `HasData` y `InsertData` versionados. Al revertir la migración se elimina únicamente la tabla nueva. Si se usan migraciones automáticas al arranque, seguir `GUIA_MIGRACIONES_IIS_DESDE_APPSETTINGS_20261119.md` en un ambiente controlado.

Verificación SQL Server: `SELECT Code, Name, Description FROM AccountTypes ORDER BY Code;`. PostgreSQL: `SELECT "Code", "Name", "Description" FROM "AccountTypes" ORDER BY "Code";`. Confirmar tres registros, y la migración en `__EFMigrationsHistory`.

Prueba HTTP: `GET /catalog-types/account-types` con JWT autorizado. Esperar 200 y los tres registros. Sin JWT, 401; sin permiso, 403. Verificar también las operaciones CRUD con los permisos correspondientes y los casos de conflicto descritos al final.

## Estado de validación
Cambios realizados sobre el ZIP aportado. Migraciones y snapshots editados manualmente siguiendo el modelo existente, no generados con EF CLI. Este entorno no dispone del SDK .NET 10, por lo que no se ejecutaron compilación, pruebas, migraciones, OpenAPI ni base de datos. Deben validarse en el ambiente local antes de desplegar. No se modificó la base de datos real. La entrega contiene el proyecto completo de código fuente. No incluye .env con credenciales, logs, cachés de IDE, bin/obj, node_modules ni dist regenerables.

## Integración SPA
Tres pantallas consultan `GET /catalog-types/account-types` a través de `CatalogTypesApiService` y `ApiService`, respetando URL base e interceptores existentes: creación de transacciones (incluidas prenotificaciones), registro de cuentas de terceros y restricciones operativas. El componente local `AccountTypesCatalogService` convierte los códigos a números, valida que coincidan con el enum, usa los nombres de base de datos y permite reintentar. No hay fallback de etiquetas en los selectores. Se aceptan subconjuntos válidos y se bloquea el envío de códigos ausentes. Ante error no se permiten guardados que dependan del catálogo. Se conserva el default operativo de corriente, el significado de null (herencia) y [] (DENY explícito), y el payload numérico. Los listados pueden mostrar el código si todavía no se ha cargado su nombre.

La política `CanReadAccountTypes` acepta cualquiera de `CanReadAch`, `CanManageAch`, `Transactions.Read`, `Transactions.Create`, `OperationalRestrictions.Read`, `OperationalRestrictions.Manage`. No concede permisos adicionales de escritura ni cambia los demás catálogos.

```powershell
cd web/ach-interbank-ui
npm ci
npm run build
npm test -- --watch=false --browsers=ChromeHeadless --include=src/app/core/services/account-types-catalog.service.spec.ts --include=src/app/features/transactions/components/transaction-create/transaction-create.component.spec.ts --include=src/app/features/customers/third-party-administration/third-party-admin-detail.component.spec.ts --include=src/app/features/operational-restrictions/operational-restrictions.component.spec.ts
```

Verificación manual en ambiente local: aplicar migración, arrancar API y SPA, autenticarse con los permisos correspondientes y abrir las tres pantallas. En DevTools Network comprobar GET 200, los nombres devueltos por la API y códigos numéricos en los POST correspondientes. Simular error 503 y verificar el mensaje, reintento y bloqueo de guardado. Para verificar origen real de nombres, modificar temporalmente una etiqueta en la tabla de una base de pruebas y recargar la pantalla; restaurar el valor después. Confirmar que las reglas de herencia y DENY no se alteran.

Validación de esta entrega: no hay SDK .NET ni dependencias Angular disponibles. `npm ci --offline` falló por dependencias no cacheadas, y `npm ping` falló por DNS (`EAI_AGAIN`). Se verificó la sintaxis de los ocho archivos TypeScript modificados o nuevos con el compilador TypeScript disponible (sin análisis de tipos ni compilador Angular). No se ejecutaron compilaciones ni pruebas de integración reales; la certificación de runtime sigue pendiente.


## Actualización: CRUD administrativo de AccountTypes

Entrega sobre `ACHInterbank_Proyecto_Completo_TransactionTypes.zip`. Se conservan los dos catálogos, migraciones y seeds existentes de EF. No se requiere una migración adicional: no se alteró el esquema. El seeder central de navegación incorpora `/catalogs/account-types`, label `Tipos de cuenta`, icono `account_balance_wallet`, orden 110, activo y exacto, bajo Catálogos. En nuevas entradas conserva el mismo sobre de autorización Admin/ACH.Operator + CanManageAch. El SPA registra la ruta con permissionGuard y también incluye la opción en la página de catálogos.

| Método | Ruta | Permiso | Resultado esperado |
|---|---|---|---|
| GET | /catalog-types/account-types | CanReadAccountTypes | 200 |
| POST | /catalog-types/account-types | CanManageAch | 200 |
| PUT | /catalog-types/account-types/{code} | CanManageAch | 200 |
| DELETE | /catalog-types/account-types/{code} | CanManageAch | 204 |

Código canónico 1–3, inmutable, nombre obligatorio (100 caracteres), descripción opcional (200). Duplicado o eliminación de un registro referenciado: 409; código inválido: 400; registro ausente en PUT/DELETE: 404. Ejemplo de PUT en `/catalog-types/account-types/2`: `{"code":"2","name":"Cuenta de ahorros","description":"Descripción administrativa"}`. POST permite recuperar un código válido previamente ausente, no agregar tipos operativos nuevos.

El repositorio bloquea eliminaciones si existen cuentas de terceros, restricciones operativas que contienen el tipo (incluidas históricas) o transacciones con códigos NACHA ordinarios asociados en la taxonomía existente. Si hay transacciones con códigos no clasificables por esa taxonomía, rechaza la eliminación por precaución. Los seeds de restricciones pueden referenciar los tres tipos, por lo que en una instalación inicializada pueden estar bloqueadas todas las eliminaciones. No se modifican restricciones, reglas NACHA, publicaciones ni registros financieros. Es una protección de aplicación, sin FK ni garantía de concurrencia; el catálogo no sustituye las validaciones del dominio en otros canales de creación. No usar DELETE como mecanismo de deshabilitación financiera.

El SPA administrativo reutiliza CatalogTypesAdminComponent y CatalogTypesApiService, con formulario, búsqueda, edición, confirmación de borrado y manejo de errores. Los consumidores transaccionales aceptan subconjuntos válidos, bloquean selección ausente y catálogo vacío, conservan códigos numéricos y no sustituyen una selección por otro tipo. El editor de restricciones impide guardar una selección explícita que contenga un código ausente; null y [] conservan su significado. Recargar la pantalla para obtener cambios efectuados por otros usuarios.

### Actualización del menú en instalaciones existentes (CMD)

Aplicar migraciones pendientes en una base local/pruebas (ver comandos anteriores), ejecutar el seeder de navegación mediante el flujo de mantenimiento existente (`POST /Maintenance/seed` con permiso correspondiente, o `Database:ApplySeed=true` al arrancar de manera controlada), restaurar configuración y volver a iniciar sesión en el SPA. El seed general también ejecuta otros seeders existentes: revisar sus efectos y usar respaldo/ambiente de pruebas. La migración original `20261201153000_AddAccountTypeCatalog` contiene los tres registros iniciales; no se reinsertan ni sobrescriben registros administrativos mediante un nuevo seed de datos. El seed de menú sí es idempotente para entradas creadas por el reconciliador.

### Verificación de esta actualización

```cmd
dotnet build ACHInterbank.sln -c Release
dotnet test tests/Cfa.ACHInterbank.Tests/Cfa.ACHInterbank.Tests.csproj -c Release --filter "FullyQualifiedName~AccountTypesCatalogTests|FullyQualifiedName~TransactionTypesCatalogTests|FullyQualifiedName~NavigationMenuNav210BCatalogsCoverageTests|FullyQualifiedName~OpenApiDocumentGenerationTests"
cd web\ach-interbank-ui
npm ci
npm run build
npm test -- --watch=false --browsers=ChromeHeadless --include=src/app/core/services/account-types-catalog.service.spec.ts --include=src/app/features/catalogs/components/catalogs-material-ux.component.spec.ts --include=src/app/features/operational-restrictions/operational-restrictions.component.spec.ts --include=src/app/features/transactions/components/transaction-create/transaction-create.component.spec.ts --include=src/app/features/customers/third-party-administration/third-party-admin-detail.component.spec.ts
```

Comprobar navegación, permisos de lectura/escritura, GET/POST/PUT/DELETE y persistencia; intentar borrar un tipo referenciado y verificar 409. Para probar eliminación y restauración usar una base de pruebas sin referencias, no eliminar reglas financieras para forzar éxito. Verificar el selector con respuesta parcial, vacía y errores; ejecutar seed dos veces y verificar que no se duplica el menú. No se ejecutaron .NET, Angular completo ni pruebas en este entorno; validación estática y empaquetado únicamente. No se aplicó ningún cambio a una base real.
