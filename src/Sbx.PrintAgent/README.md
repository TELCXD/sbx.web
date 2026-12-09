# SBX Print Agent

Agente local de impresión para las cajas de SBX.

Se ejecuta en el PC donde está instalada la impresora térmica y consulta al
servidor por los tickets pendientes. El navegador no se comunica con el agente:
solo la aplicación web encola el trabajo y el agente lo imprime.

```text
Navegador → Servidor (cola de impresión en SQL Server)
Agente    → Servidor (consulta cada 2 s)
Agente    → Impresora térmica (ESC/POS)
```

## Requisitos

- Windows 10/11.
- Impresora térmica instalada (58 mm u 80 mm).
- El servidor web debe estar accesible desde el PC.

## Configuración del servidor

En `appsettings.json` de `Sbx.Web`:

```json
"Printing": {
  "Mode": "Queue",
  "JobExpirationMinutes": 15,
  "MaxAttempts": 3
}
```

- `Mode = Queue` usa la cola central y el agente local.
- `Mode = Server` imprime directamente en el servidor (solo si la impresora
  está instalada en el servidor).
- `JobExpirationMinutes`: los trabajos más viejos se descartan sin imprimir.
- `MaxAttempts`: reintentos antes de marcar el trabajo como fallido.

## Registrar la caja en el servidor

1. Entre a **Configuración → Impresión**.
2. Pulse **Nueva caja**.
3. Escriba el código (por ejemplo `CAJA-01`) y un nombre.
4. Copie la **API Key** que se muestra una sola vez.

La misma pantalla permite editar, activar, desactivar, regenerar la clave,
probar la impresión y eliminar la caja.

## Publicar el agente

Desde la raíz del repositorio:

```powershell
dotnet publish src\Sbx.PrintAgent\Sbx.PrintAgent.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true
```

El resultado queda en:

```text
src\Sbx.PrintAgent\bin\Release\net10.0-windows\win-x64\publish
```

Copie esa carpeta al PC de la caja.

## Instalar en la caja

1. Ejecute `Sbx.PrintAgent.exe`.
2. Abra el icono de la bandeja del sistema.
3. Entre a **Configurar...**.
4. Complete:
   - **Servidor**: por ejemplo `http://sbx.runasp.net`.
   - **Código de caja**: `CAJA-01`.
   - **API Key**: la generada en Configuración → Impresión.
   - **Impresora**: la térmica instalada.
5. Pulse **Probar conexión**.
6. Pulse **Probar impresión**.
7. Active **Iniciar con Windows**.

## Seleccionar la caja en el navegador

En el encabezado de la aplicación hay un selector **Caja**.

- Al elegir una caja, los tickets de esa PC se envían a ese agente.
- Si queda en **Sin asignar**, el trabajo lo toma cualquier agente de la empresa.
- La selección se guarda por navegador/PC.

## Si no imprime

- La venta se guarda igualmente y el ticket queda en la cola.
- Revise el estado en la bandeja del agente: **Conectado** o **Sin conexión**.
- Abra **Abrir carpeta de logs** y revise `agent.log`.
- Verifique que la API Key del agente coincida con la del servidor.
- Verifique que la caja esté activa en Configuración → Impresión.
- Desde **Ventas registradas** puede reimprimir.

Los trabajos se reintentan hasta 3 veces con 30 segundos de espera. Después de
15 minutos sin agente, el trabajo expira y no se imprime.

## Seguridad

- El agente solo hace conexiones salientes al servidor.
- No abre puertos ni requiere reglas de firewall.
- La API Key se guarda en el servidor como hash SHA-256.
- Cada caja tiene su propia clave y puede revocarse o regenerarse.
- En producción se recomienda servir la aplicación por HTTPS.

## Varias cajas

Cada PC instala su propio agente y configura su propio código de caja y clave.
En el navegador de cada PC se selecciona la caja correspondiente.
No hay que abrir puertos ni registrar direcciones IP.
