

# Animaciones del campista con IK: investigación y manual de calidad
 

## Resumen
Los pies del campista casi seguro no se rompen por usar IK, sino por cuándo y cómo se aplica. La fuente más probable es un peso de IK que se queda en 1 en estados que no pisan el suelo, sumado a transiciones interrumpidas y a una configuración de Animator inconsistente.
La recomendación es usar IK solo para apoyar los pies en el suelo (foot placement), nunca como cuerpo completo. El peso de cada pie se calcula como peso del estado × curva del clip × contacto con el suelo, y siempre cambia de forma gradual. La exageración tipo Looney Tunes sale de las poses del clip; el IK solo corrige el contacto.
Sospechosos principales, en orden de probabilidad:

Peso del IK fijo en 1 durante salto, patada, interactuar o alzar gnomo: no hay compuerta por estado, así que el IK pega o estira el pie.

Raycast mal hecho: lee el pie después de que el IK lo movió (bucle de retroalimentación) o choca con el collider del propio campista.

Transiciones interrumpidas o desde Any State: Unity mezcla desde una pose congelada y la caminata pierde el paso.

Write Defaults mezclado (activado en unos estados, desactivado en otros): los valores vuelven a estados viejos; con Animation Rigging además bloquea los pesos.

Importación de Mixamo: un Avatar distinto por cada FBX, la casilla Foot IK activada sin revisar, root motion mal configurado o compresión de animación.

Rodilla sin hint o con hint mal puesto: la pierna gira 360° o la rodilla se voltea.
La Parte 1 resume la investigación con sus fuentes. La Parte 2 es el manual que sigue la sesión de Claude Code en tu computadora. Los espacios ____ son datos de tu proyecto que hay que completar ahí.

## Parte 1. Investigación

### 1.1 IK en Unity: qué sistema usar y cómo
Para un Humanoid de Mixamo con estilo cartoon conviene IK solo de pies (y de manos cuando agarra algo), nunca IK de cuerpo completo, porque pelea con las poses exageradas. Ubisoft llegó a la misma conclusión en Assassin's Creed: el IK reactivo se ve lento y procedural, y debe conservar el detalle de la animación original (GDC, Fitting the World).
 | 
Sistema | 
Cómo funciona | 
Cuándo usarlo
 | 
IK del Animator (Mecanim) | 
Solo Humanoid. La capa necesita IK Pass activado y el script debe estar en el mismo objeto que el Animator. Se usa SetIKPositionWeight, SetIKPosition, SetIKHintPosition y bodyPosition para la pelvis. | 
Opción base para pies y manos del campista. Gratis y ya incluida.
 | 
Animation Rigging | 
Rig Builder agrega restricciones (Two Bone IK, Multi-Aim, Damped Transform) que se aplican después del Animator, en el orden de la jerarquía. | 
Si se quiere look-at, manos sobre objetos o rigs por capas. Sensible a Write Defaults.
 | 
Final IK (pago, US$90) | 
Grounder listo: paso máximo 0,5 m, radio de pie 0,15, rotación máxima del pie 45°, pelvis con amortiguación. | 
Respaldo si el IK propio sigue fallando tras el manual.
 | 
Casilla Foot IK del estado | 
No es apoyo en el suelo: solo lleva el pie retargeteado a la posición del clip original (Unity, Mecanim Humanoids). | 
Decidir estado por estado; puede meter los pies hacia el centro (Animancer).
Reglas del IK del Animator que más se rompen:

OnAnimatorIK se llama una vez por cada capa con IK Pass, así que hay que filtrar por layerIndex o el IK se aplica dos veces (OnAnimatorIK).

Los pesos y objetivos duran un solo frame: se ponen de nuevo en cada llamada.

La pose sin IK se lee con GetIKPosition antes de SetIKPosition; leer el hueso del pie después del IK crea un bucle que hace temblar o derivar el pie (foro Unity).

La altura de la suela está en leftFeetBottomHeight: el objetivo es el punto del raycast más esa altura.

El ejemplo oficial sube el peso del IK con transitionInfo.normalizedTime durante la transición, en vez de saltar de 0 a 1 (AnimatorTransitionInfo).

Humanoid solo anima rotaciones: no guarda escala de huesos ni el giro (twist) de brazos y piernas, y su solver estira la extremidad hasta 5 % para evitar que la rodilla salte (Mecanim Humanoids).
Errores que rompen los pies, con su arreglo:
 | 
Causa | 
Síntoma | 
Arreglo
 | 
