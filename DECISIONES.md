# Registro de decisiones — DS-FS-20261120-gffq
Inicio: 19:01 · Fin de la Parte 1: 19:41 · Fin: 20:02 (hora local, 2026-12-17)

> Nota de proceso: la medición de rendimiento se movió al final por decisión del equipo (tiempo de carga/repeticiones). Aun así quedó ejecutada y descubrió dos defectos reales (D-11, D-12).

## Supuestos
| # | Supuesto | Por qué lo asumí | Qué cambiaría si es falso |
|---|---|---|---|
| S-01 | «Campaña actual» = 2027-03 y la API la recibe en la ruta; una campaña que no existe devuelve 404. | El enunciado solo define esa campaña. | Habría que parametrizar la campaña actual en `GET /asesoras` (hoy `Seed.CampanaActual`). |
| S-02 | La campaña recibe pedidos desde el 9-feb-2027 00:00 hasta el 1-mar-2027 23:59:59 (hora de Colombia, −05:00). Antes de abrir también responde `CAMPANA_CERRADA`. | «Cierra el 1 de marzo» y L27 del incidente muestra cierre a las 23:59:59. | Cambiar fechas en `Seed.Campanas` (migración). |
| S-03 | Orden de validación: 401 → 404 (campaña/asesora) → `CAMPANA_CERRADA` → `ASESORA_SUSPENDIDA` → 422 (forma) → reintento/duplicado → `PEDIDO_MINIMO` → `CUPO_INSUFICIENTE`. | Lo barato y no corregible por la usuaria primero; las reglas de valor necesitan líneas válidas. | Reordenar en `RegistrarPedidoHandler`. |
| S-04 | «Un pedido por campaña» se aplica a pedidos **no anulados**. Para el segundo intento con otra clave se devuelve 409 con código nuevo `PEDIDO_DUPLICADO`. | El contrato solo lista 4 códigos 409, pero un segundo pedido debe rechazarse y distinguirse de «sin cupo» (justo la confusión del incidente). | Si el contrato exige solo 4 códigos, mapear a otro existente o negociar la extensión. |
| S-05 | El «pendiente de pago de campañas anteriores» de 4.1 se siembra como `CupoUtilizado` inicial. | Cupo disponible = asignado − Σ pendientes; el histórico no se modela. | Si hubiera pedidos históricos reales se migrarían como pedidos y se conciliaría. |
| S-06 | El celular y la dirección de la asesora se devuelven en el GET (para confirmar la entrega) pero el documento se enmascara (últimos 3 dígitos). | Ley 1581: solo lo necesario para la finalidad; la pantalla precarga entrega y contacto, no necesita la cédula completa. | Si soporte necesita el documento completo, endpoint/rol aparte. |
| S-07 | La sesión es deslizante: cada petición autenticada devuelve un token nuevo en `X-Token` (vigencia 5 min); la actividad del usuario (teclado/puntero) renueva como mucho 1 vez/min. | «Expira tras 5 min de inactividad» requiere que la actividad extienda la sesión, y no se pueden agregar endpoints. | Con proveedor real de identidad, usar su *refresh*. |
| S-08 | El código de asesora (`A-118230`) no es un dato personal y puede aparecer en rutas/logs; nombre, cédula, celular y dirección sí lo son y no se registran. | Necesario para operar/soportar; no identifica a la persona sin la tabla de asesoras. | Reemplazar por un identificador opaco en logs. |
| S-09 | La existencia en catálogo y el tope de 2 unidades de ayudas se validan solo en el servidor. | El contrato no expone el catálogo y no se debían agregar endpoints. | Con un endpoint de catálogo se espejarían en el cliente. |
| S-10 | El ingreso a la pantalla es un formulario de prueba que pide un token a `/dev/token/{codigo}` (solo Development). | Se pidió «token de prueba» y no integrar autenticación real. | Reemplazar por el flujo del proveedor de identidad. |

