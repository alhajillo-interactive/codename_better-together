# Sonda de pies: la suela se mide sobre la malla del zapato (QA, 2026-12-15)

## Qué estaba mal

- **Prueba 2 (clip puro, sin CamperIK):** `CamperFootProbe` estimaba la suela bajo el tobillo con `Animator.feetBottomHeight` (y un punto bajo los dedos) calculado en la pose del primer frame. Comparado frame a frame con la malla skinneada real (misma reproducción determinista, corridas `2026-12-15_0347` contra `2026-12-15_0357`), esa estimación quedaba **por encima** de la suela visible: de 0,1 a 15,5 cm (mediana 1,3 cm, p95 8,9 cm; peor en Tropezón, Correr, Patada y Trote). Así que la flotación salía inflada y la penetración quedaba oculta. **La queja del animador era cierta.**
- **Pruebas 3-13 (con CamperIK):** se usaban los 7 puntos `_leftSole/_rightSole` de CamperIK. Están **hasta 3 cm por debajo** de la malla (lo dice también el builder), así que con ellos la prueba 2 marcaba penetración falsa (Idle −2,8 cm). Las pruebas medían la suela con puntos distintos según hubiera IK o no.

## Qué cambió (solo instrumentación de QA)

- `CamperFootProbe` mide ahora la suela sobre **los vértices del zapato**: en `Bind` elige una vez los vértices de cada `SkinnedMeshRenderer` cuyo hueso principal es el pie o uno de sus hijos (la misma selección que `CampistaFinalAnimationBuilder.Feet` `FootRig.FindShoes`, sobre la que el builder apoya los clips), con sus 4 pesos y las bind poses. Cada frame los deforma a mano (skinning lineal, la fórmula de la GPU) en arrays reservados: **sin asignaciones por frame**. La altura es la del vértice más bajo sobre el suelo que tiene debajo (un rayo en el más bajo, plano del suelo, y un segundo rayo si el más bajo sobre ese plano es otro vértice). Velocidad de contacto = ese mismo vértice contra su posición del frame anterior.
- Se descartó `BakeMesh`: con el modelo escalado 1,657 en un padre, ni `useScale` verdadero ni falso daban la escala correcta (la suela salía 0,8 cm abajo o 1,6 cm arriba). Con el skinning a mano el pie de apoyo del Idle queda a +0,10 cm, justo el milímetro al que el test coloca la raíz: coincide con el builder.
- Igual en todas las pruebas (con o sin CamperIK). Los 7 puntos solo quedan como respaldo si el modelo no tuviera malla skinneada, y para el ángulo talón-punta. `CamperQaRig` pasa los puntos de CamperIK a la sonda (`SetSolePoints`) para que ese respaldo sea el mismo en todas.
- `ProbeFrame.HipsHeight` (cadera sobre la raíz) para la excepción «cuerpo en el suelo».

## Excepciones aprobadas por el líder (prueba 2, `AnimQaTests.ClipException`)

Cada una omite solo la métrica nombrada y los frames-pie omitidos se cuentan en las notas del informe:

| Clip | Se omite |
|---|---|
| Derrape | deslizamiento y deriva |
| Salto, Caída | deslizamiento, deriva y flotación |
| Tropezón, LevantarseEspalda, LevantarseBarriga | deslizamiento mientras la cadera está por debajo de 0,6 × largo de pierna |
| Patada | pop y salto de rotación de la pierna que patea (izquierda) entre 0,05 y 0,16 s (los snaps en 0,08 y 0,13 s) |

Rechazadas (siguen contando): pop y rotación del Derrape, saltos de rotación de ~28° en Caminar/Trote, pops de la pierna de apoyo en la Patada y de AlzarGnomo.
