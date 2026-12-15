# Inventario del campista: estados, clips, transiciones, importación y hallazgos

Fase 1 «Preparación» del plan (manual-calidad.md, secciones 2.1, 2.5 y 2.6). Todo está leído de los archivos del repositorio (rama `claude/campista-ik-calidad`), sin abrir Unity. Lo que solo se puede confirmar en el Inspector va marcado como **[verificar en editor]**.

Rutas abreviadas: `Core` = `Assets/_Project/Editor/V2/CampistaFinalAnimationBuilder.Core.cs`, `Clips` = `.../CampistaFinalAnimationBuilder.cs`, `IK` = `Assets/_Project/Scripts/Player/CamperIK.cs`, `Cues` = `.../Player/CamperAnimationCues.cs`, `Move` = `.../Player/PlayerMovement.cs`, `Rag` = `.../Player/CamperRagdoll.cs`, `Bot` = `.../Bot/CampistaBot.cs`, `Ctrl` = `Assets/_Project/Models/V2/CampistaFinal/Animaciones/CampistaFinal.controller`.

---

## 1. Datos del proyecto

| Dato | Valor | Fuente |
| --- | --- | --- |
| Unity | 6000.3.15f1 | `ProjectSettings/ProjectVersion.txt` |
| Pipeline | URP 17.3.0 (`com.unity.render-pipelines.universal`) | `Packages/manifest.json:18` |
| Paquetes relevantes | Cinemachine 3.1.7, Input System 1.19.0, Test Framework 1.6.0. **No** hay Animation Rigging ni Performance Testing instalados. | `Packages/manifest.json` |
| Red | Photon Fusion 2.1.3, modo Shared (la autoridad del campista simula, todos presentan en `Render`) | CLAUDE.md |
| Modelo | `Assets/_Project/Models/V2/CampistaFinal/CampistaFinal.fbx` (GUID `a234c8d9...`), instanciado como prefab anidado dentro de `Camper.prefab` (PrefabInstance con escala local 1,6571 y posición Y −0,0229) y de `CampistaBot.prefab` | `Camper.prefab:10822-10955` |
| Controller | `CampistaFinal.controller` (GUID `95acacad...`), asignado por override `m_Controller` | `Camper.prefab:10894`, `CampistaBot.prefab:922` |
| Avatar | El del propio FBX (`avatarSetup: 1`, «Create From This Model», humanoide). El prefab no lo sobrescribe | `CampistaFinal.fbx.meta` |
| Apply Root Motion | **false** (override explícito en ambos prefabs) | `Camper.prefab:10897`, `CampistaBot.prefab:926` |
| Update Mode / Culling Mode | **No están sobrescritos** en Camper ni en CampistaBot, ni se tocan por código (`grep updateMode/cullingMode` en `Scripts/` = 0). El Animator vive dentro del FBX, así que el valor es el que genera el importador (por defecto Normal / Always Animate). **[verificar en editor]** | prefabs sin `m_UpdateMode`/`m_CullingMode` |
| Optimize Game Objects (FBX del modelo) | **false** (`optimizeGameObjects: 0`), por eso los huesos son accesibles para CamperIK, el ragdoll y los muelles de las gafas | `CampistaFinal.fbx.meta` |
| Otros ajustes del FBX del modelo | `animationType: 3` (Humanoid), `importAnimation: 0`, `animationCompression: 1`, `optimizeBones: 1` (mallas), `humanoidOversampling: 1`, `armStretch/legStretch 0,05`, `hasTranslationDoF 0`, `hasExtraRoot 0`, `isReadable 1` | idem |
| Capa física del campista | Raíz del Camper y del CampistaBot en la capa 8 `Player`; hijos en `Default`. Gnomo = 9, Item = 10 (Wood, Matches, Sausage, Bucket), **Environment = 11** | `TagManager.asset`, prefabs |
| CharacterController | Altura 1,5, radio 0,3, centro Y 0,79, skinWidth 0,03, stepOffset 0,3 | `Camper.prefab:115-121` |
| Componentes de animación en ambos prefabs | `CamperIK` (con `_groundMask` = 0 en el prefab → en `Awake` queda `Environment`, `IK:212-213`), `CamperAnimationCues`, `CamperRagdoll`, `CamperKnockdown`, `CamperGlassesSpring`. El Camper además lleva `PlayerMovement`; el bot lleva `CampistaBot` | `CampistaBot.prefab:509-717`, `Camper.prefab:775` |
| Parámetros del controller | `Movement` f, `PasoVelocidad` f (def. 1), `IsJump` b, `VerticalSpeed` f, `Kick`/`Lift`/`Photo`/`Interact`/`Dash`/`Skid`/`Fidget`/`Trip` triggers, `Carry` b, `Aim` b | `Ctrl:1062-1140` |
| Capas del controller | `Cuerpo` (base, IK Pass = true, peso por defecto 0, que no importa en la capa 0) y `Brazos` (Override, peso 1, máscara `Campista_TrenSuperior`, IK Pass = true) | `Ctrl:1147-1168` |
| Máscara `Campista_TrenSuperior` | Root 0, Body 1, Head 1, LeftLeg 0, RightLeg 0, LeftArm 1, RightArm 1, LeftFingers 1, RightFingers 1, LeftFootIK 0, RightFootIK 0, LeftHandIK 1, RightHandIK 1 | `Campista_TrenSuperior.mask:9` |
| Write Defaults | **false en los 18 estados** (12 de Cuerpo + 6 de Brazos, incluidos `Locomocion` y el estado vacío `Libre`). 0 estados con true | `Ctrl` (18 × `m_WriteDefaultValues: 0`), `Core:657,744,786` |
| IK On Feet (Foot IK de estado) | **false en los 18 estados** (18 × `m_IKOnFeet: 0`) | `Ctrl` |
| Curvas `LeftFootIK` / `RightFootIK` | **0 de 19** clips del juego las tienen; tampoco hay parámetros con ese nombre en el controller | grep en `Animaciones/*.anim` |
| Eventos de animación | 0 en todos los clips (`m_Events: []`) | `*.anim` |
| Blend tree `Locomocion` | 1D por `Movement`: Idle 0, Caminar 0,2, Trote 0,5, Correr 1,0. Umbrales manuales, `TimeScale` 1, `CycleOffset` 0 en todos. El estado usa `speedParameter = PasoVelocidad` | `Ctrl:2225-2290`, `Core:645-658` |
| Quién mueve el cuerpo | `CharacterController.Move` (autoridad), el Animator no mueve nada (root motion apagado) | `Move:762` |

