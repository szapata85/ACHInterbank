# ACH Interbank

ACH Interbank es la solución para procesamiento operativo de transferencias interbancarias ACH Colombia y CENIT. El repositorio contiene backend .NET 10, persistencia EF Core para PostgreSQL/SQL Server, SPA Angular, pruebas, migraciones y documentación normativa/operativa.


## Docker SQL Server local sin PowerShell

Para el stack Docker SQL Server, use `docker-ach.cmd` desde CMD (o `dotnet run --project tools/AchInterbank.DockerCli -- <accion>` desde cualquier terminal). La configuracion se centraliza en `appsettings.json`; para Docker SQL Server local configure alli la cadena SQL, sin versionar contraseñas. Instrucciones completas en [README-Docker-Sin-PowerShell.md](README-Docker-Sin-PowerShell.md). Los scripts PowerShell históricos no son necesarios para este flujo.

### Redespliegue local con respaldo

Con Git, .NET SDK 10, Docker Compose, Buildx y un stack local existente con SQL Server Developer, ejecute `docker-ach.cmd redeploy` desde CMD. También puede ejecutar `powershell -NoProfile -File scripts\redeploy.ps1` en Windows o `bash scripts/redeploy.sh` en Linux. El ejecutor usa la configuración local que ya utiliza el stack. Para JWT acepta `ACH_JWT_SECRET` del entorno o el valor configurado en `appsettings.json`.

El comando genera un respaldo SQL de solo copia con checksum, ejecuta `RESTORE VERIFYONLY` y compara el SHA-256 de la copia del host. Guardará el respaldo, las etiquetas de las imágenes anteriores y el historial EF en `ACHInterbank-backups` dentro de los datos de aplicación del usuario, cuya ruta muestra al comenzar. El subdirectorio de cada ejecución tiene acceso restringido al usuario del sistema operativo.

El ejecutor construye API y SPA sin caché a partir de los archivos actuales del checkout. El contexto temporal excluye el archivo local de configuración y la API lo recibe por el montaje de Compose. Tras compilar ambos componentes, el ejecutor retira el stack con `down --remove-orphans`, conserva el volumen, recrea SQL Server con la versión activa, y espera a que arranque la API con las migraciones EF y sus seeders. Comprueba el historial de migraciones y la integridad SQL antes de levantar la SPA y comprobar su conectividad. Cualquier etapa fallida devuelve un código distinto de cero.

Para volver a las imágenes anteriores, suministre las variables de entorno de su configuración local de forma privada y use el archivo `rollback.compose.yml` guardado con el respaldo.

```cmd
docker compose -p achinterbank -f docker-compose.yml -f "<carpeta-del-respaldo>\rollback.compose.yml" up -d --wait --no-build --pull never --force-recreate
```

Compruebe primero la compatibilidad de las imágenes anteriores con el historial EF actual. Si cambió el esquema y las imágenes anteriores requieren la base previa, valide el respaldo restaurándolo en una instancia SQL local aislada. Coordine el reemplazo de la base activa y preserve los datos generados desde el respaldo antes de efectuar ese cambio.

## Arranque local desde Visual Studio 2026

La configuracion de la API, tanto para Visual Studio como para IIS, esta centralizada en `src/Cfa.ACHInterbank.Api/appsettings.json`:

```json
"ConnectionStrings": {
  "PostgresConnection": "",
  "SqlConnection": ""
}
```

