# Animaciones del campista con IK: estado de la implementación

Fecha: 2026-12-15. Rama: `claude/campista-ik-calidad` (worktree `unruffled-goodall-882c52`, sin push).
Guía: [manual-calidad.md](manual-calidad.md) (copia del Claude Doc de Bryan). Cada fase la hace un subagente de su área; un QA distinto mide y aprueba o devuelve; el líder hace un commit por fase aprobada.

## Decisión de Bryan (2026-12-15, 11:30): solución simple, se cierra el trabajo de animación

Tras probar en el editor, Bryan pidió la solución más simple y no seguir con las fases 6-9. Hecho:
- `CamperIK._legIK` (nuevo, **apagado**): sin IK de pies, sin suelo de 7 puntos ni pinning en `LateUpdate`. Las piernas reproducen los clips de la fase 4, que ya apoyan los pies. Brazos (agarre) y mirada siguen igual. Volver a encenderlo devuelve el IK viejo (no reescrito).
- Entrada a la patada: mezcla de 0,05 → 0,1 s (quita la saltadita del pie de apoyo; el golpe se lee al ~80 %).
- Fase 5 guardada con los saltos de pose que quedan (fin de patada y de alzar gnomo, 3,4–7× sin IK) aceptados como excepción.
- Fases 6-9 canceladas. Consecuencia conocida: en pendientes y escalones los pies no se adaptan al suelo (pueden flotar o hundirse unos cm).

## Resumen

| Fase | Área | Estado | Commit |
|---|---|---|---|
| 1. Preparación | Líder + inventario | Aprobada | `b5caf28` |
| 2. Instrumentación y diagnóstico | QA | Aprobada (el líder verificó las tiras) | `b5caf28` |
| 3. Rig e importación | Rigger | Aprobada con una decisión pendiente para Bryan | `37501a3` |
| 4. Clips | Animador de gameplay | Guardada por decisión de Bryan con fallos pendientes para las fases 6 y 8 | `7b76cfa` |
| 5. Animator | Animador técnico | Guardada con excepciones (decisión de Bryan). Antes: **Devuelta por QA dos veces (pops de mezcla; corridas `0952` y `1007` + control sin IK). Intento 3 de 3 entregado (corrida `1046_noik`): Aterrizaje resuelto; quedan sin IK entrada a Patada en el pie de apoyo 5×, Patada→Locomocion 3,4–7×, AlzarGnomo→Locomocion 3,45× (umbral 3×). Parado: pregunta a Bryan (excepción de estilo o retocar el clip de la patada).** Medir la etapa 5 con `Tools/anim-qa.ps1 -NoIK` | — |
| 6. IK (solo pies, peso = estado × curva × contacto) | Animador técnico | Pendiente | — |
| 7. Integración (squash, cadencia, ciclo de actualización) | Programación | Pendiente | — |
| 8. QA final + video para Bryan | QA | Pendiente | — |
| 9. Pulido cartoon (opcional) | — | Pendiente | — |

Ningún cambio de comportamiento del IK del juego (`CamperIK.cs`) se ha hecho todavía: lo que rompe los pies en partida sigue igual hasta la fase 6.

## Datos del proyecto (los ____ del manual)

- Unity 6000.3.15f1, URP 17.3.0. Camper y CampistaBot comparten modelo y `CampistaFinal.controller`.
- Animator: Update Mode Normal, Culling `CullUpdateTransforms`, Apply Root Motion off, Optimize Game Objects off, Write Defaults off en los 18 estados.
- Pierna del campista (cadera a tobillo): **0,572 m → k = 0,635**. Contacto < 3,2 cm; deslizamiento > 12,7 cm/s; penetración > 0,32 cm.
- Coste del IK: 0,029 ms/frame de media (aprueba el límite de 0,2 ms).
- Inventario completo de estados, transiciones, disparadores e importación: [inventario.md](inventario.md).

## Cómo medir

`pwsh Tools/anim-qa.ps1` (todo, ~3 min) o `-Filter "T(0[12]|12).*"`. No corre con el editor abierto. Salida en `Logs/anim-qa/<fecha_hora>/` (CSV, `.md` por prueba, `resumen.md`, tiras PNG de los peores momentos). Escena de pruebas creada en runtime (llano, rampas 15° y 30°, escalón 0,2 m, borde, suelo irregular) con el prefab Camper real y un driver que emula PlayerMovement y CamperAnimationCues sin Fusion. La sonda mide sobre los vértices del zapato ([qa/sonda-suela-malla.md](qa/sonda-suela-malla.md)).