---

## 2. Tabla 2.1 completada con los estados reales

Leyenda de **IK pies HOY** (lo que hace realmente `CamperIK`, en todos los estados salvo que se diga otra cosa):

- **A.** `Feet()` (pasada IK de la capa 0, `IK:389-410`): peso único `_feetWeight` para ambos pies, posición y rotación (`IK:436-437`). Va a 0 a 8/s (0,125 s) solo si `IsJump` es true (`IK:391`) o si el estado actual o el siguiente es `Tropezon`, `LevantarseEspalda` o `LevantarseBarriga` (`IK:393`, `IK:468`); en cualquier otro caso sube a 1. No lee curva por pie ni el estado.
- **B.** Suelo mínimo en `LateUpdate` (`IK:594-604`): siempre activo salvo ragdoll activo (`IK:453`). Solo sube pies; incluso en el aire.
- **C.** Pinning en transiciones (`IK:463`): solo mientras la capa 0 está en transición y no hay `IsJump`; fija el pie plantado y lo suelta en 0,1 s.
- **D.** Separación de pie en balanceo (`_swingClearance`, `IK:585-591`).

«Manos HOY»: Unity hand IK siempre a 0 (`IK:715-716`); `GripHands()` en `LateUpdate` (`IK:733-751`) coloca brazos y dedos sobre la carga **si hay carga** (gnomo en `GnomeCarrier` o `PlayerInteractor.Carried`), con retardo 0,05 s y fundido 0,12 s, sin mirar el estado del Animator. Look-at solo apuntando y sin carga (`IK:718-728`).

