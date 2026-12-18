# Incidente del cierre de la campaña 2026-17

> Fuente: el registro de 30 líneas de 4.1 (se cita como «L##»). Las mediciones propias (marcadas con 🔬) se hicieron sobre una base con 5,4 M de pedidos; ver README para reproducirlas.

## Resumen
La jefa de soporte atribuye los duplicados a que «las asesoras oprimen Enviar dos veces». **El registro no lo respalda.** La causa raíz está en el **servidor y los datos**: la consulta que calcula el cupo recorre toda la tabla de pedidos, lo que vuelve lento el registro; cuando tarda más de 10 s, el cliente web **reintenta solo** (hasta 2 veces) un POST que el servidor no sabe reconocer como repetido (sin idempotencia ni restricción de unicidad). El cliente dispara el síntoma; no es la causa.

## Cadena causal
1. **Consulta de cupo sin índice.** `SELECT COALESCE(SUM(valor_a_pagar),0) FROM pedido WHERE asesora_id=:1 AND estado='PENDIENTE_PAGO'` examina **5.391.204 filas** (L03) y luego 5.402.877 (L22). Los únicos índices son `pk(id)` e `ix_pedido_campana_fecha(campana_id, fecha_registro)` (L29): ninguno sirve para filtrar por `asesora_id`, así que cada pedido hace un *scan* completo de la tabla (36 campañas, ~5,4 M de filas).
   🔬 Reproducido: la búsqueda de un pedido de la asesora sin índice utilizable costó **113.453 lecturas lógicas**; con el índice `(asesora, campaña)`, **3**.
2. **La BD se satura.** Cada scan consume CPU y mantiene una conexión: CPU 34 % → 78 % → 97 % → 100 % y conexiones 22/120 → 118/120 → 120/120 (L01, L02, L10, L20). Con el pool agotado aparecen errores `tiempo agotado esperando conexión` (L21).
3. **La latencia supera el timeout del cliente (10 s).** p95 de 1,15 s a 2,9 s, 9,7 s y 18,4 s (L01, L02, L10, L20). Peticiones individuales: 11,4 s, 16,2 s, 16,9 s (L07, L13, L15).
4. **El cliente reintenta, pero el servidor sigue trabajando.** El cliente da por perdida la petición a los 10 s (L06, L12, L14) y reenvía; la original **no se cancela** y termina con éxito.
   - L05→L09: envío 21:44:21; reintento 21:44:31; el servidor crea **P-8843019** (L07, 11.402 ms) y luego **P-8843077** (L08): dos pedidos de la misma asesora. El cliente solo ve el segundo (L09).
5. **Duplicados y «no tengo cupo».** Cada pedido duplicado descuenta cupo otra vez. Los reintentos que llegan después evalúan el cupo ya consumido por el primero y reciben `409 CUPO_INSUFICIENTE` aunque la asesora sí tenía cupo.
   - L11→L17: la original crea **P-8846551** (L13, 16.210 ms); los dos reintentos reciben 409 (L15, L16) y la pantalla muestra «sin cupo» (L17), **con el pedido ya creado**.
   - Cifras: 3.417 duplicados; 2.870 rechazos por cupo, de los cuales **2.611 (91 %)** eran de asesoras que ya tenían un pedido (L28). Soporte: 61 % duplicados / 39 % «dice que no tengo cupo» (L18) — son dos caras del mismo fallo.
6. **Realimentación:** los reintentos añaden carga justo cuando el sistema está saturado (más scans), empeorando la latencia y generando más reintentos.

## Hipótesis descartadas y evidencia
| Hipótesis | Veredicto | Evidencia |
|---|---|---|
| H1. Doble clic en Enviar | **Descartada como causa** | Los reintentos son automáticos y aparecen sin interacción: «sin respuesta en 10.000ms; reintento 1 de 2 / 2 de 2» (L06, L12, L14), exactamente 10 s después del envío. El botón se deshabilitó a las 22:31 (L23) y los duplicados **continuaron**: 1.288 en la hora 22:30–23:30 (L26), una hora casi totalmente posterior al despliegue, y L25 muestra otro reintento automático a las 22:45:40. Un doble clic no se separa 10 s ni 5 s del primero (L07/L08). |
| H2. Faltan instancias de API | **Descartada** | Se pasó de 4 a 12 instancias (L19, 22:10) y **empeoró**: p95 9,7 s → 18,4 s y 17,9 s (L10, L20, L24), CPU BD 97 % → 100 %, conexiones 120/120, y el pool agotado (L21) aparece *con 12 instancias*. El rendimiento apenas subió (498 → 530 → 610 pedidos/min): el techo es la BD. Más instancias = más conexiones compitiendo por el mismo scan. Además la regla de autoescalado usa p95 (síntoma) y no CPU de BD. |
| H3. Pool de conexiones pequeño (120) | **Descartada** | El pool se agota porque cada petición retiene su conexión muchos segundos (scan). Subirlo aumentaría concurrencia sobre una BD ya al 100 % de CPU. |
| H4. Pico de tráfico excepcional | **Descartada como causa principal** | 455–610 pedidos/min (≈ 8–10 por segundo) es una carga baja para un INSERT indexado. Además el p95 en horario normal ya crecía campaña a campaña sin cambio de tráfico: 640 → 780 → 960 → 1.070 → 1.150 ms (L30), coherente con una tabla que crece y una consulta de costo O(n). El pico solo hizo visible la deuda. |
| H5. Red / dispositivos lentos de las asesoras | **Descartada** | Las latencias de 11–17 s están medidas **en el servidor** (L07, L13, L15, L16) y coinciden con la métrica p95 de la BD. |
| H6. Bug de cálculo del cupo | **Descartada** | Los rechazos ocurren en reintentos de asesoras que ya tenían pedido (91 %); el cálculo es consistente con un cupo ya consumido por el primer pedido. |

## Causa raíz y capa
- **Capa: servidor / persistencia (datos).** Dos defectos de diseño, que se necesitan mutuamente para producir el incidente:
  1. *Rendimiento:* cupo calculado con `SUM` sobre el historial completo, sin índice por asesora → latencia O(n) que crece con cada campaña.
  2. *Corrección:* el registro no es **idempotente** ni está protegido por una **restricción de unicidad** (un pedido por asesora y campaña), y el chequeo de cupo + inserción no es atómico. Cualquier repetición de la petición (reintento, doble clic, doble pestaña) crea otro pedido.
- **Factor desencadenante (cliente):** el reintento automático a 10 s sobre un POST no idempotente. No es un error por sí mismo; lo es combinado con los dos defectos anteriores. Deshabilitar el botón y escalar la API atacan síntomas.

## Cómo lo previene este corte
| Defecto | Medida en el corte | Dónde / cómo se verifica |
|---|---|---|
| Scan por cupo | El cupo es una columna mantenida (`Asesora.CupoUtilizado`); se reserva con un `UPDATE … WHERE CupoAsignado − CupoUtilizado >= valor` atómico. **Ningún `SUM`** sobre pedidos. | `RegistrarPedidoHandler`; prueba de carga con 5,4 M de pedidos (README). |
| Búsqueda del pedido de la asesora | Índice `UX_Pedido_Asesora_Campana_Vigente (AsesoraCodigo, Campana, SlotVigente)`: seek de 3 lecturas. Se evitó un índice filtrado porque EF parametriza el predicado y el optimizador no lo usa (lo medimos: 113.453 lecturas). | Migración `IndiceVigenteSinFiltro`. |
| Duplicados | (a) Restricción **única** en BD: un pedido vigente por asesora y campaña. (b) Cabecera `Idempotency-Key`: el reintento recibe **el mismo** pedido (201) sin tocar el cupo. | Pruebas `Reintento_con_misma_clave…`, `Segundo_pedido…409_duplicado`, `Concurrencia_*` (20 envíos paralelos → 1 pedido, cupo descontado una vez). |
| 409 de cupo falso | Orden **INSERT primero, UPDATE de cupo después**: el índice único serializa los envíos de una misma asesora, así que un reintento falla por duplicado **antes** de evaluar un cupo ya consumido. (Lo descubrió la prueba de concurrencia: con el orden inverso 19 de 20 reintentos recibían 409 de cupo.) | `RegistrarPedidoHandler.cs`; prueba `Concurrencia_misma_clave_todas_reciben_el_mismo_pedido`. |
| Reintentos del cliente | El cliente conserva el timeout de 10 s y 2 reintentos, pero ahora con la **misma clave**, de modo que son seguros. La clave solo se reutiliza si el cuerpo no cambió; tras una respuesta definitiva (201/409/422) se descarta. El botón se deshabilita durante el envío (defensa adicional). | `api.service.ts`, `pedido-page.ts`; pruebas `api.service.spec.ts` y `pedido-page.spec.ts`. |
| Realimentación por saturación | Transacción corta (2 sentencias indexadas), sin SUM; el reintento duplicado cuesta una búsqueda por índice. | Ver RIESGOS.md (R-02) para el autoescalado. |

## Acciones recomendadas para el sistema actual (mientras convive)
1. Crear ya el índice `(asesora_id, estado)` sobre `pedido` (mitigación inmediata, bajo riesgo).
2. Depurar los 3.417 duplicados y conciliar el cupo descontado dos veces (script de reconciliación contra la suma real de pedidos vigentes).
3. Cambiar la regla de autoescalado a CPU/conexiones de BD y no a p95.
4. Avisar a soporte: el mensaje «sin cupo» tras un reintento puede ocultar un pedido ya creado; consultar `pedidoCampanaActual` antes de reprocesar.