## Decisiones
### D-01 Stack: .NET 9 minimal API + SQL Server (Docker) + Angular 20
- **Tema:** stack
- **Contexto:** stack elegido por la persona candidata; hay que defenderlo.
- **Alternativas consideradas:** Node/Fastify + SQLite/React (validación compartida, menos ceremonia); Spring Boot.
- **Decisión:** .NET 9 (LTS en uso; el SDK 11 está instalado pero se fijó 9 con `global.json` para reproducibilidad), SQL Server 2022 en contenedor, Angular 20 standalone con formularios reactivos.
- **Por qué:** SQL Server es el motor del contexto (el incidente es de índices y bloqueos de este tipo de motor); minimal API reduce ceremonia; Angular reactive forms facilita errores por campo y accesibilidad.
- **Consecuencias y trade-offs:** dos lenguajes → las reglas de validación se duplican (D-14); se mitigó con los mismos códigos de error en ambos lados y pruebas.
- **Dónde se ve:** `NaturalAndina.sln`, `global.json`, `web/`.

### D-02 SQL Server en Docker para desarrollo y pruebas
- **Tema:** operación
- **Contexto:** las pruebas de concurrencia y de plan de ejecución necesitan el motor real.
- **Alternativas consideradas:** LocalDB (solo Windows, distinto del motor de producción); SQLite/InMemory (no reproducen bloqueos, índices únicos filtrados ni planes); Testcontainers.
- **Decisión:** `docker-compose.yml` con healthcheck y contraseña en `.env` (no versionado; `.env.example` sí). Las pruebas crean una base temporal por ejecución y la borran.
- **Por qué:** paridad con producción y arranque con un comando (`docker compose up -d --wait`).
- **Consecuencias y trade-offs:** requiere Docker; la contraseña de ejemplo es solo de desarrollo.
- **Dónde se ve:** `docker-compose.yml`, `.env.example`, `tests/Api.Tests/ApiFactory.cs`.

### D-03 EF Core con migraciones versionadas y SQL crudo solo en la reserva de cupo
- **Tema:** datos
- **Contexto:** se necesita modelo, historial de esquema y datos semilla reproducibles, y una operación atómica que EF no expresa bien.
- **Alternativas consideradas:** Dapper puro (más rápido, sin migraciones); `EnsureCreated` (sin historial).
- **Decisión:** EF Core + migraciones (`Inicial`, `IndiceVigenteSinFiltro`), semilla con `HasData`, `AsNoTracking`/proyecciones en lecturas y `ExecuteSqlRaw` con parámetros tipados para el `UPDATE` de cupo.
- **Por qué:** productividad y trazabilidad del esquema; el camino caliente son 3 sentencias indexadas, el ORM no es el cuello de botella (lo demostró la medición).
- **Consecuencias y trade-offs:** hay que vigilar el SQL que EF genera (D-11, D-12).
- **Dónde se ve:** `Infrastructure/AppDbContext.cs`, `Infrastructure/Migrations/`.

### D-04 CQRS ligero sin mediator
- **Tema:** patrón
- **Contexto:** separar escritura (registrar) de lectura (consultar asesora) con 2 casos de uso.
- **Alternativas consideradas:** MediatR (dependencia con licencia comercial, indirección y pipeline que no necesito); servicios «grandes» con todos los métodos; CQRS completo con modelo de lectura separado/event sourcing.
- **Decisión:** interfaces `ICommandHandler`/`IQueryHandler` y un handler por caso de uso, inyectado por DI en el endpoint. Misma base de datos; las consultas proyectan DTO mínimos.
- **Por qué:** el valor está en separar intención y cumplir Ley 1581 en el lado de consulta; un read model separado no se justifica con la carga descrita (≈10 pedidos/s).
- **Consecuencias y trade-offs:** sin *pipeline* transversal automático (validación/logging se hacen explícitos); migrar a mediator después es mecánico.
- **Dónde se ve:** `Application/Contratos.cs`, `RegistrarPedidoHandler.cs`, `ObtenerAsesoraHandler.cs`.

### D-05 DDD táctico ligero
- **Tema:** patrón
- **Contexto:** reglas económicas densas (mínimo, escala, ofertas sin ganancia, ayudas) que deben ser correctas y probables aisladamente.
- **Alternativas consideradas:** modelo anémico con lógica en el handler; DDD completo (value objects para todo, eventos, repositorios).
- **Decisión:** `Pedido` como agregado raíz con sus líneas (factoría `Registrar` con invariantes), `Asesora` con `CupoDisponible`/`TieneCupoPara`, `CalculadoraPedido` como servicio de dominio puro y sin dependencias; los montos son `long` (COP) sin value object `Dinero`. No hay eventos de dominio ni repositorios genéricos.
- **Por qué:** aísla lo que más cambia y más se prueba (cálculo) sin sobreingeniería para un solo corte.
- **Consecuencias y trade-offs:** `long` sin tipo `Dinero` permite mezclar unidades por error; se acepta por alcance.
- **Dónde se ve:** `Domain/`, `CalculadoraPedidoTests.cs`.