| Estado | Capa | Fase | IK pies HOY | IK pies SEGÚN EL MANUAL (propuesta) | IK manos (HOY / manual) | Tiempo guía (manual) | Clip real |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Locomocion (blend tree) | Cuerpo | Reposo (Movement 0) | A=1 ambos, B, D | 1 en ambos | 0 / 0 | Ciclo 2 a 4 s; variación cada 6 a 10 s | `Campista_Idle.anim` ← `mx_reposo.fbx` 0–6,5 s, amplify 1,5; **6,5 s, loop** (`Clips:28`) |
| Locomocion | Cuerpo | Caminar (Movement 0,2) | A=1 fijo (sin curva), B, C en blends, D | Curva `LeftFootIK`/`RightFootIK` por pie (1 apoyo, 0 en vuelo) | 0 / 0 | 0,33 a 0,5 s por paso | `Campista_Caminar.anim` ← `mx_andar.fbx` (2 ciclos de 0–1,2667 s, amplify 1,3); **2,3 s, loop** (`Clips:50`) |
| Locomocion | Cuerpo | Trote (Movement 0,5 = andar normal del juego) | idem | idem, curva por pie | 0 / 0 | 0,33 a 0,5 s por paso | `Campista_Trote.anim` = Mix(Caminar, Correr, 0,5) amplify 1,25; **1,45 s, loop** (`Clips:84`) |
| Locomocion | Cuerpo | Correr (Movement 1) | idem | Curva por pie; 0 en rueda de pies | 0 / 0 | 0,17 a 0,25 s por paso | `Campista_Correr.anim` ← `mx_correr_borracho.fbx` 0–1,8333 s, amplify 1,25; **1,35 s, loop** (`Clips:65`) |
| Salto (despegue) | Cuerpo | Anticipación: no existe (el cuerpo se lanza al pulsar; el clip arranca ya en el estirón) | A baja a 0 en 0,125 s desde `IsJump`; la mezcla de entrada dura 0,08 s, así que los primeros ~0,1 s aún tienen IK parcial | Baja a 0 en 2 a 3 frames (0,08 a 0,1 s), o solapada con el despegue | 0 / 0 | 0,08 a 0,17 s | `Campista_Salto.anim` ← `mx_salto.fbx` 0,72→1,1 s, amplify 1,2, `FlatRoot`+`GroundMesh`; **0,45 s, sin loop** (`Clips:90`) |
| Salto | Cuerpo | Aire (subida y ápice) | A=0 (IsJump), B sigue levantando pies que queden bajo el suelo | 0 | 0 / 0 | Ápice sostenido un poco más | mismo clip, queda congelado en el último frame hasta pasar a Caida/Aterrizaje (no es loop) |
| Caida | Cuerpo | Aire (caída, bucle de aleteo) | A=0, B | 0 | 0 / 0 | (sin guía) | `Campista_Caida.anim` ← `mx_caida.fbx` 0–0,7 s, amplify 1,45, `FlatRoot`; **0,7 s, loop** (`Clips:107`) |
| Aterrizaje | Cuerpo | Contacto y asentamiento | A sube de 0 a 1 en 0,125 s cuando `IsJump` pasa a false (el estado entra con mezcla de 0,05 s). C activo durante la mezcla de entrada | 0 hasta el contacto; sube en 3 a 6 frames | 0 / 0 | Squash corto y asentamiento | `Campista_Aterrizaje.anim` ← `mx_aterrizaje.fbx` 0,3→1,0667 s, amplify 1,15, mezclado hacia reposo; **0,55 s, sin loop** (`Clips:118`) |
| Arranque | Cuerpo | Coil y salida (solo desde reposo ≥0,6 s) | A=1 ambos, B, C | 1 en ambos hasta despegar; luego curva por pie | 0 / 0 | (sin guía; el manual 1.2 pide anticipación visible) | `Campista_Arranque.anim` ← `mx_reposo.fbx` 0–1,2 s + `DashPose`/`DashLegs`; **0,42 s, sin loop** (`Clips:124`) |
| Derrape | Cuerpo | Frenada de talones | A=1 ambos, B, C | 1 en ambos con el pin apagado (el derrape desliza a propósito) | 0 / 0 | (sin guía) | `Campista_Derrape.anim` ← `mx_reposo.fbx` + `SkidPose`/`SkidLegs`; **0,55 s, sin loop** (`Clips:125`) |
| Impaciencia | Cuerpo | Gag de quieto (tras 5 s, luego 7–11 s) | A=1 ambos, B | 1 en ambos | 0 / 0 | Variación de reposo cada 6 a 10 s | `Campista_Impaciencia.anim` ← `mx_reposo.fbx` 0–2,8 s + `FidgetPose`; **2,8 s, sin loop** (`Clips:126`) |
| Tropezon | Cuerpo | Tropiezo, voltereta, suelo, levantarse (gag, 15 % de los derrapes) | A=0 mientras es estado actual o siguiente (fundido 0,125 s al entrar; se queda en 0 durante toda la mezcla de salida y vuelve a subir 0,125 s después). B activo salvo ragdoll. C solo si la cadera está ≥0,5 de pierna sobre el tobillo (`IK:543`) | 0 durante el vuelco; pies 1 al levantarse, con fundido de 3 a 6 frames | 0 / 0 (Brazos cede su peso a 0 en 0,08 s, `Cues:328-337`) | (sin guía) | `Campista_Tropezon.anim` ← `mx_tropezon.fbx` 0,2→3,7 s (mezcla con reposo al final), `GroundMesh`; **2,3 s, sin loop** (`Clips:128`) |
| LevantarseEspalda | Cuerpo | Levantarse tras el ragdoll (de espaldas) | A=0 (estado de vuelco). B **apagado** mientras el ragdoll está en fase GettingUp (`IK:453`) | 0 hasta el último tercio; fundido de salida | 0 / 0 (Brazos a 0) | (sin guía) | `Campista_LevantarseEspalda.anim` ← `mx_levantarse_espalda.fbx` 2,3→5,8 s; **1,4 s, sin loop** (`Clips:210`) |
| LevantarseBarriga | Cuerpo | Levantarse tras el ragdoll (boca abajo) | idem | idem | idem | (sin guía) | `Campista_LevantarseBarriga.anim` ← `mx_levantarse_barriga.fbx` 1,3→5,8 s; **1,4 s, sin loop** (`Clips:214`) |
| Patada | Cuerpo | Carga, golpe, remate | A=1 en **ambos** pies, incluida la pierna que patea (sin guard de aire ni de estado); el pie que patea recibe la altura del suelo bajo su XZ y la inclinación de pendiente (×0,7). B, C en mezclas, D | Pie de apoyo 1; pierna que patea 0 (peso por pie con curva) | 0 / 0 | Golpe en 1 a 2 frames, extremo sostenido breve | `Campista_Patada.anim` ← `campista_kick.fbx` («Kick», 28 frames), amplify 1,45, re-temporizado, `GroundMesh`+`GroundFeet`; **0,8867 s, sin loop** (`Clips:142`) |
| AlzarGnomo | Cuerpo | Agacharse, agarrar, levantarse (solo desde quieto: Movement < 0,2 y sin IsJump) | A=1 ambos, B, C | 1 en ambos | `GripHands` según haya carga (por tiempo, no por fase) / sube a 1 hacia el agarre | Stagger de esfuerzo en 1 s | `Campista_AlzarGnomo.anim` ← `mx_alzar.fbx` 0,5→2,4 s, amplify 1,15, mezclado hacia `mx_cargar`; **1,3 s, sin loop** (`Clips:165`) |
| AlzarBrazos | Brazos | Lo mismo que AlzarGnomo, solo tren superior (con el cuerpo andando o parado) | Piernas = lo de Locomocion/AlzarGnomo (la máscara de Brazos no toca piernas ni FootIK) | 1 o curva (lo que mande el estado de piernas) | 1 en el agarre (`GripHands` cuando hay carga) / 1 en el agarre | (sin guía) | el mismo `Campista_AlzarGnomo.anim` (1,3 s) |
| Cargando | Brazos | Sostener o caminar cargando | idem | 1 o curva | 1 en el agarre / 1 en el agarre | (sin guía) | `Campista_Cargar.anim` ← `mx_cargar.fbx` 0–3 s, amplify 1,2; **1,2 s, loop** (`Clips:182`) |
| Libre | Brazos | Sin movimiento (vacío): se ve la capa base | n/a | n/a | 1 solo si hay carga (por tiempo, no por estado) / n/a | n/a | sin clip (`motion` vacío) |
| Apuntando | Brazos | Cámara arriba, mantenida | Piernas = base | 1 en ambos | 0 salvo carga (en ese caso `holding` apaga el look); look-at 0,9 (cabeza 0,9, torso 0,45) con `Focusing` / 0 | (sin guía) | `Campista_ApuntarCamara.anim` ← `mx_reposo.fbx` 0–1,4 s + `AimPose`; **1,4 s, loop** (`Clips:204`) |
| Foto | Brazos | Disparo y retroceso | Piernas = base | 1 en ambos | 0 salvo carga / 0 | Disparo «pop»: 6, 1 y 7 frames; sostener ≥5 frames | `Campista_SacarFoto.anim` ← `mx_reposo.fbx` 0–0,55 s + `PhotoPose`; **0,55 s, sin loop** (`Clips:205`) |
| Interactuar | Brazos | Inicio, anticipación, acento, asentamiento | Piernas = base | 1 en ambos | `GripHands` solo si hay carga, si no 0 / opcional hacia el objeto | Take: 4, 7 y 7 frames | `Campista_Interactuar.anim` ← `mx_interactuar.fbx` 0,5→2,6 s, amplify 1,2; **0,75 s, sin loop** (`Clips:200`) |
| Ragdoll «Down» (`CamperRagdoll`, `CamperKnockdown`) | (Animator **desactivado**) | Vuelo y suelo, 1,6 s (`_downTime`) | `OnIK` no se llama (Animator off) y `LateUpdate` sale en `IK:453`: sin IK de pies ni de manos | 0 (el rag manda) | 0 / 0 | — | Sin clip; huesos detrás de 11 rigidbodies (`Rag:270-276`) |
| Ragdoll «GettingUp» | Cuerpo | `Animator.enabled = true` + `Animator.Play(LevantarseX,0,0)` sin crossfade (`Rag:383-385`); el ragdoll mezcla huesos snapshot→clip 0,25 s (`Rag:437-447`); dura `max(0,25; 1,4)` = 1,4 s | A=0 (estado de vuelco). B y pin apagados (`IK:453-458`). `GripHands` apagado (`IK:446`) | 0, fundido de salida con 3 a 6 frames al terminar | 0 / 0 | — | `LevantarseEspalda`/`LevantarseBarriga` |

