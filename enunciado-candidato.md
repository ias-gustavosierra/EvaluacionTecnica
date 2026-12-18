# Prueba técnica — Desarrollador de Software (full-stack) — DS-FS-20261120-gffq

## 1. Antes de empezar

- Tienes 120 minutos desde que abres este documento. Registra en DECISIONES.md la hora de inicio, la hora en que terminaste la Parte 1 y la hora de fin.
- Lee todo el enunciado antes de empezar. Las tres partes son obligatorias.
- Tiempo sugerido: Parte 1 30 min · Parte 2 25 min · Parte 3 20 min · DECISIONES.md 12 min.
- Si el tiempo no alcanza, trabaja en este orden: Parte 1, Parte 2, Parte 3. Entrega lo que tengas y explica en DECISIONES.md qué faltó y cómo lo resolverías.
- No se espera: más de un corte vertical; diseño visual propio de alta fidelidad; despliegue en la nube; integración con proveedores reales de autenticación; más endpoints, pantallas o entidades de los indicados.
- Si algo es ambiguo, no preguntes: decide, documenta el supuesto en DECISIONES.md y sigue.
- Se valora la solución más adecuada para el contexto descrito: rendimiento, seguridad, mantenibilidad y buenas prácticas. Que funcione no basta.

## 2. Contexto de negocio

Natural Andina S.A.S. vende cosméticos y artículos para el hogar por catálogo en Colombia a través de 180.000 asesoras independientes, que compran con descuento y revenden a precio de catálogo. El año tiene 18 campañas de unas tres semanas. En cada campaña la asesora registra como máximo un pedido antes del cierre y la compañía se lo despacha a crédito, dentro de su cupo. En el cierre de la campaña 2026-17 el registro de pedidos falló: hubo pedidos duplicados, cupos descontados dos veces y rechazos por cupo insuficiente a asesoras que sí tenían cupo. La gerencia decidió reconstruir el registro de pedidos como un corte vertical nuevo, que se estrenará en la campaña 2027-03 y convivirá con el sistema actual mientras se migra.

## 3. Objetivo

Construir el corte vertical de registro del pedido de campaña: una API con su persistencia y una pantalla web que la consume, que apliquen las reglas comerciales de la sección 4, protejan los datos personales de las asesoras y soporten la operación del cierre de campaña. Además, explicar qué pasó en el cierre de la campaña 2026-17 y dejar el corte listo para que otro desarrollador lo extienda.

## 4. Datos iniciales y glosario

Estos son los únicos insumos de la prueba. No necesitas buscar información externa.

### 4.1 Datos de ejemplo

Campaña 2027-03: abre el 9 de febrero de 2027 y cierra el 1 de marzo de 2027.

Catálogo de la campaña 2027-03 (precios en pesos colombianos):

| Código | Producto | Tipo | Precio catálogo |
|---|---|---|---|
| 20417 | Crema hidratante facial 50 ml | Línea | 48.900 |
| 20533 | Fragancia Brisa Andina 100 ml | Línea | 129.900 |
| 31102 | Labial mate tono 04 | Línea | 32.500 |
| 31187 | Base líquida tono medio | Oferta | 39.900 |
| 40220 | Set de toallas de cocina x3 | Línea | 57.000 |
| 40356 | Termo de acero 500 ml | Oferta | 44.900 |
| 90001 | Catálogo impreso campaña 2027-03 | Ayuda de ventas | 6.500 |
| 90014 | Muestras de fragancia x10 | Ayuda de ventas | 12.000 |

Asesoras (datos sintéticos):