## Diagnóstico inicial (fase 2, línea base `Logs/anim-qa/2026-12-15_0238`)

Detalle: [qa/diagnostico-inicial.md](qa/diagnostico-inicial.md). Lo que rompe los pies en partida, confirmado con tiras:

- **Patada caminando y subir escalón:** el campista queda abierto de piernas casi en el suelo; el anclaje de pies (pinning) retiene la pierna de apoyo mientras el cuerpo avanza.
- **Aterrizaje:** piernas plegadas bajo el cuerpo, rodillas dentro del suelo.
- **Rodilla al revés (P0)** al patear, aterrizar y tropezar.
- **Giros de pie de hasta 180° en un frame** con la pierna estirada (límite del IK de dos huesos propio).
- **IK de pies activo en el aire** (~2 900 frames); tarda 7 frames en soltar y volver.
- **Pierna estirada hasta 125 %** por el squash & stretch (escala no uniforme del Animator).
- **Deslizamiento y hundimiento** incluso con los clips solos; temblor en reposo de 27–50 mm/s.

Sospechosos del manual: confirmados el peso de IK fijo en 1 (solo baja con `IsJump` y en tropezón/levantarse), el `IsJump` sin histéresis (un tick sin suelo lanza salto y apaga el IK), la importación de Mixamo y la falta de hint de rodilla con dos IK apilados. Descartados: Write Defaults mezclado y raycast contra el propio campista.

## Fase 3: rig e importación (aprobada, `37501a3`)

- Hecho: compresión off en los 14 FBX fuente, Loop Pose en los cíclicos, avatar del kick reparado (copiaba uno inexistente). Fallos de la prueba 1: 52 → 32. Poses sin cambios (≤2,76°).
- Menú nuevo `GnoMore > V2 > Campista > Ajustes de importación de Mixamo`.
- **Decidido por Bryan (2026-12-15): no se aplica el avatar único.** El fallo restante de la prueba 1 por avatares distintos queda aceptado como excepción. Contexto: avatar único en T-pose para todos los FBX de Mixamo (lo pide el manual). Está como menú opcional sin aplicar (`Unificar avatar de Mixamo`): probado en dos versiones, deja al campista mirando al cielo o le quita la postura encorvada; aplicarlo exige recalibrar las tablas de poses del builder. Es lo único que sigue fallando en la prueba 1.

## Fase 4: clips (en curso)

Primer intento del animador (sin commit, en el árbol de trabajo):

- `CampistaFinalAnimationBuilder.Feet.cs` (nuevo): grounding por la malla del zapato, pies plantados que no derivan en reposo, zancada que iguala la velocidad del pie de apoyo, pie que avanza más alto en la caminata lenta (1,6 → 7,6 cm), curvas `LeftFootIK`/`RightFootIK` en todos los clips (1 apoyado, 0 levantado; baja en 0,1 s, sube en 0,2 s; salto y caída 0; patada: solo el pie de apoyo).
- Parámetros `LeftFootIK`/`RightFootIK` en el controller (aún nadie los lee: la fase 6 los usará).
- Velocidades naturales medidas y ajustadas en `LocomotionCadence` y en los prefabs Camper y CampistaBot (`_cadence`): caminar 0,45 → 0,56, trotar 1,9 → 2,44, correr 2,8 → 3,28 m/s. QA comprobó que el juego las lee.
- Resultado: penetración y rotación del pie en el tropezón resueltas; la rodilla de la patada baja de 13,7 a 2,1 cm.

QA independiente lo devolvió (corridas `2026-12-15_0357` y `_0358`):

- P0: rodilla volteada en Patada (2,1 cm) y Tropezón (2,3 cm).
- Pie de apoyo de la patada que se hunde y patina en el golpe; pie que avanza rozando el suelo en caminar, trotar y correr.
- Reposo: un pie flota 2–3 cm y deriva hasta 8 cm.
- Saltos de pose en el primer frame de varios clips y giros de 28–47° por frame.

Excepciones de estilo aprobadas por el líder (aplicadas en la prueba 2): derrape (deslizamiento y deriva), salto y caída (todo lo del aire), tropezón y levantarse (deslizamiento con el cuerpo en el suelo), patada (pop y rotación solo de la pierna que patea en el golpe). Rechazadas: pops y giros del derrape, giros de caminar y trotar, pops de la pierna de apoyo de la patada y de alzar gnomo.

Intento 2 entregado (clips regenerados 09:24) y medido en `Logs/anim-qa/2026-12-15_0930`: **devuelto otra vez; los mismos fallos aparecen por tercera vez (línea base, intento 1, intento 2) → parado, se pregunta a Bryan.**