Notas de la tabla:
- «Curva» no existe hoy en ningún clip ni parámetro (ver H1). El peso por pie es una de las dos palancas que faltan para la fila Patada y para el aterrizaje por contacto.
- El manual no tiene filas para Caida, Arranque, Derrape, Impaciencia, Tropezon, Levantarse, Apuntando ni el ragdoll; los «Tiempo guía» vacíos se proponen en la etapa 4.
- Duraciones y bucles verificados en los `.anim` (`m_StopTime`, `m_LoopTime`); todos a 30 fps de muestreo, sin eventos.

---

## 3. Transiciones del controller y quién dispara cada parámetro

Todas con duración fija (`hasFixedDuration`), offset 0. `Cut` = `interruptionSource: Destination` + `orderedInterruption`; el resto de las transiciones no son interrumpibles (`Core:790-796`). «ExitAtEnd» = tiempo de salida calculado para que mezcla + salida terminen con el clip (`Core:825-829`). Los tiempos son mezclas en segundos. Fuente de las columnas: `Ctrl` verificado contra `Core:605-780`; el volcado coincide con el código.

### 3.1 Capa Cuerpo (base)

| Origen | Destino | Condición | Salida (exit time) | Mezcla | Interrumpible |
| --- | --- | --- | --- | --- | --- |
| Locomocion | Caida | `IsJump` y `VerticalSpeed < −1` | no | 0,3 (excepción documentada, `Core:677`) | Sí (Cut) |
| Locomocion | Salto | `IsJump` | no | 0,08 | Sí (Cut) |
| Locomocion | Tropezon | `Trip` | no | 0,2 | No |
| Locomocion | Arranque | `Dash` | no | 0,05 | No |
| Locomocion | Derrape | `Skid` | no | 0,05 | No |
| Locomocion | Impaciencia | `Fidget` | no | 0,2 | Sí |
| Salto | Caida | `VerticalSpeed < −0,5` | no | 0,2 | Sí |
| Salto | Aterrizaje | `IsJump` falso | no | 0,05 | No |
| Caida | Aterrizaje | `IsJump` falso | no | 0,05 | No |
| Aterrizaje | Salto | `IsJump` | no | 0,08 | No |
| Aterrizaje | Locomocion | `Movement > 0,3` | 0,25 / 0,395 / 0,541 / 0,686 / 0,832 (escalera de 5) | 0,2 | Sí |
| Aterrizaje | Locomocion | sin condición | 0,855 (ExitAtEnd) | 0,08 | Sí |
| Arranque | Salto | `IsJump` | no | 0,08 | No |
| Arranque | Locomocion | sin condición | 0,810 | 0,08 | Sí |
| Derrape | Tropezon | `Trip` | no | 0,2 | No |
| Derrape | Salto | `IsJump` | no | 0,08 | No |
| Derrape | Locomocion | sin condición | 0,855 | 0,08 | Sí |
| Derrape | Locomocion | `Movement > 0,6` | no | 0,2 | Sí |
| Impaciencia | Salto | `IsJump` | no | 0,08 | No |
| Impaciencia | Locomocion | sin condición | 0,971 | 0,08 | Sí |
| Impaciencia | Locomocion | `Movement > 0,05` | no | 0,2 | Sí |
| Tropezon | Salto | `IsJump` | no | 0,08 | No |
| Tropezon | Locomocion | sin condición | 0,965 | 0,08 | Sí |
| Tropezon | Locomocion | `Movement > 0,4` | 0,750 / 0,785 / 0,820 / 0,854 / 0,889 / 0,924 / 0,959 (escalera de 7) | 0,2 | Sí |
| LevantarseEspalda | Salto | `IsJump` | no | 0,08 | No |
| LevantarseEspalda | Locomocion | sin condición | 0,943 | 0,08 | Sí |
| LevantarseBarriga | Salto | `IsJump` | no | 0,08 | No |
| LevantarseBarriga | Locomocion | sin condición | 0,943 | 0,08 | Sí |
| Patada | Salto | `IsJump` | no | 0,08 | No |
| Patada | Locomocion | sin condición | 0,910 | 0,08 | Sí |
| AlzarGnomo | Salto | `IsJump` | no | 0,08 | No |
| AlzarGnomo | Locomocion | sin condición | 0,938 | 0,08 | Sí |
| AlzarGnomo | Locomocion | `Movement > 0,3` | no | 0,2 | Sí |
| **Any State** | Patada | `Kick` | — | 0,05 | No; `canTransitionToSelf` = false |
| **Any State** | AlzarGnomo | `Lift` y `Movement < 0,2` y `IsJump` falso | — | 0,08 | No; `canTransitionToSelf` = false |

### 3.2 Capa Brazos

| Origen | Destino | Condición | Salida | Mezcla | Interrumpible |
| --- | --- | --- | --- | --- | --- |
| Libre | AlzarBrazos | `Carry` | no | 0,08 | No |
| Libre | Apuntando | `Aim` y no `Carry` | no | 0,2 | Sí |
| Libre | Foto | `Photo` y no `Carry` | no | 0,05 | No |
| Libre | Interactuar | `Interact` | no | 0,05 | No |
| AlzarBrazos | Cargando | sin condición | 0,938 | 0,08 | Sí |
| AlzarBrazos | Libre | no `Carry` | no | 0,2 | Sí |
| Cargando | Libre | no `Carry` | no | 0,2 | Sí |
| Apuntando | Libre | no `Aim` | no | 0,2 | Sí |
| Apuntando | AlzarBrazos | `Carry` | no | 0,08 | No |
| Apuntando | Foto | `Photo` | no | 0,05 | No |
| Apuntando | Interactuar | `Interact` | no | 0,05 | No |
| Foto | AlzarBrazos | `Carry` | no | 0,08 | No |
| Foto | Apuntando | `Aim` | 0,855 | 0,08 | Sí |
| Foto | Libre | no `Aim` | 1,0 | 0,2 | Sí |
| Interactuar | AlzarBrazos | `Carry` | no | 0,08 | No |
| Interactuar | Libre | sin condición | 0,893 | 0,08 | Sí |