| Código | Nombre | Cédula | Celular | Dirección de entrega | Cupo asignado | Pendiente de pago de campañas anteriores | Estado |
|---|---|---|---|---|---|---|---|
| A-118230 | Luz Marina Restrepo Gil | 43.512.877 | 300 418 2296 | Cra 50 # 45-12, Bello | 600.000 | 150.000 | Activa |
| A-120775 | Yorladis Mosquera Palacios | 1.036.448.120 | 311 702 5583 | Cl 30 # 70-41, Medellín | 250.000 | 70.000 | Activa |
| A-097412 | Carmen Elisa Duque Arango | 21.874.390 | 315 260 9147 | Cl 10 Sur # 43-08, Envigado | 1.500.000 | 300.000 | Activa |
| A-131006 | Johana Andrea Cardona Ríos | 1.017.229.564 | 320 554 0318 | Cra 65 # 98-20, Medellín | 300.000 | 300.000 | Suspendida |

Pedidos de prueba para la campaña 2027-03:

| # | Asesora | Líneas (código × cantidad) |
|---|---|---|
| 1 | A-118230 | 20533 × 1, 31187 × 2, 90001 × 1 |
| 2 | A-120775 | 20417 × 3, 90014 × 2 |
| 3 | A-097412 | 20533 × 6, 40220 × 4, 31102 × 2, 40356 × 1 |
| 4 | A-120775 | 20533 × 2 |
| 5 | A-131006 | 20417 × 4 |

Operación: 180.000 asesoras activas y unos 150.000 pedidos por campaña. El 40 % de los pedidos de una campaña entra en las últimas 2 horas antes del cierre. Se conserva en línea el historial de las últimas 36 campañas, unos 5,4 millones de pedidos.

Uso del canal: el 71 % de las asesoras registra el pedido desde un celular Android de gama media; el 23 % usa ampliador de pantalla o lector de pantalla (TalkBack). Digitar un pedido toma una mediana de 7 minutos y el 25 % de las asesoras tarda más de 12 minutos.

El cliente web actual reintenta el envío del pedido hasta 2 veces si no recibe respuesta en 10 segundos.

Registro del cierre de la campaña 2026-17 (30 líneas, hora de Colombia; los códigos de asesora vienen recortados):