### D-06 Cupo como columna mantenida y reserva atómica (no `SUM`)
- **Tema:** datos / rendimiento
- **Contexto:** causa raíz del incidente: `SUM` sobre 5,4 M de filas por pedido (INCIDENTE.md).
- **Alternativas consideradas:** `SUM` con índice `(asesora, estado)` (O(pedidos de la asesora), correcto pero hay que recalcular y puede tener carreras); bloqueo pesimista `UPDLOCK` (serializa más, riesgo de deadlock); cola/serialización por asesora.
- **Decisión:** `Asesora.CupoUtilizado` con `UPDATE … WHERE CupoAsignado − CupoUtilizado >= valor` dentro de la misma transacción que el INSERT del pedido; `CHECK (CupoUtilizado >= 0)`.
- **Por qué:** lectura y escritura en una sola sentencia → sin ventana de carrera y costo O(1).
- **Consecuencias y trade-offs:** dato desnormalizado: puede derivar (RIESGOS R-05); requiere conciliación.
- **Dónde se ve:** `RegistrarPedidoHandler.cs`.

### D-07 Un pedido vigente por asesora y campaña: restricción única en BD
- **Tema:** datos
- **Contexto:** la unicidad no puede depender de un chequeo previo en la aplicación (check-then-insert).
- **Alternativas consideradas:** solo validación en la app (carrera); índice **filtrado** `WHERE Estado <> 'Anulado'` (lo probé: ver D-11); bloqueo de aplicación.
- **Decisión:** índice único `(AsesoraCodigo, Campana, SlotVigente)` donde `SlotVigente` es una columna calculada persistida (0 si vigente, `Id` si anulado).
- **Por qué:** la BD es la autoridad final, y el mismo índice sirve para buscar el pedido de la asesora (3 lecturas).
- **Consecuencias y trade-offs:** columna calculada «rara» que hay que explicar (comentada en el modelo).
- **Dónde se ve:** `AppDbContext.cs`, migración `IndiceVigenteSinFiltro`.

### D-08 Idempotencia con `Idempotency-Key` y respuesta repetible
- **Tema:** arquitectura
- **Contexto:** el cliente reintenta tras 10 s (dato del enunciado) y no se debe cambiar el contrato base.
- **Alternativas consideradas:** quitar los reintentos del cliente (la lentitud del servidor volvería a perderse); deduplicar por ventana de tiempo (frágil); solo la restricción única (el reintento recibiría 409 aunque su pedido se creó).
- **Decisión:** cabecera opcional `Idempotency-Key` (índice único `(AsesoraCodigo, ClaveIdempotencia)`); un reintento con la misma clave recibe el mismo 201; con otra clave, 409 `PEDIDO_DUPLICADO` (S-04). El cliente mantiene timeout 10 s y 2 reintentos **con la misma clave**.
- **Por qué:** corrige la combinación que causó el incidente sin depender de que el servidor sea rápido.
- **Consecuencias y trade-offs:** el servidor no compara el cuerpo de una clave repetida (RIESGOS R-07).
- **Dónde se ve:** `RegistrarPedidoHandler.cs`, `api.service.ts`, pruebas de idempotencia.

### D-09 Orden INSERT → UPDATE de cupo dentro de una transacción corta
- **Tema:** arquitectura / concurrencia
- **Contexto:** al probar 20 reintentos simultáneos con la misma clave, con el orden «UPDATE cupo → INSERT» 19 de 20 recibían 409 de cupo: esperaban al primero y luego evaluaban un cupo ya consumido (el síntoma de 2026-17 reproducido).
- **Alternativas consideradas:** reintentar la búsqueda del pedido al fallar el cupo (parche); `SERIALIZABLE` (más bloqueos).
- **Decisión:** insertar primero: el índice único serializa a la misma asesora y los reintentos fallan por duplicado antes de tocar el cupo.
- **Por qué:** elimina el 409 falso por diseño y no por parche.
- **Consecuencias y trade-offs:** un pedido sin cupo consume un `Id` (hueco en la identidad al revertir); irrelevante.
- **Dónde se ve:** `RegistrarPedidoHandler.cs`, prueba `Concurrencia_misma_clave…`.