### 3.3 Quién dispara cada parámetro

| Parámetro | Quién lo escribe | Detalle |
| --- | --- | --- |
| `Movement` (f) | Camper: `Move:984` (`SetFloat` con amortiguación `_movementDampUp/Down`, valor replicado `AnimationMovement`, cuantizado a 0,05). Bot: `Bot:1073` (`NetMovement`, amortiguación 0,1) | Lo lee `Cues.UpdateReactions` (`Cues:275`). Camper camina a 0,5 y esprinta a 1 (`Move:778`); el bot calcula lo mismo (`Bot:1050-1053`) |
| `PasoVelocidad` (f) | `LocomotionCadence.Present` (`LocomotionCadence.cs:64`) llamado desde `Move:985` y `Bot:1074` | Suavizado 0,08 s; rango 0,35–1,9; solo gobierna el estado Locomocion (`Core:654-655`) |
| `IsJump` (b) | Camper: `Move:986` ← `AnimationJump` replicado = `!stunned && (jumped \|\| (!isGrounded && !floating))` (`Move:782`). Bot: `Bot:1075` ← `NetAirborne = !isGrounded && _verticalSpeed > 0 \|\| stun` (`Bot:1054`) | También lo leen `IK:391,462` y `Cues:195` |
| `VerticalSpeed` (f) | Solo camper: `Move:988` (velocidad Y presentada, suavizada, `Move:1003-1029`). **El bot no lo escribe** (queda en 0) | |
| `Kick` (trigger) | `Move:1133-1134` dentro de `RPC_PlayKickAnimation` (autoridad → todos); lo llama `CamperKick.cs:135` al hacer clic | **No caduca** (no pasa por `Fire`). El bot no patea |
| `Lift` (trigger) | `Cues:204` al flanco de «cargando» (`Fire`, vida 0,25 s) | Solo avanza la rama Any→AlzarGnomo (quieto y en suelo); si no se cumple, caduca |
| `Carry` (b) | `Cues:229` cada `Render` | Gnomo en brazos o item en manos |
| `Aim` (b) | `Cues:230` (`CamperGaze.Focusing`). El bot no tiene mirada: siempre false | |
| `Photo` (trigger) | `Cues:210` al cambiar `ShotSeq` (camper) o `FlashSeq` (bot), vida 0,25 s | |
| `Interact` (trigger) | `Cues:269` en `RPC_PlayInteract` (autoridad → todos), vida 0,3 s; lo pide `PlayerInteractor.cs:463` | El bot no usa `PlayerInteractor` |
| `Skid` / `Dash` / `Fidget` / `Trip` | `Cues.UpdateReactions` (`Cues:273-324`): Skid (vida 0,2 s, `Cues:286`), Trip (0,3 s, `Cues:291`, 15 % aleatorio determinista), Dash (0,2 s, `Cues:306`), Fidget (0,3 s, `Cues:320`) | Solo si el controller tiene el parámetro `Skid` |
| Capa `Brazos` peso | `Cues:336`: 0 en ragdoll, 0 con Tropezon/Levantarse (actual o siguiente), vuelve a 1 en 0,08 s | |
| Estado directo | `Rag:385`: `Animator.Play(LevantarseEspalda\|LevantarseBarriga, 0, 0)`, sin mezcla | `Rag:270` desactiva el Animator al derribar; `Rag:383` lo reactiva |
| Escala del modelo | `Cues:382`: squash and stretch sobre el `transform` del propio Animator (`Cues:488`) | |

### 3.4 Huecos y combinaciones sin transición

1. **Salto / Caida → Locomocion directo no existe.** Siempre se pasa por Aterrizaje. Un parpadeo de un tick de `IsJump` (ver H2) produce Locomocion→Salto (0,08) → Aterrizaje (0,05) → escalera de salida en ≥0,25 de 0,55 s (0,14 s) + mezcla 0,2: ≈0,4 s de salto/agachado fantasma. Con `Movement ≤ 0,3` solo sale por ExitAtEnd (0,47 s).
2. **Patada desde Any State sin guardas** (`Core:717`): se activa en el aire, en Aterrizaje, en Tropezon y en LevantarseX (los corta). En el aire: Any→Patada (0,05) y enseguida Patada→Salto (`IsJump`, 0,08), así que la patada aérea parpadea. El ragdoll protege al camper (Animator apagado), pero los vuelcos del gag no.
3. **AlzarGnomo desde Any State** sí está guardado (`IsJump` falso y `Movement < 0,2`, `Core:721-724`): si el trigger llega en movimiento o en el aire, **caduca a los 0,25 s sin hacer nada** (el cuerpo no se agacha; solo suben los brazos por la capa Brazos).
4. **Triggers que caducan sin consumirse**: Dash, Skid, Fidget, Trip solo se aceptan desde Locomocion (y Trip también desde Derrape): si el campista está en Aterrizaje, Impaciencia, Patada o AlzarGnomo cuando se disparan, se pierden a los 0,2–0,3 s. `Interact` solo se acepta desde Libre y Apuntando (no desde Cargando ni Foto) y `Photo` solo desde Libre (sin `Carry`) y Apuntando.
5. **`Kick` nunca caduca** (`Move:1133`): mientras una transición no interrumpible está en curso (por ejemplo Locomocion→Tropezon, 0,2 s) el disparo queda a la espera y se consume al terminar, hasta 0,2 s tarde.
6. **Transiciones con exit time + condición** (escaleras de `CancelFrom`, `Core:816-823`): Mecanim solo evalúa la condición en el frame en que se cruza cada `exitTime`, por eso hay 5 o 7 copias. Entre peldaños (≈0,08 s) la orden «moverse» no corta. Es intencional, pero queda como zona de revisión en la prueba 5.
7. **Todas las transiciones de reacción (`Go` sin `Cut`) son no interrumpibles**: Locomocion→Tropezon (0,2 s) ignora un `IsJump` hasta que termina la mezcla; Locomocion→Arranque/Derrape (0,05 s) también. Any→Patada y Any→AlzarGnomo tienen interrupción «Ninguna».
8. **Brazos**: no hay `Cargando → Interactuar/Foto/Apuntando` (cargar manda); `Interactuar` y `Foto` no se interrumpen entre sí; `Libre → Foto` pide `!Carry`, pero `Apuntando → Foto` no.
9. **Reentrada del Animator** tras el ragdoll: con `keepAnimatorStateOnDisable` en su valor por defecto (false) ambas capas vuelven a su estado por defecto al reactivar (Locomocion y Libre); `Play()` corrige solo la capa 0.
10. **Write Defaults**: confirmado **false en todos** (18 de 18). Es coherente, pero el estado vacío `Libre` (sin movimiento) con WD off hace que, al mezclar Libre→clip, los huesos no animados por el clip conserven el valor de la capa base: debe confirmarse con la prueba 5 que no hay pop en la entrada/salida de la capa Brazos **[verificar en editor]**.
11. **Bot**: no escribe `VerticalSpeed` (siempre 0), por lo que `Locomocion→Caida` (`< −1`) y `Salto→Caida` (`< −0,5`) son inalcanzables: el bot se queda en Salto (0,45 s, congelado en el último frame) hasta aterrizar. Además `NetAirborne` es false mientras cae (`_verticalSpeed > 0` en `Bot:1054`), de modo que **el bot no usa Caida/Aterrizaje al caer de un borde: sigue con el blend de locomoción en el aire**.