```text
01 21:30:00 metricas       pedidos_min=212 p95_post=1.150ms cpu_bd=34% conexiones_bd=22/120 instancias_api=4
02 21:40:00 metricas       pedidos_min=455 p95_post=2.900ms cpu_bd=78% conexiones_bd=64/120 instancias_api=4
03 21:41:07 bd-lenta       4.812ms SELECT COALESCE(SUM(valor_a_pagar),0) FROM pedido WHERE asesora_id=:1 AND estado='PENDIENTE_PAGO' filas_examinadas=5.391.204
04 21:41:09 api-pedidos[2] POST /campanas/2026-17/pedidos 201 5.130ms pedido=P-8841207
05 21:44:21 cliente-web    asesora=A-11XXXX POST /campanas/2026-17/pedidos enviado
06 21:44:31 cliente-web    asesora=A-11XXXX sin respuesta en 10.000ms; reintento 1 de 2
07 21:44:33 api-pedidos[1] POST /campanas/2026-17/pedidos 201 11.402ms pedido=P-8843019
08 21:44:38 api-pedidos[4] POST /campanas/2026-17/pedidos 201 6.977ms pedido=P-8843077
09 21:44:38 cliente-web    asesora=A-11XXXX respuesta 201 pedido=P-8843077
10 21:50:00 metricas       pedidos_min=498 p95_post=9.700ms cpu_bd=97% conexiones_bd=118/120 instancias_api=4
11 21:52:04 cliente-web    asesora=A-09XXXX POST /campanas/2026-17/pedidos enviado
12 21:52:14 cliente-web    asesora=A-09XXXX sin respuesta en 10.000ms; reintento 1 de 2
13 21:52:20 api-pedidos[3] POST /campanas/2026-17/pedidos 201 16.210ms pedido=P-8846551
14 21:52:24 cliente-web    asesora=A-09XXXX sin respuesta en 10.000ms; reintento 2 de 2
15 21:52:31 api-pedidos[1] POST /campanas/2026-17/pedidos 409 CUPO_INSUFICIENTE 16.880ms
16 21:52:38 api-pedidos[2] POST /campanas/2026-17/pedidos 409 CUPO_INSUFICIENTE 14.020ms
17 21:52:38 cliente-web    asesora=A-09XXXX respuesta 409 CUPO_INSUFICIENTE mostrada en pantalla
18 22:00:00 soporte        214 casos abiertos: pedido duplicado (61 %), «dice que no tengo cupo» (39 %)
19 22:10:00 autoescalado   instancias_api 4 -> 12 (regla: p95_post > 5.000ms)
20 22:15:00 metricas       pedidos_min=530 p95_post=18.400ms cpu_bd=100% conexiones_bd=120/120 instancias_api=12
21 22:15:12 api-pedidos[9] ERROR tiempo agotado esperando conexión del pool de BD (30.000ms)
22 22:20:41 bd-lenta       21.330ms SELECT COALESCE(SUM(valor_a_pagar),0) FROM pedido WHERE asesora_id=:1 AND estado='PENDIENTE_PAGO' filas_examinadas=5.402.877
23 22:31:00 despliegue     cliente-web v4.12.1: el botón Enviar se deshabilita tras el primer clic
24 22:45:00 metricas       pedidos_min=610 p95_post=17.900ms cpu_bd=100% duplicados_ultima_hora=1.904 instancias_api=12
25 22:45:40 cliente-web    asesora=A-12XXXX sin respuesta en 10.000ms; reintento 1 de 2
26 23:30:00 metricas       pedidos_min=575 p95_post=16.700ms cpu_bd=100% duplicados_ultima_hora=1.288 instancias_api=12
27 23:59:59 campana        2026-17 cerrada
28 00:05:00 resumen        pedidos=151.322 duplicados=3.417 rechazos_cupo=2.870 (2.611 de asesoras que ya tenían un pedido registrado en la campaña)
29 00:05:00 resumen        índices de la tabla pedido: pk(id), ix_pedido_campana_fecha(campana_id, fecha_registro)
30 00:05:00 resumen        p95_post en horario normal: 2026-13 640ms · 2026-14 780ms · 2026-15 960ms · 2026-16 1.070ms · 2026-17 1.150ms
```

### 4.2 Contrato de API o sistema bajo prueba

La asesora se identifica con un token de prueba (Authorization: Bearer) que contiene su código. Errores de validación: 422 con {"errores": [{"campo": "lineas[1].cantidad", "codigo": "...", "mensaje": "..."}]}.

GET /asesoras/{codigo}

- 200: codigo, nombre, documento, celular, direccionEntrega, estado, cupoDisponible, pedidoCampanaActual (id o null).
- 403 si el código no corresponde a la asesora del token; 404 si no existe.

POST /campanas/{campana}/pedidos

- Cuerpo: {"lineas": [{"codigo": "20533", "cantidad": 1}], "direccionEntrega": "...", "celularContacto": "..."}
- lineas: de 1 a 30, sin códigos repetidos; codigo de 5 dígitos que exista en el catálogo de la campaña; cantidad entera de 1 a 24; las ayudas de ventas, máximo 2 unidades por código.
- direccionEntrega: de 10 a 120 caracteres. celularContacto: 10 dígitos que empiezan por 3.
- 201: {"id", "campana", "valorCatalogo", "ganancia", "ayudasVentas", "valorAPagar", "cupoDisponible"}.
- 409: {"codigo", "mensaje"} con codigo PEDIDO_MINIMO, CUPO_INSUFICIENTE, CAMPANA_CERRADA o ASESORA_SUSPENDIDA.

### 4.3 Glosario del dominio

