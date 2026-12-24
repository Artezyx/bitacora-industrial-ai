# Bitácora | Soporte documental de planta

Mesa de ayuda para consultar procedimientos internos, documentar una respuesta con su fuente y abrir incidencias por área. El supervisor publica manuales breves, asigna casos y registra la solución.

![Panel de asistencia con fuentes y una incidencia](docs/panel.png)

## Demostración en tres minutos

1. Entra como Operador. Pregunta `¿Qué hago con un pedido duplicado en el ERP?`. Abre la biblioteca y compara la respuesta con el documento TI-03.
2. Pulsa **Abrir incidencia**. El sistema propone el área de Sistemas a partir de la fuente.
3. Pregunta `¿Dónde está Venus?` para comprobar qué ocurre cuando falta evidencia.
4. Vuelve a entrar como Supervisor, asigna la incidencia y documenta la conciliación de folios. Filtra los casos cerrados y revisa el historial.
5. Publica un procedimiento con código, título, área y texto. Usa una palabra distintiva del título para localizarlo como Operador.

## Recuperación y validación

El motor normaliza acentos, descarta palabras frecuentes y suma tres puntos por término en el título o uno por término en el cuerpo. Selecciona hasta tres documentos con al menos tres puntos. Con cero coincidencias omite la llamada externa. El modo local muestra el procedimiento mejor clasificado.

Con IA habilitada, el sistema envía la pregunta y los fragmentos candidatos. El modelo propone un identificador y una cita. El servidor valida tanto la pertenencia del documento como la presencia literal de la cita, de 30 caracteres o más. Una respuesta mal formada activa la búsqueda local. El identificador cero deriva la consulta a revisión. Verificar el texto no garantiza su pertinencia. El operador decide si escala el caso.

- `GET /api/cases` devuelve metadatos de los últimos 100 registros con sesión iniciada.
- El conector recibe `{"type":"case.assigned","reference":"<uuid>","area":"Sistemas","question":"…","sources":"…"}`. El adaptador externo puede convertir el evento en un ticket de CRM o correo.
- La asignación es por área. La biblioteca es compartida y los procedimientos se agregan sin editar versiones anteriores. La búsqueda está pensada para un catálogo pequeño.

Las pruebas cubren consulta sin coincidencias, validación de citas, descarte de texto inventado, autorización, asignación, notificación, reintento y cierre.

## Inicio local

Requiere el SDK de .NET 10. En Windows abre **Iniciar.cmd** desde la carpeta extraída. También puedes ejecutar desde PowerShell lo siguiente.

```powershell
$env:DOTNET_ENVIRONMENT = "Development"
dotnet run --no-launch-profile --urls http://127.0.0.1:5212
```

Abre [el panel local](http://127.0.0.1:5212). En Linux o macOS usa `DOTNET_ENVIRONMENT=Development dotnet run --no-launch-profile --urls http://127.0.0.1:5212`. El primer inicio descarga dependencias y crea SQLite con datos de demostración. No expongas este modo a la red.

| Perfil local | Contraseña local |
|---|---|
| Operador | demo-Operador |
| Supervisor | demo-Supervisor |

## Configuración opcional

| Variable de entorno | Función |
|---|---|
| ConnectionStrings__Main | Cadena de SQL Server para una base exclusiva, inicialmente vacía. Sustituye SQLite. |
| AI__Key | Clave de API para habilitar el proveedor de IA. Se factura por separado. |
| AI__Model | Identificador del modelo compatible con Chat Completions. Valor inicial gpt-4.1-mini. |
| Bridge__Url | Endpoint POST HTTPS de tu adaptador. HTTP solo en loopback para pruebas. |
| Bridge__Token | Token Bearer de ese adaptador. |
| Access__Operador y Access__Supervisor | Contraseñas distintas, de 14 caracteres o más fuera de desarrollo. |

Mantén los secretos fuera del repositorio. Activa servicios externos únicamente con datos autorizados. El receptor debe deduplicar por la cabecera `Idempotency-Key` y devolver 2xx al aceptar. Si falla la conexión, revisa el sistema receptor y reintenta desde el panel. Se conserva el identificador del evento. El conector define un contrato HTTP que requiere un adaptador para el proveedor elegido.

## Verificación reproducible

Compilación Release y pruebas de navegador ejecutadas en Linux con SQLite. Se probaron el modo local y servicios HTTP simulados, incluido un primer envío 503 seguido por 202 con la misma clave. La prueba genera una captura del panel y verifica el ancho móvil. Para repetirla usa Linux, Python 3.12 y el puerto 5291 libre.

```bash
dotnet publish -c Release -o ../demo
python -m pip install playwright
python -m playwright install --with-deps chromium
python tests/scenario.py ../demo
```

La carpeta .github/workflows contiene la misma verificación para GitHub Actions. La ejecución remota depende de publicar el repositorio y habilitar Actions.

## Despliegue de evaluación en IIS

1. Prepara Windows Server con IIS y el Hosting Bundle de .NET 10. Crea una base exclusiva en SQL Server y configura la conexión cifrada con certificado confiable.
2. Ejecuta `dotnet publish -c Release -o ../sitio-Bitacora`. Comprueba que se generó web.config. Copia el contenido al directorio del sitio.
3. Asigna un grupo de aplicaciones exclusivo en modo **No Managed Code**, permisos mínimos de lectura y un enlace HTTPS. Configura Production, la conexión y ambas contraseñas en el entorno del proceso. Habilita la persistencia protegida de claves de Data Protection.
4. Inicia una sola instancia. El inicio usa EnsureCreated y carga ejemplos si la tabla principal está vacía. Requiere permisos iniciales para crear tablas. Comprueba `GET /health`, el inicio de sesión y el flujo completo en una base de ensayo.

Pendiente de validar en IIS, SQL Server y proveedores reales. Para uso corporativo sustituye las cuentas compartidas por identidad individual, usa migraciones versionadas, retira la carga de ejemplos y define retención, respaldos y monitoreo. El historial actual identifica el perfil, no a una persona.