| Prueba 2 (violaciones) | Línea base 0238 | Intento 1 0358 | Intento 2 0930 |
|---|---|---|---|
| Deslizamiento | 2349 | 613 | 899 |
| Deriva por apoyo (peor) | 19,9 cm | 8,2 cm | 4,6 cm |
| Penetración | 4047 | 1 | 2 |
| Flotación en contacto | 221 | 888 | 886 |
| Salto de pose | 43 | 40 | 48 |
| Salto de rotación | 15 | 19 | 64 |
| Rodilla volteada | 28 | 24 | 3 (Tropezón f98, 2,3 cm, al levantarse) |
| Rotación del pie | 24 | 309 | 106 |

Prueba 1: solo falla el avatar (aceptado). Prueba 12: Aterrizaje@0.25 cambió 68° respecto a la referencia (regrabar si se aprueba). Archivos `CampistaFinalAnimationBuilder.Legs.cs` y `.Tmp.cs` son trabajo en curso del animador (el `.Tmp` debe desaparecer antes del commit).

## Cómo retomar en una sesión nueva

1. Abrir la sesión en el worktree `.claude/worktrees/unruffled-goodall-882c52`, rama `claude/campista-ik-calidad`. Su `Library` es una copia de la del proyecto principal (no reimporta). No hay push.
2. Leer este archivo, [manual-calidad.md](manual-calidad.md) (secciones 2.3 a 2.6) e [inventario.md](inventario.md). El diagnóstico está en [qa/diagnostico-inicial.md](qa/diagnostico-inicial.md).
3. Comprobar que no queda Unity abierto sobre el worktree: si existe `Temp/UnityLockfile` y no hay proceso `Unity.exe`, borrarlo.
4. Ver qué dejó la fase 4: `git status` (trabajo sin commit del animador: builder `.Feet.cs`/`.Legs.cs`, `.anim`, controller, prefabs, `LocomotionCadence`, cambios de la sonda de QA). Si el intento 2 no llegó a entregarse, la última medición válida es `Logs/anim-qa/2026-12-15_0358`.
5. Pasar la puerta de la fase 4 con un QA nuevo (subagente distinto del animador): `pwsh Tools/anim-qa.ps1 -Filter "T(0[12]|12).*"` y la suite completa; misma lista de fallas y excepciones de la sección anterior. Si aprueba: borrar `CampistaFinalAnimationBuilder.Tmp.cs`, regrabar la línea base de la prueba 12 (`Docs/animacion-ik/qa/poses-referencia.json`) y hacer el commit de la fase 4 sin los dos `.asset` de fuentes ni `Docs/capturas/`. Si devuelve por tercera vez los mismos fallos, parar y preguntar a Bryan.
6. Seguir con las fases 5, 6 y 7 en ese orden, con el mismo ciclo: un subagente del área cambia (un solo tipo de cambio por iteración, sin commit) → un QA distinto mide con `Tools/anim-qa.ps1` y aprueba o devuelve a la etapa dueña (tabla 2.5 del manual) → commit por fase aprobada. Actualizar este archivo al cerrar cada fase.

Reglas que siguen vigentes: QA nunca es quien hizo el cambio; un frame fuera de umbral fuera de las excepciones aprobadas devuelve la fase; instalar paquetes espera la aprobación de Bryan; no editar escenas ni `Assets/Photon`; las poses aprobadas por Bryan solo cambian si mejoran el contacto conservando silueta y exageración.

## Próximas fases (plan)

- **5. Animator:** guardas en Any State → Patada (hoy corta aterrizaje, tropezón y levantarse, y puede entrar en el aire), interrupciones, histéresis de `IsJump` (o fase 7), parámetros que quedan pegados tras el ragdoll, impaciencia justo después de la patada.
- **6. IK:** reescribir los pies de `CamperIK` como foot placement estándar: peso por pie = estado × curva del clip × contacto, con fundidos (soltar en 2–3 frames, recuperar en 3–6); rayo desde la pose sin IK; altura de suela; pelvis que solo baja; hint de rodilla; rotación a la normal con tope de 45°; anclaje de pie simple. Quitar el suelo de 7 puntos, el pinning en crossfades y el IK de dos huesos en `LateUpdate`, origen de los giros de 180° y de las piernas abiertas.
- **7. Integración:** squash & stretch en un objeto «Visual» padre (no en el transform del Animator) o con el IK calculado en su espacio; mismo ciclo de actualización; giro del modelo compatible con el anclaje.
- **8. QA final:** todas las pruebas, cero P0 y P1, video de cada estado y transición para Bryan; revisión de estilo con el director de animación.