- Asesora: vendedora independiente que compra a crédito y revende a precio de catálogo.
- Campaña: periodo de venta con su propio catálogo, identificado como AAAA-NN.
- Producto de línea: producto regular del catálogo. Producto de oferta: producto a precio especial. Ayuda de ventas: material para vender (catálogos, muestras) que la asesora paga al precio indicado.
- Valor catálogo: suma de precio catálogo por cantidad de los productos de línea y de oferta. Las ayudas de ventas no suman al valor catálogo.
- Pedido mínimo: el valor catálogo del pedido debe ser de al menos 160.000 pesos.
- Escala de ganancia: según el valor catálogo del pedido, 25 % hasta 399.999 pesos, 30 % de 400.000 a 999.999 y 35 % desde 1.000.000. El porcentaje se aplica sobre el valor de los productos de línea; los productos de oferta no generan ganancia. Se redondea hacia abajo al peso.
- Valor a pagar: valor catálogo menos ganancia, más el valor de las ayudas de ventas.
- Cupo disponible: cupo asignado menos el valor a pagar de los pedidos pendientes de pago de la asesora, de esta campaña y de las anteriores. Un pedido se registra solo si su valor a pagar no supera el cupo disponible.
- Asesora suspendida: asesora en mora; no puede registrar pedidos.
- Cierre de campaña: después del cierre no se reciben pedidos de esa campaña.


## 5. Lo que debes resolver

### 5.1 Parte 1: Corte vertical: API y persistencia (30 min)

Construir desde cero los 2 endpoints y las 2 entidades descritos, con sus reglas de negocio y pruebas.

Los endpoints son los dos de 4.2 y las entidades, Asesora y Pedido; las líneas hacen parte del pedido y el catálogo de la campaña 2027-03 es un dato semilla de solo lectura. Carga como semilla las asesoras y el catálogo de 4.1. El registro valida el pedido, calcula valor catálogo, ganancia y valor a pagar según 4.3, verifica el pedido mínimo y el cupo, y deja actualizado el cupo disponible de la asesora. Usa los pedidos de prueba de 4.1 en tus pruebas.

Entregables de esta parte: código del servidor, pruebas del servidor, README.md.

### 5.2 Parte 2: Corte vertical: interfaz (25 min)

Construir la pantalla y el formulario que consumen tu API, con validación coherente en cliente y servidor, accesibilidad WCAG 2.2 AA y protección de los datos sensibles en ambas capas.

La pantalla muestra a la asesora autenticada sus datos y su cupo disponible, y contiene el formulario de registro del pedido: líneas con código y cantidad, dirección de entrega y celular de contacto. Debe servir a las asesoras descritas en 4.1 y cumplir la sección 6. Al registrar, muestra el resumen que devuelve la API; los errores del servidor se muestran junto al campo que los causa.

Entregables de esta parte: código del cliente, pruebas del cliente.

### 5.3 Parte 3: Incidente, riesgos y extensión (20 min)

Analizar el incidente descrito, que cruza cliente y servidor, registrar los riesgos técnicos y dejar una guía para que un desarrollador junior extienda el corte.

La jefa de soporte resumió así el cierre de la campaña 2026-17: «Las asesoras oprimen Enviar dos veces y por eso hay duplicados. Deshabilitamos el botón y subimos a 12 instancias, pero el problema siguió». Con el registro de 4.1, escribe en INCIDENTE.md las hipótesis que descartaste y con qué evidencia, la causa raíz, la capa donde está y cómo la previene tu corte. En RIESGOS.md registra los riesgos técnicos del corte con probabilidad, impacto y mitigación verificable. GUIA-EXTENSION.md debe permitir a un desarrollador junior agregar la anulación de un pedido antes del cierre, que devuelve el cupo.

Entregables de esta parte: INCIDENTE.md, RIESGOS.md, GUIA-EXTENSION.md.


## 6. Requisitos no funcionales y restricciones

- Rendimiento: el registro de un pedido responde en menos de 500 ms en el percentil 95 con el historial y la concurrencia del cierre descritos en 4.1.
- Montos en pesos colombianos, como enteros.
- Política de seguridad de la información: la sesión de registro expira tras 5 minutos de inactividad. Ningún dato personal de la asesora se guarda en el navegador (almacenamiento local o de sesión, IndexedDB ni cookies). Los registros (logs) no contienen datos personales.
- Ley 1581 de 2012: cada respuesta expone solo los datos personales necesarios para su finalidad.
- Cada asesora consulta solo sus datos y registra solo sus pedidos.
- Navegadores: Chrome, Edge y Firefox, en escritorio y en celular.