Peso del IK en 1 en salto, patada o alzar | 
Pie pegado al suelo o pierna estirada; salto brusco al volver | 
Peso maestro por estado y por contacto con el suelo, con fundido (foro)
 | 
Raycast lee el pie ya corregido | 
Temblor, deriva, pie que alterna entre dos posiciones | 
Leer GetIKPosition antes de corregir
 | 
Raycast choca con el propio campista, o es muy largo | 
Pie que salta a objetos; pierna sobreestirada | 
LayerMask sin el campista; origen ~0,5 m sobre el pie, largo ~0,7 m (Animancer)
 | 
Falta la altura de la suela | 
Pie hundido o flotando | 
Sumar la altura del pie al punto del raycast
 | 
Pelvis que no baja | 
En pendiente o escalón la rodilla salta | 
Bajar bodyPosition al pie más bajo, suavizado (gist)
 | 
Hint de rodilla ausente o mal puesto | 
Rodilla volteada o giro de 360° | 
Hint delante de la rodilla o peso 0; pose de reposo con rodilla algo doblada (foro)
 | 
Write Defaults mezclado | 
Valores que vuelven a estados viejos; con Animation Rigging pesos trabados en 1 | 
Todo activado o todo desactivado; o claves de peso en los clips (staff Unity)
 | 
Transición interrumpida | 
La caminata pierde el paso; el modelo baja un frame | 
Revisar Interruption Source y Any State; actualizar Unity si es el bug UUM-26509 (issue)
 | 
Avatar distinto por cada FBX de Mixamo | 
Pies que flotan, se hunden o apuntan mal | 
Copy From Other Avatar desde el modelo en T-pose (foro)
 | 
Compresión de animación | 
Deslizamiento residual | 
Compresión desactivada en los clips de locomoción (foro)
 | 
Optimize Game Objects activado | 
Objetivos de IK un frame atrasados | 
Desactivarlo (foro)
 | 
Clip sin la curva de peso | 
El parámetro toma su valor por defecto y mezcla raro | 
Poner la curva en todos los clips del conjunto (manual)
Buenas prácticas:

Peso final por pie = peso del estado × curva del clip × contacto con el suelo, cada uno suavizado con MoveTowards.

Dos rayos por pie (talón y punta) dan apoyo más estable; rotar el pie a la normal del suelo con un tope de ~45° y solo mientras está apoyado (Grounder).

Pelvis: por defecto solo baja; sube solo en estados agachados.

Anclar el pie (foot locking) mientras su velocidad es baja y soltarlo al pasar un radio, como el nodo de Unreal (FootPlacement).

Orden: con IK del Animator, los objetivos solo en OnAnimatorIK; con Animation Rigging, objetivos en Update y restricciones de pelvis antes de las de pierna.
Revisión de la importación desde Mixamo:

Descargar el modelo en T-pose con piel, Rig en Humanoid, Enforce T-Pose y pies planos en el suelo.

Todos los FBX de animación con Avatar Definition en Copy From Other Avatar.

Revisar rotaciones pequeñas de pierna y los límites de músculos en el Avatar (foro).

Clips cíclicos con Loop Time y Loop Pose.

Root motion: caminar y correr con rotación e Y horneadas; reposo también con XZ horneado; salto con Y sin hornear y Based Upon Feet (Root Motion).

Translation DoF desactivado salvo que haga falta; Foot IK decidido por estado.

### 1.2 Estilo Looney Tunes y cómo convive con el IK
El estilo Looney Tunes se basa en pocas poses muy fuertes, tiempos exactos al frame y cambios bruscos entre ellas; el IK solo debe ocuparse de que los pies apoyen cuando el personaje está en el suelo. Chuck Jones decía que dirigir es dibujar las poses clave y que hay que saber qué pasa en cada 1/24 de segundo (Animated Views); de Tex Avery aprendió que un solo frame separa un chiste que funciona de uno que no (Cartoon Brew).
Recursos del estilo y su equivalente en 3D:
 | 
Recurso | 
Qué es | 
Cómo se hace en Unity
 | 
Take | 
Reacción en 4 poses: inicio, anticipación contraria, acento extremo y asentamiento. A 24 fps: 4, 7 y 7 frames; la versión "pop" usa 6, 1 y 7 (School of Motion) | 
Clip con poses clave; IK de pies apagado durante el acento
 | 
Wild take | 
Ojos o mandíbula que se deforman fuera de la realidad; funciona por lo repentino, el ojo necesita unos 5 frames para registrarlo (Cartoon Brew) | 
Blendshapes de cara o un hueso extra no Humanoid
 | 