`Database:Provider` determina cuál de las dos se usa. Si está en `SqlServer`, `SqlConnection` debe contener una cadena válida; si está en `Postgres`, debe existir `PostgresConnection`. Puede editar el JSON manualmente o usar:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\configure-visualstudio-development.ps1
```

El helper escribe la cadena seleccionada directamente en el unico `appsettings.json`; no usa .NET User Secrets. Si desea que además levante el SQL Server Docker del proyecto, use `-StartDocker`. **No versionar contraseñas reales en Git.** Consulte `docs/BUILD_AND_TROUBLESHOOTING.md` para SQL Server, autenticación integrada y PostgreSQL.


## Estado actual

**Entrega completa SOAP-MAP-SAFE-001 (I01–I06):** proyecto integrado sin parches. Leer `docs/CFA_SOAP_MAPPING_HARDENING_2026-11-01/ENTREGA_PROYECTO_COMPLETO_I06.md`, `CIERRE_TECNICO_I06.md`, `INVENTARIO_CAMPOS_SOAP_I06.md`, `PLAN_INCREMENTAL.md` y `MEMORY_STATE.md`. I06 no cambia código: consolida verificaciones y deuda. Grafo de solución 7/7 y P8.1 estáticos PASS; .NET no disponible, P8.3 no terminó por timeout. **`next_increment=I07` sujeto a prerrequisitos**, sin UAT/Live ni cutover. **Atencion:** el unico `appsettings.json` contiene `Live` para los dos SOAP monetarios. No usar endpoints reales sin autorizacion; las integraciones requieren configuracion y validacion operativa.


Para el frente ACH Colombia FASE 1–8, el estado del paquete actual es **IMPLEMENTACIÓN COMPLETADA / VALIDACIÓN EJECUTABLE FINAL PENDIENTE**. El harness integral controlado de FASE 8 está preparado, pero en el host de preparación no pudieron ejecutarse build/tests .NET, Docker E2E ni la validación frontend completa. Esto **no** significa producción lista, homologación con ACH Colombia, UAT aprobada, aceptación de usuario ni salida a producción.

El resumen para continuar sin reconstruir toda la historia está en `docs/ACH_COLOMBIA_INTERNAL_CLOSURE.md`. El estado general se consolida en `docs/CURRENT_PROJECT_STATUS.md` y `MEMORY.md`; la clasificación de pendientes propios, externos y UAT está en `docs/PENDING_WORK_CLASSIFICATION.md`.

El programa **NACHA-CONFIG-UX-001** quedó **CLOSED** en UX6 con `NEXT_ALLOWED_PHASE=NONE`. La parametrización NACHA-M conserva motor/goldens/migraciones intactos y cierra el endurecimiento de accesibilidad, Angular Material, branding dinámico, navegación, estados, protección de `PUBLICADO`, publicación fail-closed y aislamiento ACH/CENIT. Los gates Angular/Playwright/.NET no ejecutables en este host están documentados como `NOT_RUN_ENVIRONMENT`, no como PASS; ver `docs/NACHA_CONFIG_UX_IMPLEMENTATION_PACKAGE_2026-10-11/NACHA_CONFIG_UX_STATE.md`.

**No interpretar el repositorio como RELEASE_READY/GO productivo.** La interoperabilidad externa CENIT Gateway/PO, la homologación MFT/SFTP de ACH Colombia y la certificación UAT/release del artefacto exacto siguen siendo dependencias separadas.

## Requisitos de desarrollo

- .NET SDK **10.0.402** o parche compatible según `global.json`.
- Visual Studio 2026 con workload de ASP.NET/.NET y soporte .NET 10, o CLI `dotnet`.
- Node.js **24.21.0 LTS** y npm **12.1.0** para `web/ach-interbank-ui` (mismos niveles fijados en Docker/CI).
- PostgreSQL o SQL Server según el perfil de ejecución.

Ver `docs/BUILD_AND_TROUBLESHOOTING.md` antes del primer restore.

## Estructura principal

| Ruta | Propósito |
|---|---|
| `ACHInterbank.sln` | Solución principal .NET. |
| `src/Cfa.ACHInterbank.Api` | API ASP.NET Core. |
| `src/Cfa.ACHInterbank.Application` | Casos de uso, contratos y reglas de aplicación. |
| `src/Cfa.ACHInterbank.Domain` | Entidades y modelos de dominio. |
| `src/Cfa.ACHInterbank.Persistence` | DbContext, repositorios, servicios y migraciones PostgreSQL. |
| `src/Cfa.ACHInterbank.Persistence.Migrations.SqlServer` | **Proyecto de migraciones SQL Server; debe permanecer cargado en la solución.** |
| `src/Cfa.ACHInterbank.External` | Adaptadores e integraciones externas. |
| `tests/Cfa.ACHInterbank.Tests` | Pruebas automatizadas backend. |
| `web/ach-interbank-ui` | SPA Angular. |
| `docs/normativa` | Copias de trabajo de fuentes normativas y matrices de trazabilidad. |
| `docs/uat` | Planes, evidencias y material UAT. |
| `docs/operations` | Runbooks y evidencia operativa. |
| `docs/go-live-readiness` | Material histórico/de readiness; contrastar siempre con el estado vigente. |

## Despliegue opcional sin Docker (Windows Server + IIS)

ACHInterbank puede publicar **Angular + API ASP.NET Core 10 + Quartz.NET** en un solo sitio IIS. El instalador de carpeta se genera desde Windows con `scripts\iis\publish-iis.cmd`; requiere .NET SDK 10 y Node/npm **solo en la maquina de build**. El publicador IIS habilita Angular desde `wwwroot` con `SpaHosting:Enabled=true` en el `appsettings.json` publicado, sin variables de entorno. En el codigo fuente la SPA continua desactivada por defecto para Docker; `Database:ApplyMigrations=true` se configura directamente en `appsettings.json`.

Requisitos, publicacion, SQL Server/migraciones Quartz y pruebas de recuperacion: **`docs/deployment/IIS_WINDOWS_SERVER.md`**. Es una alternativa de infraestructura, no una afirmacion de recuperacion financiera exactly-once ni una certificacion de produccion.

## Validación previa al restore

Antes de abrir o restaurar la solución, se puede verificar la integridad del grafo de proyectos sin NuGet ni `dotnet`:

```powershell
python scripts/validate-solution-projects.py
```

El resultado esperado es:

```text
SOLUTION GRAPH: OK
  solution projects: 7
  disk projects:     7
  project references: all targets exist and are loaded by the solution
