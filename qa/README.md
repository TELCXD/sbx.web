# QA automatizado — SBX POS

Suite de pruebas de calidad para el POS SBX. Cubre pruebas funcionales y de
interfaz con **Playwright**, pruebas de integración/API con **xUnit +
WebApplicationFactory** y (fase 4) pruebas de carga con **k6**, incluyendo el
circuito **SignalR de Blazor Server**.

## Reglas del entorno

- **Solo entornos de prueba.** La suite usa la base `sbx_qa` en el SQL Server
  local y un tenant QA (900). Nunca usa la base de producción ni el tenant 1.
- La URL de Playwright debe ser `localhost`/`127.0.0.1` (el config lo valida).
- La base de integración debe llamarse `sbx_qa` (la fixture lo valida).
- Las credenciales de prueba no se usan fuera de QA.

## Requisitos

- .NET SDK 10+
- Node.js 20+
- SQL Server local accesible con `sqlcmd`
- k6 (solo para la fase de carga)

## Estructura

```text
qa/
  data/seed-qa.sql           # tenant 900, usuarios, catálogo, caja y datos base
  scripts/reset-qa-db.ps1    # recrea sbx_qa
  scripts/run-qa.ps1         # orquesta todo el pipeline
tests/
  Sbx.E2E/                   # Playwright
  Sbx.IntegrationTests/      # xUnit + WebApplicationFactory
```

## Ejecución

```powershell
# Pipeline completo (build + pruebas .NET + E2E)
pwsh qa/scripts/run-qa.ps1

# Solo .NET
pwsh qa/scripts/run-qa.ps1 -SkipE2E

# Solo E2E (con la app QA ya corriendo en el puerto 5200 y el seed aplicado)
$env:SBX_QA_BASE_URL = 'http://127.0.0.1:5200'
cd tests/Sbx.E2E
npm install
npx playwright install chromium
npx playwright test
```

## Credenciales QA

| Usuario | Contraseña | Rol |
|---|---|---|
| `qa.admin` | `Test123*` | Administrador (acceso total) |
| `qa.cashier` | `Test123*` | Cajero (sin permisos de módulos) |

## Variables de entorno

| Variable | Uso |
|---|---|
| `SBX_QA_CONNECTION` | Cadena de conexión a `sbx_qa` para las pruebas de integración |
| `SBX_QA_BASE_URL` | URL de la app QA para Playwright |
| `QA_ADMIN_USER` / `QA_ADMIN_PASSWORD` | Credenciales del setup de Playwright |

## Cobertura actual (fases 0 y 1)

- .NET: health, página de login, página protegida sin sesión, signout.
- .NET: restablecimiento de empresa (`TenantResetTests`) con el ciclo
  cotización ↔ venta ↔ venta suspendida y conservación de los valores por defecto.
- Playwright: health, login, navegación autenticada a Productos, Ventas,
  Clientes, Inventario y Configuración; cierre de sesión.
- Responsividad: sin desborde horizontal en los módulos principales (móvil).

## Próximas fases

1. Funcional por módulos: ventas, productos, inventario, clientes,
   cotizaciones, notas crédito, caja, configuración y plataforma.
2. Seguridad, accesibilidad y snapshots visuales.
3. Carga con k6: HTTP, WebSocket/SignalR (`/_blazor`) y flujo browser.
4. Etiquetas `@smoke`/`@regression` y corrida programada.