---

## 4. Importación de Mixamo (prueba 1, lectura de `.meta`)

Carpeta `Assets/_Project/Models/CampistaAnimations/`. Todos los FBX comparten: `animationType: 3` (Humanoid), `humanoidOversampling: 1`, `importAnimation: 1`, `resampleCurves: 1`, `bakeSimulation: 0`, `optimizeGameObjects: 0`, `legacyGenerateAnimations: 4`, `hasExtraRoot: 0` (salvo el kick), `rootMotionBoneName` vacío, `keepOriginalOrientation: 1`, `keepOriginalPositionY: 1`, `keepOriginalPositionXZ: 0`, `heightFromFeet: 0`, `loopBlend: 0` (Loop Pose apagado), `loopBlendOrientation: 1`, `loopBlendPositionY: 1`, `loopBlendPositionXZ: 0`, `mirror: 0`, sin curvas ni eventos, `maskType: 3`, todo el `bodyMask` activo. **Todos** tienen `avatarSetup: 1` (Create From This Model, avatar propio) y `animationCompression: 1` (Keyframe Reduction, error 0,5 de rotación y 0,5 de posición) salvo el kick.

| FBX | Fotogramas (`lastFrame`) | `loopTime` | Usado por el builder para | Avatar |
| --- | --- | --- | --- | --- |
| `mx_reposo` | 365 | sí | Idle, Arranque, Derrape, Impaciencia, Apuntar, Foto, y como pose «hacia reposo» | propio, no T-pose |
| `mx_andar` | 38 | sí | Caminar (y Trote vía Mix) | propio, no T-pose |
| `mx_correr_borracho` | 55 | sí | Correr (y Trote) | propio, no T-pose |
| `mx_correr_lento` | 22 | sí | **No lo usa nadie** (huérfano) | propio |
| `mx_salto` | 65 | no | Salto | propio, no T-pose |
| `mx_caida` | 21 | sí | Caida | propio, no T-pose |
| `mx_aterrizaje` | 32 | no | Aterrizaje | propio, no T-pose |
| `mx_tropezon` | 149 | no | Tropezon | propio, no T-pose |
| `mx_alzar` | 345 | no | AlzarGnomo | propio, no T-pose |
| `mx_cargar` | 189 | sí | Cargar, y destino de la mezcla de AlzarGnomo | propio, no T-pose |
| `mx_interactuar` | 97 | no | Interactuar | propio, no T-pose |
| `mx_levantarse_espalda` | 250 | no | LevantarseEspalda | propio, no T-pose |
| `mx_levantarse_barriga` | 258 | no | LevantarseBarriga | propio, no T-pose |
| `campista_kick` («Kick», `takeName Armature\|ArmatureAction`) | 28 | no | Patada | `avatarSetup: 2` (Copy From Other Avatar); origen `be7d8622f1502f54dbb804028d3d7bef`, que **no aparece en ningún `.meta` del proyecto** (referencia perdida) |
| `CampistaFinal` (el modelo) | — (`importAnimation: 0`) | — | Avatar y malla del juego | propio, creado desde el modelo |

Detalles del kick (`campista_kick.fbx.meta`): `animationCompression: 3` (Optimal), `keepOriginalOrientation: 0` (la orientación se hornea), `loopBlend*` todos false, `hasExtraRoot: 1`, `humanDescription.globalScale: 0,003`, `useFileScale: 1` con `globalScale: 0,3` de importación, hueso raíz `Armature` mapeado a Hips (línea 124).

**Hallazgo de importación (comprobado leyendo el esqueleto guardado en cada `.meta`)**: el avatar de cada FBX Mixamo guarda como esqueleto de referencia la pose del primer fotograma de su propia animación, no una T-pose común. Rotación local de `mixamorig:LeftArm` respecto a identidad: alzar 44°, caida 30°, aterrizaje 29°, correr_borracho 29°, interactuar 28°, levantarse_espalda 58°, levantarse_barriga 39°, reposo 17°, andar 13°, tropezon 20°; el modelo del juego solo 6°. La altura local de la cadera varía de 0,983 (andar) a 1,094 (levantarse_barriga) frente a 0,424 del modelo (escala distinta). Con avatares distintos, y no en T-pose, cada clip cae en el espacio muscular con un desfase propio. El builder lo compensa a mano (por ejemplo «brazos bajados de la bandeja», `Clips:33-35,48-49`, y el `Sign` de `Core:85-87`).