Smear y múltiples | 
Intermedio estirado como desenfoque, o la extremidad repetida, casi siempre en 1 frame (Bloop, Wikipedia) | 
Shader de vértices que estira la malla hacia la posición anterior del hueso (mome36)
 | 
Squash and stretch | 
Aplastar y estirar conservando el volumen | 
Escalar un objeto padre "Visual" sobre la malla (y = s, x = z = 1/√s), porque Humanoid no escala huesos (issue Unity)
 | 
Stagger | 
Temblor entre una pose extrema y otra más extrema, solo funciona en 1s (Acme Punched) | 
Clip corto o ruido procedural en la columna
 | 
Caminata con doble rebote | 
El cuerpo baja en el contacto, sube, vuelve a bajar a mitad de paso y sube; 10 frames por paso suena enérgico (John K) | 
El rebote viene del clip; la pelvis del IK solo compensa el terreno
 | 
Rueda de pies | 
Torso quieto y piernas convertidas en una rueda borrosa a máxima velocidad (TV Tropes) | 
Smear en piernas e IK de pies en 0
 | 
Animar en 2s | 
Mantener cada pose 2 frames da el aspecto dibujado; Spider-Verse animó casi todo en 2s (AWN) | 
Escalonar solo la pose; el IK, la física y el movimiento siguen a velocidad completa
Tiempos de referencia a 24 fps (convertir a segundos para el juego): 4 frames por paso es carrera muy rápida, 6 carrera, 8 caminata cartoon, 12 caminata natural y 16 paseo. Richard Williams recomienda animar las carreras siempre en 1s (resumen de Williams).
En un juego, la anticipación compite con la respuesta al control. Jonathan Cooper propone marcar un frame desde el que el jugador recupera el control, para que el remate solo se vea completo si no hay otra entrada; un golpe en 2 frames se lee mucho más rápido que en 5 (Game Developer). Hi-Fi Rush dejó sin retraso el salto, el dash y el movimiento porque retrasarlos se sentía restrictivo (Unreal). El coyote time de los plataformas debe su nombre al Coyote que corre en el aire (Kottke).
Regla de convivencia con el IK:

IK encendido solo en contactos: reposo, fases de apoyo de caminar y correr, postura de alzar gnomo, interactuar y sacar foto.

IK en 0 en anticipación de salto, todo el aire, la patada desde la carga hasta el remate (salvo el pie de apoyo), takes extremos que estiran o despegan las piernas, smears, salidas en zip y staggers. Un take suave como el de interactuar mantiene los pies en 1.

Bajar rápido y subir despacio: soltar el peso en 2 a 3 frames al despegar y recuperarlo en 3 a 6 frames después del contacto del aterrizaje.

El squash va después del IK, o el objetivo se calcula en el espacio del objeto escalado; si no, el IK "corrige" la pierna aplastada y rompe el pie.

### 1.3 Shaders y herramientas para todo el personaje
Con herramientas gratis se cubre casi todo; lo pagado solo hace falta si el IK propio o el Animator siguen fallando. Precios y compatibilidad tal como aparecían en sus páginas en diciembre de 2026; antes de instalar, confirmar la versión de Unity y el pipeline del proyecto (Built-in, URP o HDRP): ____.
 | 
Herramienta | 
Precio | 
Qué resuelve | 
Nota
 | 
Animation Rigging 1.4 | 
Gratis | 
IK de manos, look-at, pies por restricciones | 
Versión publicada para Unity 6
 | 
Grounder | 
Gratis (MIT) | 
Ejemplo de apoyo de pies con Animation Rigging y curvas FootUp | 
Referencia, no producto mantenido
 | 
Unity Toon Shader (UTS3) | 
Gratis | 
Sombreado cel, luz de borde y contorno por casco invertido | 
En preview; desde 0.13 pide Unity 6
 | 
Flat Kit | 
US$39,90 | 
Cel shading y contornos | 
Unity 6 confirmado en Built-in y URP
 | 
Shader de smear | 
Gratis | 
Estirar la malla en movimientos rápidos | 
Escrito para Built-in; hay que portarlo y no compila tal cual
 | 
Anime Speed Lines | 
Gratis | 
Líneas de velocidad para dash e impactos | 
Probado en 2020.3 a 2021.3
 | 
DOTween | 
Gratis | 
Squash and stretch del objeto Visual, rebotes | 
Soporta Unity 6
 | 
Cinemachine Impulse | 
Gratis | 
Temblor de cámara al aterrizar o golpear | 
Oficial
 | 
Unity Recorder | 
Gratis | 
Grabar video y clips para revisar frame a frame | 
Oficial
 | 