### D-10 Autenticación de prueba con JWT corto y sesión deslizante
- **Tema:** seguridad
- **Contexto:** token con el código de la asesora, sesión de 5 min de inactividad, sin proveedor real, sin endpoints nuevos.
- **Alternativas consideradas:** cookie de sesión (prohibida en el navegador por la política); token largo (incumple 5 min); endpoint de renovación (no permitido).
- **Decisión:** JWT HS256 de 5 min, `ClockSkew` 0, el código sale del token (nunca del cuerpo ni de la ruta en el POST), `403` si la ruta no coincide (antes del 404, para no enumerar). El servidor devuelve un token nuevo en `X-Token`; el cliente lo guarda en memoria. `/dev/token/{codigo}` solo existe en Development.
- **Por qué:** cumple «cada asesora solo ve/registra lo suyo» y la expiración en ambas capas.
- **Consecuencias y trade-offs:** clave simétrica en configuración de ejemplo (RIESGOS R-09).
- **Dónde se ve:** `Infrastructure/Seguridad.cs`, `Program.cs`.

### D-11 Medir el plan de ejecución: se descartó el índice filtrado
- **Tema:** rendimiento
- **Contexto:** la primera carga con 5,4 M de pedidos dio ~13 req/s. `SET STATISTICS IO` mostró que la búsqueda por `(asesora, campaña, Estado <> @p)` leía 113.453 páginas: EF parametriza el estado y SQL Server no usa un índice filtrado con parámetros.
- **Alternativas consideradas:** forzar literal con SQL crudo; agregar un segundo índice no filtrado (dobla el costo de escritura); mover el filtro a memoria.
- **Decisión:** columna calculada + índice único no filtrado (D-07).
- **Por qué:** un solo índice sirve a unicidad y búsqueda; 3 lecturas.
- **Consecuencias y trade-offs:** migración adicional (`IndiceVigenteSinFiltro`) que queda en el historial a propósito.
- **Dónde se ve:** commit «Índice único por columna calculada…».

### D-12 Parámetros SQL tipados en SQL crudo
- **Tema:** rendimiento
- **Contexto:** tras D-11 seguía lento: la vista `sys.dm_exec_query_stats` mostró el `UPDATE Asesora … WHERE Codigo = @p1` con `@p1 nvarchar(4000)`: 4.210 lecturas y ~5,9 s promedio bajo carga (conversión implícita de la columna `varchar` → scan de 180.000 filas).
- **Alternativas consideradas:** cambiar la columna a `nvarchar` (índices más anchos, sin necesidad); usar LINQ `ExecuteUpdateAsync` (genera el parámetro tipado; descartado porque la condición `Asignado − Utilizado >= valor` y el incremento se leen mejor en SQL explícito).
- **Decisión:** `Infrastructure/Sql.cs` con `SqlParameter` `VarChar(10)`/`BigInt`.
- **Por qué:** misma clase de defecto que el incidente (índice inutilizable); resultado: p95 287 ms.
- **Consecuencias y trade-offs:** quien escriba SQL crudo debe usar el helper (advertido en la guía de extensión).
- **Dónde se ve:** `Infrastructure/Sql.cs`, `RegistrarPedidoHandler.cs`.

### D-13 Catálogo y campañas en BD como semilla, servidos de memoria
- **Tema:** datos
- **Contexto:** son de solo lectura por requisito y se consultan en cada pedido.
- **Alternativas consideradas:** diccionario en código (no validable en BD, sin FK); consulta por petición (carga innecesaria).
- **Decisión:** tablas `Campana` y `Producto` con `HasData`; `CatalogoEnMemoria` las carga una vez por campaña. El precio se congela en la línea del pedido.
- **Por qué:** 0 consultas de catálogo en el camino caliente.
- **Consecuencias y trade-offs:** cambios de catálogo requieren reinicio/invalidación (RIESGOS R-15).
- **Dónde se ve:** `Application/Catalogo.cs`, `Seed.cs`.