**Foot IK de los clips**:
- Los `.anim` generados contienen las curvas del retargeting de Mixamo `LeftFootT/Q` y `RightFootT/Q` (objetivos IK de pie) y `RootT/Q`, copiadas de la fuente sin recalcular tras amplificar y sumar poses (`Core:120-122,151-197`: `IsMuscle` excluye `T.`/`Q.` pero el bucle las copia tal cual). No contienen `LeftFootIK`/`RightFootIK`.
- Ningún estado tiene «IK On Feet» activo (18 × `m_IKOnFeet: 0`), así que esas curvas no se usan hoy. Si alguien activa Foot IK por estado, el solver usará posiciones de pie obsoletas.
- Ajustes de los `.anim` generados (idénticos en los 19): `m_StopTime` = duración, `m_LoopTime` según la tabla 2, `m_LoopBlend: 0`, `loopBlendOrientation/PositionY: 1`, `loopBlendPositionXZ: 0`, `keepOriginalOrientation/PositionY: 1`, `keepOriginalPositionXZ: 0`, `m_Compressed: 0`, `m_UseHighQualityCurve: 1`, 30 fps. El cierre de ciclo lo hace `CloseSeam` en el código (`Core:266-276`), no «Loop Pose».

---

## 5. Hallazgos

Gravedad: P0 rompe la partida o no se puede jugar; P1 defecto visible frecuente; P2 defecto visible en casos concretos; P3 trampa o deuda. Etapa dueña según manual 2.5: 3 Rig, 4 Clips, 5 Animator, 6 IK, 7 Integración. Ningún P0 encontrado por lectura estática. Todo lo marcado «verificar» se confirma con la instrumentación de la fase 2.