Blender + retarget de Rokoko | 
Gratis | 
Limpiar contactos de pies de Mixamo antes de exportar | 
Fuera de Unity
 | 
Cascadeur | 
Gratis para probar; Indie US$8 a 19 al mes para exportar FBX | 
Poses de salto y takes con física creíble | 
Fuera de Unity
 | 
Final IK | 
US$90 | 
Grounder e Interaction System maduros | 
Unity 6 listado
 | 
Animancer | 
Lite gratis, Pro US$90 | 
Reemplaza transiciones frágiles del Animator por código | 
Probado en 2022.3 y 6000.0
 | 
Magica Cloth 2 | 
US$35 | 
Movimiento secundario de sombrero, mochila o pelo | 
Unity 6 no aparece en la página
 | 
ALINE | 
US$24,90 | 
Dibujar rayos, objetivos y pesos también en builds | 
Opcional
Tres cuidados al usarlas con el IK:

Squash and stretch: Humanoid ignora la escala de huesos, así que se hace en el objeto Visual y los objetivos del IK quedan en espacio de mundo.

Animar en 2s: no escalonar todo el Animator, porque el IK y el root motion también saltarían; escalonar solo la pose y dejar IK, física y movimiento a velocidad completa (foro Unity).

Hit-stop (congelar 0,03 a 0,15 s en un golpe): el IK y los huesos elásticos deben respetar el mismo tiempo escalado, o los pies tiemblan durante la pausa (Uhiyama Lab).

### 1.4 Cómo trabaja un departamento de animación
En un estudio, cada problema del campista tiene un dueño distinto: el clip es del animador, el avatar del rigger, y el Animator con el IK del animador técnico. El animador técnico es el puente entre animación y programación y es quien "conecta las acciones del jugador con las animaciones" (Dambuster, ScreenSkills).
 | 
Rol | 
Responsabilidad | 
En este proyecto
 | 
Director o líder | 
Lista de animaciones, revisión diaria y devolución de trabajo con notas (Dambuster) | 
Inventario de estados y aprobación final
 | 
Rigger o TD de personaje | 
Rig, avatar, deformaciones, validación de importación (PlayStation) | 
Avatar Humanoid de Mixamo y ajustes de importación
 | 
Animador de gameplay | 
Clips, ciclos, implementación y depuración en el motor (Naughty Dog) | 
Calidad de cada clip, contactos de pies, curvas
 | 
Animador técnico | 
Máquina de estados, mezclas, IK y sistemas procedurales | 
Animator Controller, capas y script de IK
 | 
Programación e integración | 
Velocidad del controlador acorde al paso, entradas, eventos | 
Movimiento del campista y disparadores
 | 
QA de animación | 
Probar combinaciones de estados y clasificar bugs (MoCap Online) | 
Escena de pruebas, métricas y reportes
El flujo de producción va por etapas: encargo, captura o animación, retarget, limpieza (apoyo de pies, root motion, ciclos), implementación en el motor, revisión en contexto, QA y cierre (MoCap Online). Si algo se siente mal, se vuelve al bloqueo de poses y no se pule encima (Game Developer, Game Anim). id Software probó cada movimiento de DOOM: The Dark Ages varias veces en el motor antes de darlo por terminado (80.lv).
Gravedad de los bugs de animación (MoCap Online):

P0: T-pose, personaje atascado en un estado, eventos que rompen el juego. Siempre bloquea.

P1: deslizamiento de pies grave, atravesar objetos de forma persistente, saltos de pose evidentes. Casi siempre bloquea.

P2: mezclas raras sutiles, temblor leve. Se arregla si hay tiempo.

P3: atravesar algo un instante en acción rápida. Se anota y se pospone.
Un buen reporte lleva título, categoría, gravedad, pasos para reproducirlo, resultado actual y esperado, frecuencia y un video (Game Developer). Los errores típicos de mezcla incluyen leer la palanca antes de que se asiente y mezclar desde un clip que se quedó sin frames (Delannoy). Ninguna fuente da tolerancias numéricas: el manual las define en la sección 2.3.

### 1.5 Cómo depurar animaciones e IK en Unity
La depuración empieza aislando el problema: si el clip solo, sin máquina de estados ni IK, se ve bien, el error está en el Animator o en el script (MoCap Online).
 | 
Herramienta | 
Para qué sirve
 | 
Ventana Animator en Play | 
Ver en vivo el estado activo, el progreso de la transición y los parámetros; con el candado no cambia de controlador (manual)
 | 