### D-14 Validación espejo cliente/servidor con los mismos códigos
- **Tema:** diseño
- **Contexto:** «validación coherente en cliente y servidor».
- **Alternativas consideradas:** solo servidor (mala experiencia con 7–12 min de digitación); generar validadores desde un esquema común (herramienta extra).
- **Decisión:** mismas reglas y mismos códigos de error (`FORMATO`, `FUERA_DE_RANGO`, …) en `ValidadorPedido.cs` y `validadores.ts`; el servidor es la autoridad. El 422 se mapea al control por la ruta (`lineas[1].cantidad`).
- **Por qué:** coherencia verificable por pruebas en ambos lados.
- **Consecuencias y trade-offs:** doble mantenimiento; catálogo y tope de ayudas solo en servidor (S-09).
- **Dónde se ve:** `validadores.ts`, `errores-servidor.ts`.

### D-15 Cliente: datos personales solo en memoria
- **Tema:** seguridad
- **Contexto:** política: nada en localStorage/sessionStorage/IndexedDB/cookies.
- **Alternativas consideradas:** `sessionStorage` para no perder lo digitado (prohibido); autoguardado cifrado (sigue siendo almacenamiento).
- **Decisión:** token y datos en señales/estado del componente; al expirar la sesión se borran. Aviso a los 4 min («Seguir en sesión»).
- **Por qué:** cumple la política y WCAG 2.2.1 (tiempo suficiente) sin persistir nada.
- **Consecuencias y trade-offs:** recargar la página pierde el borrador.
- **Dónde se ve:** `sesion.service.ts`, prueba «no guarda datos personales…».

### D-16 Accesibilidad: formulario nativo, errores asociados y resumen enfocado
- **Tema:** diseño
- **Contexto:** 71 % Android gama media, 23 % con lector/ampliador; digitación larga.
- **Alternativas consideradas:** librería de componentes (peso y personalización de accesibilidad); validación solo en `blur`.
- **Decisión:** HTML semántico, `label for`, `aria-invalid`/`aria-describedby` por campo, resumen de errores que recibe el foco con enlaces a cada campo, objetivos ≥ 44 px, contraste alto, reflujo a 320 px, `inputmode`/`autocomplete`, foco al resultado, `prefers-reduced-motion`.
- **Por qué:** cumple lo verificable con axe y reduce el costo para la usuaria de lector de pantalla.
- **Consecuencias y trade-offs:** diseño visual sobrio (no se pidió alta fidelidad).
- **Dónde se ve:** `pedido-page.html`, `styles.scss`.

### D-17 Logs sin datos personales
- **Tema:** seguridad
- **Contexto:** política de logs y Ley 1581.
- **Alternativas consideradas:** Serilog con enmascarado (dependencia); filtrar después.
- **Decisión:** no se registra nada del cuerpo ni se activa el registro de datos sensibles de EF; los mensajes propios usan solo el código de asesora; nivel de EF en Warning. Prueba automática que captura **todos los niveles** y busca cédula, celular, dirección y nombre.
- **Por qué:** lo no registrado no se filtra; la prueba evita regresiones.
- **Consecuencias y trade-offs:** menos detalle para depurar.
- **Dónde se ve:** `Logs_no_contienen_datos_personales`.

### D-18 Montos enteros y ganancia con división entera
- **Tema:** diseño
- **Contexto:** pesos como enteros y «redondea hacia abajo al peso».
- **Alternativas consideradas:** `decimal` con `Math.Floor`.
- **Decisión:** `long` y `linea * porcentaje / 100` (división entera = floor para positivos).
- **Por qué:** sin errores de coma flotante; borde 399.999/400.000/999.999/1.000.000 probado.
- **Dónde se ve:** `CalculadoraPedido.cs`.

### D-19 Pruebas de integración contra SQL Server real
- **Tema:** pruebas
- **Contexto:** lo crítico (índices únicos, atomicidad, concurrencia) no existe en mocks.
- **Alternativas consideradas:** SQLite/InMemory; repositorios simulados.
- **Decisión:** `WebApplicationFactory` + base temporal por clase de pruebas, reloj inyectado (`TimeProvider`) y casos de 4.1.
- **Por qué:** reproduce el fallo de 2026-17 (20 envíos paralelos) y habría detectado D-09.
- **Consecuencias y trade-offs:** ~10 s por ejecución y requiere Docker.
- **Dónde se ve:** `tests/Api.Tests/`.