| N.º | Sev. | Etapa | Hallazgo | Evidencia |
| --- | --- | --- | --- | --- |
| H1 | P1 | 6 + 4 | **Peso IK de pies fijo en 1 en casi todos los estados.** Un único `_feetWeight` para ambos pies y posición/rotación; solo baja con `IsJump` o en los 3 estados de vuelco. No lee curvas por pie (no existen: 0 de 19 clips) ni el estado. En patada, alzar, interactuar, apuntar, foto, arranque y derrape la pierna libre recibe también la altura del suelo bajo su XZ y la inclinación de pendiente (×0,7), con lo que la pierna que patea se arrastra hacia un escalón o suelo inclinado | `IK:394`, `IK:429-438`, `IK:468`; `Animaciones/*.anim` sin `LeftFootIK` |
| H2 | P1 | 7 (y 5) | **`IsJump` no tiene histéresis.** `AnimationJump = !stunned && (jumped \|\| (!isGrounded && !floating))` se replica tal cual; en pendientes, escalones o bordes cualquier tick con `isGrounded` false apaga el IK de pies (0,125 s) y lanza Locomocion→Salto→Aterrizaje (≈0,4 s de gag, ver 3.4-1). Es el sospechoso nº 1 de «pop» en la prueba 7 | `Move:782`, `Move:986`, `Core:681,684` |
| H3 | P1 | 3 | **Avatares Mixamo en pose distinta por archivo (no T-pose) y uno con referencia perdida.** 13 avatares «create from this model» con pose de referencia propia (brazo 9°–58°, cadera 0,98–1,09); el kick copia de un avatar cuyo GUID no existe en el proyecto, con `hasExtraRoot: 1` y `globalScale: 0,003`. La prueba 1 falla casi seguro; hoy se compensa con tablas de pose a mano. **[verificar en editor]** Configure Avatar → Pose y aviso en consola del kick | `Mixamo/*.fbx.meta` (bloque `skeleton`), `campista_kick.fbx.meta:1211-1220` |
| H4 | P2 | 5 | **Patada desde Any State sin guardas** (aire, Aterrizaje, vuelcos) y, en el aire, Any→Patada→Salto en menos de 0,15 s. Cortar un Tropezon o un Levantarse a medias con una patada deja el cuerpo saltando de pose | `Core:717`, `Core:702-703` |
| H5 | P2 | 6 | **Dos solvers de pierna apilados y sin hint de rodilla.** La pasada IK de Unity coloca el pie (`Place`) sin `SetIKHintPosition` (0 usos en el proyecto); después `LateUpdate` re-resuelve la pierna con `SolveLeg` usando el plano de flexión animado. Es la razón de apagar el IK en vuelcos (`IK:392`), pero ningún otro estado con pierna recta (patada extendida, aterrizaje) tiene protección contra el volteo de rodilla | `IK:429-438`, `IK:683-703`; grep `SetIKHint` = 0 |
| H6 | P2 | 7 / 5 | **Parámetros obsoletos al reactivar el Animator tras el ragdoll.** `Animator.enabled=false` (`Rag:270`) y, mientras está apagado, `PlayerMovement.Render` y `Cues.Render` no escriben (`CanAnimate` / `UsableAnimator` exigen `isActiveAndEnabled`). Al reactivar (`Rag:383`) pueden quedar `IsJump`, `Carry` y `Movement` de antes del golpe; con `IsJump` true, LevantarseX→Salto (0,08) corta el get-up en 1–2 frames | `Rag:270,383,385`, `Move:952,977`, `Cues:464` |
| H7 | P2 | 6 / 7 | **Raycast del IK.** (a) No golpea al propio campista ni a lo que carga: la máscara es solo `Environment` (capa 11) y el campista está en 8, los items en 10, el gnomo en 9; en `Animator.GetIKPosition` la lectura es del pie animado, no del ya corregido (`IK:415`). (b) Por lo mismo, **pararse sobre un gnomo, un item o un bot no cuenta como suelo** y el pie se hunde. (c) El origen del rayo está 0,45 m sobre la base del personaje (`IK:416`): contra un escalón más alto el rayo nace dentro del collider y atraviesa. (d) `LateUpdate` sí lee el pie ya corregido (`IK:539,599`) por diseño (solo sube) | `IK:212-213,413-427,668-679`, prefabs |
| H8 | P2 | 7 | **Squash sobre el propio transform del Animator.** `_model = animator.transform` y se escala en 3 ejes (`Cues:380-382,488`); `CamperIK` calcula `leg.Length` una vez en `Start` (`IK:308`), con lo que `ToeOff` y el alcance usan una longitud de pierna distinta de la visible durante el squash. El manual recomienda un objeto Visual intermedio | `Cues:380-382,488`, `IK:308,620-623` |
| H9 | P2 | 7 | **Bot sin `VerticalSpeed` y con `IsJump` solo al subir.** Inalcanzables `Caida` y la rama `Locomocion→Caida`; al caer de un borde el bot sigue con el blend de locomoción en el aire; el aterrizaje no suena a «aterrizaje» | `Bot:1054,1073-1075`, `Core:677-683` |
| H10 | P3 | 6 | **Suelo mínimo desactivado durante todo el GettingUp** (1,4 s): `LateUpdate` sale en `IK:453` mientras `IsActive` incluye `GettingUp`; solo protege el `GroundMesh` horneado en el clip. Y al salir de LevantarseX el peso del pie vuelve a subir 0,125 s después de terminar la mezcla | `IK:446,453`, `IK:393` |
| H11 | P3 | 6 | **Altura del suelo relativa a `transform.position.y`.** El CharacterController tiene capsula con base a +0,04 sobre el pivote y skinWidth 0,03, así que en plano el pivote queda ≈1 cm bajo la superficie; `Probe` suma esa diferencia (`hit.y − baseY`) a cada pie siempre. **[verificar en editor]** lectura del offset en suelo plano (debería ser 0) | `IK:396,421`, `Camper.prefab:115-121` |
| H12 | P3 | 5 | **Triggers que caducan** (0,2 a 0,3 s) por no tener transición desde el estado actual: Dash/Skid/Fidget/Trip fuera de Locomocion, Interact en Cargando/Foto, Photo en Cargando, Lift en movimiento o en el aire (ver 3.4-3, 3.4-4) | `Cues:204-210,269,286-320,433-458`, `Core:696-699,773-774` |
| H13 | P3 | 5 | **Interrupciones**: todas las transiciones «snap» y «reacción» son no interrumpibles; Any State→Patada/AlzarGnomo tienen interrupción «Ninguna»; la mezcla Locomocion→Tropezon (0,2 s) no se puede cortar. Escaleras de exit time con huecos de ≈0,08 s | `Core:790-796,816-823`, `Ctrl` (`m_InterruptionSource`) |
| H14 | P3 | 4 / 5 | **Curvas `LeftFootT/Q`/`RightFootT/Q` obsoletas** dentro de los `.anim` (copiadas de Mixamo sin recalcular). Inertes mientras «IK On Feet» siga en false; peligrosas si se activa. También `mx_correr_lento.fbx` sin uso | `Core:120-122`, `Ctrl` (`m_IKOnFeet`) |
| H15 | P3 | 5 | **Write Defaults**: todo false, coherente. Falta confirmar que el estado vacío `Libre` no produce pop en los huesos que el clip de Brazos no anima | `Core:657,744,786`; `Ctrl` |
| H16 | P3 | 7 | **Update Mode / Culling Mode / orden de actualización**: no hay nada fijado por prefab ni por código; el Animator se alimenta en `Render()` de Fusion (`Move:963`, `Cues:182`, `Bot:1067`) y `CamperIK` en la pasada IK y en `LateUpdate`; el squash y el ragdoll también corren en `Update/LateUpdate`. Hay que confirmar el orden real para la prueba 9 y el temblor | `IK:442`, `Rag:Update/LateUpdate`, `Cues:182` |
| H17 | P3 | 6 | **Manos con IK de Unity siempre a 0** (`IK:715-716`); el agarre es un solver propio en `LateUpdate` que no consulta el estado del Animator, solo si hay carga, y no se apaga durante Tropezon (solo durante el ragdoll). Hoy no hay caso reproducible porque el gag no se lanza llevando carga | `IK:446-449,715-716,733-751` |
| H18 | P3 | 3 | **Compresión de los FBX fuente** (Keyframe Reduction, error 0,5° / 0,5 %) se aplica antes de amplificar el movimiento ×1,15–1,45 en el builder; sumado a la pose de referencia distinta (H3) puede dejar contactos sucios que el `GroundFeet` luego «arregla» a mano | `Mixamo/*.fbx.meta` (`animationCompression: 1`), `Clips:28-215` |

### Respuesta a los sospechosos del manual

| Sospechoso del manual | Veredicto por lectura estática |
| --- | --- |
| Peso IK fijo en 1 en salto / patada / interactuar / alzar | **Salto: no** (baja con `IsJump`). **Patada, alzar, interactuar, apuntar, foto, arranque, derrape: sí**, fijo en 1 y sin curva por pie (H1) |
| Raycast que lee el pie ya corregido o choca con el campista | **No choca** (máscara solo `Environment`); el IK de Animator lee el pie animado, no el corregido; `LateUpdate` lee el corregido a propósito. Riesgos reales: H7(b), (c) |
| Transiciones interrumpidas / Any State | Sí: H2 (flicker de IsJump), H4 (patada sin guardas), H12, H13 |
| Write Defaults | **Coherente (todo false)**; solo el caso vacío `Libre` por confirmar (H15) |
| Importación | **Sí, probable fallo de prueba 1** (H3); animationType Humanoid correcto y root motion apagado correcto |
| Hint de rodilla | **No existe** (H5) |

### Pendiente para la fase 2 (QA), por orden

1. Abrir Configure Avatar de 2 o 3 FBX Mixamo y del kick (confirma H3).
2. Registrar `IsJump` y el estado por frame al caminar en pendiente de 15° y 30° y en un escalón de 0,2 m (H2).
3. Registrar `_feetWeight` por frame en patada y aterrizaje (H1).
4. Patada en el aire, en Aterrizaje y en Tropezon (H4).
5. Derribar al campista con `IsJump` activo (H6).
6. Leer Update Mode / Culling Mode del Animator en el Inspector del prefab (datos de la sección 1).