Gráfico de transición | 
Una línea blanca muestra el contacto de cada pie; debe ser suave para evitar deslizamientos y saltos
 | 
StateMachineBehaviour | 
Registrar entrada y salida de cada estado con su frame; OnStateIK corre en el paso de IK
 | 
GetAnimatorTransitionInfo | 
Saber qué transición corre, si viene de Any State y en qué punto va
 | 
Debug.DrawRay | 
Dibujar el rayo de cada pie, la normal del suelo, el objetivo y el pie sin IK
 | 
Bone Renderer y Rig Effectors | 
Ver huesos y objetivos de Animation Rigging (manual)
 | 
GameObjectRecorder y Recorder | 
Grabar la pose final ya corregida por el IK y revisarla frame a frame; usar compresión desactivada o sin pérdida
 | 
Time.timeScale | 
Cámara lenta (por ejemplo 0,1) si el Animator está en modo Normal (Animator)
 | 
PlayableGraph Visualizer | 
Ver qué clip domina en una mezcla rota; paquete descontinuado, puede no andar en Unity 6
 | 
Unity Test Framework e InputTestFixture | 
Pruebas automáticas en Play mode que simulan el control y miden los pies
Trampas del Animator que rompen poses:

Interrupciones: al interrumpir, Unity guarda la pose de ese momento y mezcla desde esa foto congelada, no desde el movimiento vivo (blog Unity).

Any State: sus transiciones van primero; con Can Transition To Self activado y un bool sostenido, el estado reinicia cada frame (API).

Has Exit Time: las condiciones solo se revisan después del tiempo de salida.

Write Defaults: mezclarlo hace que valores vuelvan a estados viejos (VRCFury).

Modo de actualización: el Animator, el movimiento del controlador y los rayos del IK deben ir en el mismo ciclo (Normal o física) o los pies tiemblan.

Desactivar el objeto: keepAnimatorStateOnDisable viene en falso y borra el estado al apagar y prender (API).
Medidas que usa la investigación académica para la calidad del movimiento:

Deslizamiento: velocidad del pie mientras está en contacto. NVIDIA considera contacto altura menor a 0,05 m y cuenta como deslizamiento si supera 0,2 m/s (Kimodo).

Penetración y flotación: profundidad bajo el suelo y distancia sobre él, en mm (PhysDiff).

Temblor (jitter): derivada de la aceleración (jerk) de las articulaciones (AGRoL, encuesta).

Mezclas: Daniel Holden muestra que los fundidos largos causan deslizamiento y sensación blanda (Dead Blending), y que el deslizamiento nace cuando el desplazamiento por código y el de la animación no coinciden (Holden).

## Parte 2. Manual de calidad del campista

### 2.1 Inventario de estados y transiciones
Cada estado del campista tiene un peso de IK definido por fase; ese peso es el contrato que el animador técnico implementa y QA verifica. "Curva" significa que el peso viene de la curva LeftFootIK o RightFootIK del clip (1 cuando el pie apoya, 0 cuando se levanta). Los tiempos son una guía de estilo a partir de la Parte 1.2 y se ajustan en el juego.
 | 
Estado | 
Fase | 
IK pies | 
IK manos | 
Tiempo guía | 
Clip real en el proyecto
 | 
Reposo | 
Ciclo | 
1 en ambos | 
0 | 
Ciclo de 2 a 4 s; variación cada 6 a 10 s | 
____
 | 
Caminar | 
Ciclo | 
Curva por pie | 
0 | 
0,33 a 0,5 s por paso (8 a 12 frames a 24 fps) | 
____
 | 
Correr | 
Ciclo | 
Curva por pie; 0 en rueda de pies | 
0 | 
0,17 a 0,25 s por paso | 
____
 | 
Saltar | 
Anticipación | 
Baja a 0 en 2 a 3 frames | 
0 | 
0,08 a 0,17 s, o solapada con el despegue | 
____
 | 
Saltar | 
Aire (subida, ápice, caída) | 
0 | 
0 | 
Ápice sostenido un poco más | 
____
 | 
Saltar | 
Aterrizaje | 
0 hasta el contacto; sube en 3 a 6 frames | 
0 | 
Squash corto y asentamiento | 
____
 | 
Patada | 
Carga, golpe, remate | 
Pie de apoyo 1; pierna que patea 0 | 
0 | 
Golpe en 1 a 2 frames, extremo sostenido breve | 
____
 | 
Alzar gnomo | 
Agacharse y agarrar | 
1 en ambos | 
Sube a 1 hacia el agarre | 
Stagger de esfuerzo en 1s | 
____
 | 