### D-20 Un solo comando de pruebas
- **Tema:** proceso
- **Decisión:** `test.sh` (levanta SQL, `dotnet test`, `ng test`). **Alternativa descartada:** Makefile/PowerShell (menos portable en el entorno de la persona evaluadora).

### D-21 Lo que decidí no hacer
- Paginación/listados, endpoint de catálogo, anulación (queda guiada en GUIA-EXTENSION.md), autenticación real, despliegue, caché distribuida, colas, partición de tablas, domain events, repositorios genéricos, cifrado en reposo, límite de tasa. Razón: fuera del corte pedido o sin evidencia que los justifique con ≈10 pedidos/s.

## Pruebas: qué probé, qué no y por qué
**Probado (automatizado):**
- Servidor: 26 pruebas (`dotnet test`) — cálculo con los 5 pedidos de 4.1 y bordes de escala; 201/401/403/404/409/422; cierre exacto; idempotencia; 20 envíos concurrentes (misma asesora con claves distintas y con la misma clave); logs sin datos personales; enmascarado del documento.
- Cliente: 21 pruebas (`ng test`) — validadores, errores del servidor por campo, reintento con la misma clave (timeout simulado), sesión 4/5 min, sin storage/cookies/IndexedDB, expiración borra datos, y **axe-core WCAG 2.0/2.1/2.2 A y AA sin violaciones en 4 estados** (inicial, errores de cliente, 422 del servidor, resultado).
- **Rendimiento (endpoint más exigido, POST de pedido):** base con 180.000 asesoras y 5.400.000 pedidos; API en Release; 20.000 pedidos de asesoras distintas, 64 en paralelo, todos 201: **p50 168 ms, p95 287 ms, p99 451 ms, 339 req/s** (el peor minuto de 2026-17 fue 610 pedidos/min ≈ 10 req/s). Cumple p95 < 500 ms. Antes de D-11 y D-12: ~13 req/s y p95 > 1,4 s.
  Reproducir: ver README.

**No probado o con límites (deuda aceptada por tiempo):**
- La carga corre en un solo equipo (cliente de carga, API y SQL Server en Docker comparten CPU) y con una línea por pedido histórico; no simula 12 instancias de API ni el pico de 2 h con reintentos. El resultado es una cota razonable, no una certificación.
- No hay prueba automática de que `/dev/token` no existe fuera de Development ni del orden de validaciones en todas sus combinaciones.
- Accesibilidad: solo axe-core (detecta una parte); sin prueba manual con TalkBack/ampliador, ni Firefox/Edge en celular. Los navegadores se verificaron solo en Chrome headless.
- La guía de extensión no se ejecutó: su código no está compilado ni probado (se escribió contra las mismas piezas del proyecto).
- La prueba de rendimiento es manual (no está en `test.sh`) por su duración (~4 min de siembra).
- No se probó la pantalla de ingreso con axe ni un E2E del navegador contra la API real (se hizo una prueba manual de humo con `curl`: GET, POST y repetición idempotente).

## Lo que dejé fuera y por qué
Ver D-21 y la lista anterior. Además: Firefox/Edge/celular real y TalkBack, E2E con navegador, CI, cifrado en reposo, rate limiting y reconciliación automática del cupo (R-05).

## Si tuviera más tiempo
1. Automatizar la medición de rendimiento (siembra rápida + `tests/Perf` en CI) y repetirla con 2× historial y reintentos simulados.
2. Prueba manual de accesibilidad con TalkBack y zoom 200–400 %; E2E con Playwright + axe sobre la pantalla de ingreso.
3. Implementar la anulación siguiendo la guía y compararla con ella (corregir la guía si falla).
4. Guardar la huella del cuerpo con la clave de idempotencia y rechazar claves reutilizadas con otro contenido.
5. Reconciliación de cupo y alerta por deriva; límite de tasa; proveedor de identidad real.
6. Resolver la convivencia con el sistema actual (RIESGOS R-01) antes de la campaña 2027-03.