```

Este control evita la regresión que produjo `NU1105` al existir `Cfa.ACHInterbank.Persistence.Migrations.SqlServer.csproj` en disco y estar referenciado por la API, pero no estar incluido en `ACHInterbank.sln`.

## Restore, build y pruebas backend

Con Visual Studio cerrado, si vienes de una copia anterior o tienes errores de restore persistentes:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\repair-visualstudio-restore.ps1
```

O manualmente:

```powershell
python scripts/validate-solution-projects.py
dotnet restore ACHInterbank.sln
dotnet build ACHInterbank.sln -c Release
dotnet test tests/Cfa.ACHInterbank.Tests/Cfa.ACHInterbank.Tests.csproj -c Release --no-build
```

Las migraciones EF Core solo deben aplicarse en ambientes autorizados, con el proveedor correcto, respaldo y procedimiento operativo aprobado.

## SPA Angular

```powershell
cd web/ach-interbank-ui
npm ci
npm run build
npm test -- --watch=false --browsers=ChromeHeadless
```

## Fuentes normativas vigentes en este baseline

- ACH Colombia: Manual de Servicio Transferencias Interbancarias **V35, abril de 2026**.
- CENIT: Manual de Especificaciones Formato NACHA-M, **7 de mayo de 2026**, más DSP-152/Anexo 2 y anexos aplicables.
- V32 se conserva solo como histórico cuando una prueba o compatibilidad explícita lo requiere.
- V36 no se adopta como autoridad de implementación hasta una decisión posterior explícita.

La integridad de las copias normativas se documenta en `docs/normativa/SOURCE_MANIFEST.md`.

## Documentación canónica para continuar el proyecto

1. `docs/CURRENT_PROJECT_STATUS.md` — auditoría consolidada código vs. fuentes y backlog vigente.
2. `docs/ACH_COLOMBIA_INTERNAL_CLOSURE.md` — handoff corto FASE 1–9 y control final pendiente.
3. `docs/BUILD_AND_TROUBLESHOOTING.md` — restore/build/NU1105 y recuperación de Visual Studio.
4. `docs/DOCUMENTATION_INDEX.md` — índice reducido de documentación vigente vs. histórica.
5. `MEMORY.md` — decisiones durables y estado técnico aceptado.
6. `AGENTS.md` — instrucciones permanentes para agentes de desarrollo.

Los documentos históricos bajo `docs/` siguen siendo evidencia útil, pero no deben usarse aisladamente para inferir el estado actual.

### Visual Studio 2026 quick start database

For the `Development` profile, the API uses SQL Server LocalDB through `ConnectionStrings:SqlConnection` and applies EF Core migrations automatically. This lets the API start directly from Visual Studio without first storing a database password in the repository. If you prefer the SQL Server 2025 Docker runtime, replace that one development connection string with your Docker `sa` connection and password.

## Programa de administración de terceros y cuentas — TPA-GOV-001

El paquete incluye un programa incremental para evolucionar `CustomerThirdParty` hacia **master data genérico** cliente → tercero → cuentas, **preservando el onboarding silencioso existente en creación individual y masiva de transacciones**. El onboarding es independiente de ACH Colombia/CENIT; la cámara aparece después, únicamente en elegibilidad y validaciones operativas. El programa mantiene la resolución automática de prenotificaciones y usa branch-by-abstraction para evitar un corte big bang.

Inicio: `docs/ai/third-party-accounts/START_HERE.md`. La primera fase permitida es **TPA0 (characterization/baseline únicamente)**. El prompt optimizado para ChatGPT modo Chat está en `docs/ai/third-party-accounts/MASTER_PROMPT_CHATGPT.md`.


## CFA SOAP UX + Mapping dinámico — programa incremental

La implementación del rediseño de administración CFA y del mapping SOAP versionado para `Proc_Contrapartidas`, `Proc_Transacciones` y `RegistrarRespuestaTransaccion` está definida en:

`docs/CFA_SOAP_UX_MAPPING_IMPLEMENTATION_PACKAGE_2026-10-12/`

Para una conversación nueva de ChatGPT use el prompt mínimo de `CHATGPT_MICRO_START.md`. El estado canónico `MEMORY_STATE.md` indica el único `next_micro_prompt` permitido, de modo que cada conversación ejecute un cambio pequeño y verificable.

## SOAP-MAP-SAFE-001 — I07-A (preparación de UAT)

El proyecto integral contiene I01–I06 y la preparación **I07-A**, sin ejecución en banco ni habilitación Live. Inicio para la etapa oficial: `docs/CFA_SOAP_MAPPING_HARDENING_2026-11-01/I07A_PREPARACION_UAT_SOAP.md`; casos y riesgos en `I07A_MATRIZ_CASOS_SOAP.md` e `I07A_EVIDENCIA_Y_BLOQUEOS.md`. Un preflight **exclusivamente estático** está disponible en `scripts/uat/i07a-soap-safe-preflight.cmd` para Windows CMD. El siguiente paso condicional es I07-B (UAT oficial); **no** se considera UAT_READY.