Alzar gnomo | 
Sostener o caminar cargando | 
1 o curva | 
1 en el agarre | 
____ | 
____
 | 
Alzar gnomo | 
Soltar o lanzar | 
1 | 
Baja a 0 | 
____ | 
____
 | 
Interactuar | 
Inicio, anticipación, acento, asentamiento | 
1 en ambos | 
Opcional hacia el objeto | 
Take: 4, 7 y 7 frames | 
____
 | 
Sacar foto | 
Subir cámara, disparo, sostener | 
1 en ambos | 
0 | 
Disparo "pop": 6, 1 y 7 frames; sostener al menos 5 frames | 
____
 | 
____ | 
____ | 
____ | 
____ | 
____ | 
____
 | 
____ | 
____ | 
____ | 
____ | 
____ | 
____
Transiciones que siempre se prueban, cada una iniciada en distintos momentos del paso (pie izquierdo apoyado, pie derecho apoyado, ambos en el aire):
 | 
De | 
A | 
Qué se revisa
 | 
Caminar o correr | 
Interactuar | 
El pie no gira ni se hunde; el peso del IK no salta
 | 
Interactuar | 
Caminar | 
La caminata retoma el paso sin deslizar
 | 
Caminar o correr | 
Saltar | 
El IK suelta antes del despegue
 | 
Saltar | 
Caminar, correr o reposo | 
El IK vuelve solo después del contacto y sin pop
 | 
Caminar | 
Patada | 
Pie de apoyo firme, pierna que patea libre
 | 
Cualquiera | 
Alzar gnomo y soltar | 
Manos al agarre sin estirar los brazos; pies estables
 | 
Cualquiera | 
Sacar foto | 
Pies estables durante la pose sostenida
 | 
Reposo | 
Caminar y caminar a correr | 
Sin deslizamiento en el cambio de velocidad
 | 
Cualquiera | 
Mismo estado (reentrada desde Any State) | 
No reinicia cada frame
 | 
Cualquiera | 
Interrupción en medio de una transición | 
No congela la pose ni baja el modelo un frame
 | 
____ (estados no documentados) | 
____ | 
____
Antes de tocar nada, la sesión de tu computadora completa en estas tablas los estados, clips y transiciones reales del Animator Controller, incluidos los que hoy no están documentados.

### 2.2 Bocetos de poses clave
Cada boceto muestra la pose clave que debe leerse en silueta y el estado del IK en cada pie; el animador ajusta el clip a esa lectura y el animador técnico programa los pesos tal como se ven aquí.
Son esquemas de línea de acción, no el diseño del personaje. Si una pose del juego no se parece a su boceto, la diferencia se anota como observación de estilo en la prueba 14.

### 2.3 Métricas de calidad y umbrales
Una animación aprueba solo si cumple todas las métricas en todas las pruebas; un solo frame fuera de umbral la devuelve de etapa. Los umbrales de contacto vienen de NVIDIA; el resto son propuestos para este proyecto porque ninguna fuente publica tolerancias para personajes cartoon, y se ajustan tras la primera medición.
Las distancias están pensadas para una pierna adulta de 0,9 m. Se multiplican por k = largo de pierna del campista ÷ 0,9. Largo de pierna del campista (cadera a tobillo): ____ m. k = ____.
 | 
Métrica | 
Cómo se mide | 
Aprueba si | 
Si falla
 | 
Contacto del pie | 
Altura del pie < 0,05 m × k en este frame y el siguiente (NVIDIA) | 
Definición que usan las demás métricas | 
—
 | 
Deslizamiento | 
Frames en contacto con velocidad horizontal del pie > 0,2 m/s × k | 
2 % o menos de los frames de contacto | 
P1
 | 
Deriva por apoyo | 
Desplazamiento horizontal del pie durante un mismo apoyo | 
1 cm × k o menos | 
P1
 | 
Penetración | 
Suela por debajo del suelo | 
0,5 cm o menos | 
P1
 | 
Flotación en contacto | 
Suela por encima del suelo mientras debería apoyar | 
1 cm o menos | 
P2 (P1 si es visible a velocidad normal)
 | 
Salto de pose (pop) | 
Cambio de posición del pie entre frames | 
3 veces la velocidad esperada × dt o menos | 
P1
 | 
Salto de rotación | 
Cambio de rotación de cadera, rodilla o tobillo entre frames, fuera de smears autorizados | 
25° o menos por frame | 
P1
 | 
Rodilla volteada | 
La rodilla apunta hacia atrás respecto al frente del campista | 
Nunca | 
P0
 | 