## 7. Verificación y calidad

Tu entrega debe incluir pruebas automatizadas que se ejecuten con un solo comando documentado en el README, y al menos una verificación no funcional: una medición de rendimiento del endpoint más exigido y una revisión automática de accesibilidad de la pantalla. Indica en DECISIONES.md qué probaste, qué no y por qué.

## 8. Registro de decisiones

DECISIONES.md es obligatorio y se evalúa tanto como la solución. Registra cada decisión que tomes, no solo las grandes: tecnología, arquitectura, patrones, diseño, datos, seguridad, rendimiento, pruebas y lo que decidiste no hacer. Para cada una explica qué alternativas consideraste y por qué elegiste la tuya en este contexto. En la sustentación tendrás que defender cada decisión registrada.

```markdown
# Registro de decisiones — DS-FS-20261120-gffq
Inicio: <hora> · Fin de la Parte 1: <hora> · Fin: <hora>

## Supuestos
| # | Supuesto | Por qué lo asumí | Qué cambiaría si es falso |
|---|---|---|---|

## Decisiones
### D-01 <Título corto>
- **Tema:** stack | arquitectura | patrón | diseño | datos | seguridad | rendimiento | pruebas | operación | proceso | otro
- **Contexto:** qué problema o restricción obliga a decidir.
- **Alternativas consideradas:** al menos dos, con pros y contras en este contexto.
- **Decisión:** qué elegí.
- **Por qué:** la razón determinante, con datos del enunciado si aplica.
- **Consecuencias y trade-offs:** qué gano, qué sacrifico, qué deuda acepto.
- **Dónde se ve:** archivo, componente, commit o artefacto.

(Una entrada por cada decisión: no solo las grandes. Incluye lo que decidiste no hacer.)

## Lo que dejé fuera y por qué

## Si tuviera más tiempo
```

## 9. Uso de IA

Puedes usar asistentes de IA durante la prueba. No necesitas entregar tus conversaciones con la IA.
Ten presente que la evaluación no termina con la entrega. En una sustentación de 30 minutos, sin asistencia de IA, tendrás que:
- explicar tu solución de memoria y recorrerla sin ayuda;
- defender cada decisión de DECISIONES.md y las alternativas que descartaste;
- adaptar tu solución en vivo a un cambio que se te planteará;
- responder por cualquier parte de lo que entregaste.

Lo que no puedas explicar o defender en la sustentación no cuenta como evidencia, aunque esté en la entrega. Usa la IA como apoyo, pero toma tú cada decisión y asegúrate de entender todo lo que entregas.

## 10. Criterio de completitud

Tu prueba está completa cuando se cumple todo lo siguiente:
- Parte 1: Los endpoints responden según las reglas de negocio y sus pruebas pasan con un solo comando.
- Parte 2: La pantalla y el formulario funcionan contra tu API, la validación es coherente en ambas capas y las pruebas pasan.
- Parte 3: INCIDENTE.md ubica la causa raíz en la capa correcta con evidencia y GUIA-EXTENSION.md permite extender el corte sin ayuda.
- DECISIONES.md registra cada decisión con sus alternativas y las tres horas.

Una parte incompleta se evalúa por lo que muestra; lo que no alcanzaste a hacer se explorará en la sustentación.

## 11. Entrega

Entrega un repositorio Git con commits pequeños y descriptivos (la historia de commits se revisa) y un README con los comandos para instalar, ejecutar y probar.

Archivos obligatorios:
- `README.md`
- `DECISIONES.md`
- `INCIDENTE.md`
- `RIESGOS.md`
- `GUIA-EXTENSION.md`