Pierna sobreestirada | 
Distancia cadera a tobillo frente al largo de pierna | 
100 % o menos | 
P1
 | 
Rotación del pie | 
Ángulo del pie respecto a la normal del suelo mientras apoya | 
45° o menos | 
P2
 | 
Cambio del peso del IK | 
Diferencia del peso entre frames | 
Nunca de 0 a 1 de golpe: mínimo 3 frames de fundido | 
P1
 | 
IK en el aire | 
Peso del IK de pies en fases aéreas | 
Exactamente 0 | 
P1
 | 
Temblor en reposo | 
Movimiento del pie apoyado en reposo | 
Menos de 1 mm por segundo | 
P2
 | 
Estado atascado o T-pose | 
El estado esperado no llega o aparece la pose base | 
0 casos | 
P0
 | 
Costo del IK | 
Tiempo por frame en el Profiler | 
0,2 ms o menos por campista (confirmar en la máquina objetivo: ____) | 
P2
Además de lo numérico, cada animación pasa una revisión visual de estilo: silueta legible en las poses clave, exageración coherente con el resto del juego, takes y acentos con los tiempos del inventario, y control devuelto al jugador en el frame acordado.

### 2.4 Lista de pruebas
Todas las pruebas corren en una escena de pruebas dedicada con suelo plano, pendientes, escalón, borde y objetos interactivos; las marcadas como automáticas son pruebas de Play mode que se corren tras cada cambio.
 | 
N.º | 
Prueba | 
Cómo | 
Tipo
 | 
1 | 
Importación | 
Revisar que todos los FBX usen el Avatar del modelo en T-pose, ajustes de root motion, Loop Pose y compresión | 
Script de editor
 | 
2 | 
Clip aislado | 
Reproducir cada clip sin máquina de estados ni IK y medir contacto y deslizamiento del clip puro | 
Automática
 | 
3 | 
Estado por estado | 
Entrar a cada estado del inventario y medir todas las métricas durante 3 ciclos | 
Automática
 | 
4 | 
Matriz de transiciones | 
Cada transición de la tabla 2.1, iniciada cada 0,05 s a lo largo del ciclo de caminata | 
Automática
 | 
5 | 
Interrupciones | 
Disparar una segunda acción en medio de cada transición | 
Automática
 | 
6 | 
Botones en ráfaga | 
Pulsar saltar, interactuar y patear al azar durante 60 s con InputTestFixture | 
Automática
 | 
7 | 
Terreno | 
Caminar y correr en pendientes de 15° y 30°, escalón de 0,2 m, borde y suelo irregular | 
Automática y visual
 | 
8 | 
Peso del IK | 
Registrar el peso de cada pie por frame y comprobar las reglas de la tabla 2.1 | 
Automática
 | 
9 | 
Desactivar y activar | 
Apagar y prender el campista o su Animator en medio de una acción | 
Automática
 | 
10 | 
Cámara lenta | 
Revisar cada transición a timeScale 0,1 con los rayos y objetivos dibujados | 
Visual
 | 
11 | 
Frame a frame | 
Grabar con Recorder y revisar las transiciones problemáticas cuadro por cuadro | 
Visual
 | 
12 | 
Poses de referencia | 
Comparar cada estado contra una grabación aprobada, hueso por hueso, con tolerancia | 
Automática
 | 
13 | 
Rendimiento | 
Medir el costo del IK con la herramienta de pruebas de rendimiento | 
Automática
 | 
14 | 
Estilo | 
Revisar silueta, tiempos y exageración contra los bocetos de la sección 2.2 | 
Visual
 | 
15 | 
____ | 
____ | 
____
Cada bug encontrado se registra con título, estado y transición, gravedad (P0 a P3), pasos para reproducirlo, frecuencia, valor de la métrica que falló y video. Cada bug arreglado suma una prueba automática que lo reproduce, para que no vuelva.

### 2.5 Departamento por áreas y puertas de calidad
Cada área es un subagente con una sola responsabilidad, y QA es siempre un subagente distinto del que hizo el cambio. Cualquier falla, por mínima que sea, devuelve el trabajo a la etapa dueña de la causa y vuelve a pasar por todas las puertas siguientes.
A qué etapa vuelve cada tipo de falla:
 | 
Falla | 
Vuelve a
 | 
Avatar, escala, rotación o ajustes de importación | 
3. Rig e importación
 | 
Contacto mal en el clip puro, ciclo con salto, falta la curva de IK, silueta o tiempos fuera de estilo | 
4. Clips
 | 
Pop en una transición, estado atascado, reentrada, Write Defaults | 
5. Animator
 | 
Pie hundido o flotando, rodilla volteada, peso que salta, temblor del IK | 
6. IK
 | 
Deslizamiento por velocidad del controlador, temblor por ciclo de actualización, squash que arrastra el IK | 
7. Integración

### 2.6 Plan de implementación para Claude Code
La implementación primero mide y después arregla, una etapa a la vez, y ninguna etapa avanza sin que el agente de QA la apruebe con las métricas de la sección 2.3. Esta parte la sigue la sesión de Claude Code en tu computadora, con un subagente por área.
Reglas de trabajo para todas las fases:

Una rama de git nueva y un commit por etapa aprobada, para poder volver atrás.

El agente que hace un cambio nunca se aprueba a sí mismo: QA es un subagente aparte que solo mide y reporta.

Un solo tipo de cambio por iteración, para saber qué arregló o rompió cada cosa.

Ante cualquier falla, el líder devuelve el trabajo a la etapa dueña de la causa, no a la última.

Si un mismo bug vuelve 3 veces, la sesión se detiene y te pregunta antes de seguir.

Instalar paquetes o assets (pagos o gratis) espera tu aprobación.
Fases:

Preparación (líder). Anotar versión de Unity y pipeline, crear la rama y completar las tablas de la sección 2.1 leyendo el Animator Controller, los clips y los scripts de IK reales, incluidos los estados no documentados.

Instrumentación y diagnóstico (QA). Agregar un registro de estados por frame, un panel en pantalla con estado, transición y pesos del IK, los rayos dibujados y una sonda que guarde por frame la posición, altura y velocidad de cada pie en CSV. Correr las pruebas 1 a 13 sin arreglar nada y entregar la lista de bugs con gravedad.

Rig e importación (rigger). Avatar único desde la T-pose, ajustes de root motion, loops, compresión y Foot IK por estado. Puerta: pruebas 1 y 2.

Clips (animador). Curvas LeftFootIK y RightFootIK en todos los clips, contactos limpios, ciclos sin salto y tiempos según el inventario. Puerta: prueba 2 y revisión de estilo.

Animator (animador técnico). Write Defaults coherente, transiciones de 0,1 a 0,25 s, interrupciones y Any State revisados, capas con IK Pass solo donde corresponde. Puerta: pruebas 3, 4 y 5.

IK (animador técnico). Peso = estado × curva × contacto con fundidos, rayos sin el campista, altura de suela, pelvis que baja, hint de rodilla, anclaje de pie y manos al agarre del gnomo. Puerta: pruebas 3 a 8.

Integración (programación). Velocidad del controlador acorde al paso, mismo ciclo de actualización para Animator, movimiento y rayos, squash en el objeto Visual. Puerta: pruebas 6, 7, 9 y 13.

QA final. Todas las pruebas de la sección 2.4, cero P0 y cero P1 abiertos, y un video de cada estado y transición para que lo apruebes.

Pulido cartoon (opcional, después de aprobar). Shader toon, smear, líneas de velocidad, squash and stretch e impactos, volviendo a correr todas las pruebas.
Texto para iniciar la sesión en tu computadora (completar los espacios):

## Fuentes
Cada dato de la Parte 1 lleva su fuente enlazada junto al texto. Estas son las principales, consultadas en diciembre de 2026.
IK en Unity

IK del Animator (Mecanim) y OnAnimatorIK, manual de Unity

Animation Rigging, manual del paquete

Mecanim Humanoids, blog de Unity

Fitting the World, charla de Ubisoft en GDC

Grounding de Final IK y Grounder

IK en terreno irregular, Animancer
Estilo Looney Tunes

Chuck Jones, Animated Views

Historia de los wild takes, Cartoon Brew

Cómo animar takes, School of Motion

El arte de los smear frames, Bloop

Caminata con doble rebote, John Kricfalusi

Los 12 principios en videojuegos, Game Developer
Shaders y herramientas

Unity Toon Shader, Unity Recorder y Cinemachine Impulse, manuales de Unity

Shader de smear y smear en Unity

DOTween y Flat Kit
Departamento de animación y QA

Animación técnica, Dambuster Studios

Guía de QA de animación y pipeline de animación, MoCap Online

Cómo reportar bugs, Game Developer

Animaciones de DOOM: The Dark Ages, 80.lv
Depuración y métricas

Interrupciones de transición, blog de Unity

Métricas de Kimodo, NVIDIA

PhysDiff, métricas de penetración y flotación

Dead Blending, Daniel Holden

Pruebas de Input System, manual de Unity