# GnoMore Campers: «La Lista de Travesuras»

Diseño en papel para corregir antes de implementar. Sale de la primera versión del juego y de los comentarios de Bryan tras jugar. Los números de balance son valores iniciales sin probar. Velocidades, alturas y sistemas existentes salen del proyecto actual.

---

## 1. El juego en una frase
**Un campista zorro solo quiere cenar tranquilo, y tres gnomos, agentes del caos, deben arruinarle la noche completando juntos una travesura tras otra.**

### Historia
Cada año un campista instala su caravana en el Claro de los Gnomos y arma una cena perfecta. Los gnomos, indignados, celebran su fiesta nacional: la Noche de las Travesuras. Para ser leyenda deben completar la Gran Lista antes de que él se coma la salchicha.

### Fantasía de cada bando
- **Gnomos:** banda de gamberros que planea, distrae, engaña y se ríe del campista.
- **Campista:** el pobre tipo de dibujos animados que intenta cenar, pierde la paciencia y persigue a esas pequeñas pestes.

---

## 2. El corazón social
La lista de Goose por sí sola permitiría que cada gnomo fuera a lo suyo. Estas cinco reglas lo impiden:

| # | Regla | Efecto social |
| --- | --- | --- |
| 1 | **Solo hay una travesura activa.** Las siguientes no se revelan hasta terminarla. | Los tres van al mismo sitio y persiguen lo mismo |
| 2 | **Cada travesura tiene papeles simultáneos**, como cebo y manos. Una persona sola no puede completarla. | Hay que decidir quién hace qué |
| 3 | **El Jefe de la Travesura.** Solo un gnomo lee la instrucción y debe explicarla; el cargo rota. | Obliga a hablar y a estar cerca |
| 4 | **Voz de proximidad con riesgo.** Solo oyes a 12 m, y el campista también te oye a 8 m. | Hay que susurrar, gritar o engañar |
| 5 | **Gnomo enjaulado, equipo frenado.** Con un solo gnomo libre, la travesura no avanza. | Rescatar deja de ser opcional |

Dos extras alimentan la risa compartida:
- **Burlas a la vista:** provocar al campista es una herramienta de cebo y de espectáculo.
- **Álbum final:** al terminar, se muestran las fotos y las mejores humillaciones de la partida.

---

## 3. Reglas de victoria
| | Gnomos | Campista |
| --- | --- | --- |
| **Objetivo** | Completar 5 travesuras | Comerse la salchicha cocinada |
| **Plazo** | Antes de que él coma | Antes del amanecer, a los 6 minutos |
| **Si llega el amanecer** | Ganan: se quedó sin cena | Pierde |

**Por qué es justo:**
- Sin interrupciones, el campista cena en unos 2 minutos. Los gnomos no pueden ganar escondidos.
- Si solo cocina, los gnomos completan la lista. Debe cazar.
- Todos ven lo mismo: 5 casillas y el avance de la cena.

---

## 4. Flujo de partida
### Antes: 15 s
El campista empieza junto a la caravana y los gnomos en el jardín. Una tarjeta explica el objetivo de cada bando.

### Primer minuto: planear
- Aparece la travesura 1, y su Jefe la explica.
- El campista consulta el manual y junta leña y fósforos.

### Minutos 1 a 4: el baile
Este ciclo se repite:
1. **Los gnomos se reúnen** cerca de la travesura.
2. **Reparten papeles**.
3. **Se ejecuta:** el cebo atrae al campista mientras las manos trabajan.
4. **Reacción:** paraliza, atrapa y enjaula, o llega tarde.
5. **Se tacha o se rescata**, y aparece la siguiente con otro Jefe en otro lugar.

### Minutos 4 a 6: el final
- **Última travesura:** su lugar se ve en el plano de ambos bandos.
- **Salchicha:** suena una alarma al cocinarse y puede quemarse.
- **Amanecer:** la luz avisa del final.

### Fin: 30 s
Pantalla de ganador, álbum y revancha con un clic.

---

## 5. Las mecánicas
Cada una indica qué hace, con qué se conecta, qué necesita y qué ocurre en red.

### 5.1 Director de travesuras
- **Hace:** elige 5 de 10 con la semilla, revela una, detecta pasos y la tacha.
- **Se conecta con:** todo el objetivo gnomo, HUD, plano y manual.
- **Necesita:** nuevo `TravesuraDirector`; se reutiliza la semilla de `MatchManager`.
- **Red:** el master guarda semilla, índice y pasos. Cada paso pide un RPC validado con el mismo predicado que el HUD. Quien entra tarde recibe el estado; si cambia el master, sigue igual.

### 5.2 Jefe de la Travesura
- **Hace:** un gnomo ve la instrucción completa; los demás, «Pregúntale a Ana».
- **Se conecta con:** voz, papeles y jaula.
- **Regla:** rota en cada travesura. Si lo enjaulan o se va, pasa a otro gnomo libre. Si un gnomo está solo o ha pasado 20 s, todos ven la instrucción, para no bloquear a nadie.
- **Necesita:** cambio en el HUD y un `PlayerRef` replicado.

### 5.3 Papeles
- **Hace:** los puntos de la travesura esperan acciones a la vez o seguidas: subir, empujar, tocar, distraer.
- **Se conecta con:** torre y cebo.
- **Regla:** se exigen `min(2, gnomos en partida)`, nunca exactamente tres.
- **Necesita:** componente `PuntoTravesura` en los objetos, con ventana de 3 s si son simultáneos.

### 5.4 Voz de proximidad
- **Hace:** alcance de 12 m entre todos. El enjaulado grita y se le oye en todo el mapa.
- **Se conecta con:** Jefe, cebo, escondite y jaula.
- **Necesita:** bajar `_maxDistance` de 30 a 12 en `VoiceChatSettings` y añadir excepción a la jaula. Quien no pueda hablar usa señales rápidas: «¡Aquí!», «¡Cuidado!», «¡Sí!».

### 5.5 Burla y cebo
- **Hace:** baile y sonido que el campista oye, con un icono breve.
- **Se conecta con:** cada travesura; el cebo aparta al campista de las manos.
- **Riesgo elegido:** quien se burla se expone.
- **Necesita:** animaciones y `SoundCue`; evento sin estado por RPC.

### 5.6 Estatuas propias
- **Hace:** con una tecla dejas una copia tuya, máximo 2 por gnomo.
- **Se conecta con:** engaño, cebo y gnomo explosivo.
- **Necesita:** ampliar `GardenGnomeDecoy` y un spawn replicado. Se borran al salir su dueño y al empezar partida.

### 5.7 Pose de estatua
- **Hace:** al quedarte quieto con la tecla, adoptas pose de adorno.
- **Se conecta con:** jardín, escondite y campista.
- **Regla:** la cámara no te detecta como vivo si estás quieto en pose; patada y mano sí te descubren.
- **Necesita:** estado replicado por el dueño y ajuste en `CamperGaze`.

### 5.8 Gnomo explosivo
- **Hace:** convierte una estatua propia. Si el campista la levanta o patea, sale volando.
- **Se conecta con:** estatuas, cebo y la travesura «Hacerlo volar».
- **Regla:** requiere 1 piedra robada; una activa por gnomo; luego 6 s de inmunidad.
- **Necesita:** impulso al campista, partículas, sonido; RPC al dueño del campista.

### 5.9 Torre de gnomos
- **Hace:** alcanza lo alto. Con 2, unos 1,3 m; con 3, unos 2,1 m.
- **Se conecta con:** mapa y travesuras altas.
- **Necesita:** ya existe en `GnomeStack`. Se comprueban las alturas de la sección 7.

### 5.10 Huecos de conejo
- **Hace:** entras en un hueco y sales por el siguiente al instante.
- **Regla:** solo con las manos vacías; 3 s de enfriamiento; solo gnomos; salida con sonido.
- **Se conecta con:** huida, rescate y reagrupación.
- **Necesita:** nuevo `HuecoConejo` con teleport del dueño. Sustituye a túneles, Rendija y Grieta.

### 5.11 Recuperar objetos
- **Hace:** un objeto de travesura queda en su destino, visible y alcanzable. El campista puede devolverlo y deshacer ese paso.
- **Se conecta con:** cena y lista.
- **Regla:** una travesura tachada no se deshace, pero sus efectos sí se pueden reparar.
- **Necesita:** `Carryable` e `IPinSpot`, ya existentes.

### 5.12 Cámara
- **Hace:** paraliza 4 s y hace soltar el objeto. 3 placas.
- **Se conecta con:** caza y carga.
- **Necesita:** ya existe.

### 5.13 Carga y jaula
- **Hace:** el campista carga al gnomo paralizado hasta la jaula, sin cámara mientras tanto. Solo un compañero libera, en 3 s y con ruido.
- **Se conecta con:** regla social 5.
- **Necesita:** ya existen `GnomeCapture` y `GnomeCage`.

### 5.14 Cena y manual
Receta, siempre visible en el manual:
1. **Leña:** 3 piezas de la leñera.
2. **Fuego:** fósforos o chispa con 2 piedras, más lento.
3. **Cocinar:** salchicha en la parrilla, 30 s.
4. **Comer:** antes de 42 s, o se quema.

- **Manual:** cuaderno en el estilo del plano, con dibujos y casillas automáticas.
- **Sin bloqueo:** siempre hay una vía alternativa para encender.
- **Necesita:** nuevo panel basado en `MinimapHUD`; se reutilizan `FireplaceManager` y `Sausage`.

---

## 6. Las 10 travesuras
**Cebo** significa alejar al campista. Se eligen 5 con semilla: máximo una por zona seguida y al menos 2 que afecten a la cena.

| # | Travesura | Lugar | Papeles | Efecto en el campista |
| --- | --- | --- | --- | --- |
| 1 | **Fósforos al agua** | Mesa → muelle | Uno roba, otro cebo | Debe usar la chispa |
| 2 | **Calzoncillos en la antena** | Tendedero → caravana | Torre y portador | Antena con calzoncillos toda la partida |
| 3 | **¡Bocinazo!** | Cabina | Uno al volante, otro pisa | Bocina que delata su atención |
| 4 | **Baño de fogata** | Lago → fogata | Dos lanzan a la vez | Fuego apagado |
| 5 | **Salchicha fugitiva** | Parrilla → mesa de gnomos | Uno roba, otro cebo | Cocción interrumpida |
| 6 | **Bota con sorpresa** | Tienda → hielera | Uno arrastra, otro abre | Va más lento hasta recuperarla |
| 7 | **Tirarle el toldo** | Caravana | Torre en la cuerda, cebo debajo | Toldo cae encima |
| 8 | **Foto de recuerdo** | Donde esté él | Uno cebo, otro posa en su foto | Foto arruinada en el álbum |
| 9 | **¡Por los aires!** | Donde esté él | Uno coloca, otro atrae | Sale volando |
| 10 | **Sin gorro** | Donde esté él | Uno distrae, otro salta desde altura | Pierde el gorro; ve menos en la cámara |

Si la lista resulta larga de construir, el primer prototipo usa 1, 2, 3, 4 y 9.

---

## 7. Mapa: Claro de la Caravana
Plano: [mapa-claro.svg](mapa-claro.svg). Tamaño jugable: **40 × 36 m**, algo más de un cuarto de la superficie actual. Bordes de pino denso y rocas, sin escaleras sueltas.

### Distancias
| Recorrido | Metros | Campista corriendo | Gnomo corriendo |
| --- | --- | --- | --- |
| Lago a fogata | 12 | 2,4 s | 3,4 s |
| Fogata a jaula | 16 | 3,2 s; cargando, 5,7 s | No aplica |
| Mesa a caravana | 9 | 1,8 s | 2,6 s |
| Jardín a fogata | 14 | 2,8 s | 4 s |

Todo es mucho más corto que los 30 s de la salchicha.

### Zonas y objetos
| Zona | Centro (x, z) | Elementos | Para qué sirve |
| --- | --- | --- | --- |
| **Fogata** | (0, -4) | Fogata, parrilla, bombona de gas, troncos asiento | Centro del conflicto |
| **Comedor** | (-6, -2) | Mesa, 4 sillas, hielera, cajas | Primera subida gnoma |
| **Caravana** | (6, 2) | Caravana, toldo, escalera trasera, antena, cabina | Punto alto y travesuras |
| **Tienda** | (-12, 6) | Tienda, tendedero, botas, mochila | Ropa y escondite |
| **Leñera** | (13, -5) | Leña, hacha clavada, piedras, carretilla | Recursos del campista |
| **Jaula** | (13, -13) | Jaula, poste, farol | Rescates lejos de la fogata |
| **Lago** | (12, 11) | Agua, muelle, canoa boca abajo, cañas | Agua y fósforos |
| **Jardín** | (-12, -11) | 8 estatuas, macetas, valla | Escondite y salida gnoma |

### Verticalidad con objetos reales
| Objeto | Altura | Cómo llega el gnomo |
| --- | --- | --- |
| Hielera, tronco, caja | 0,45 m | Salto |
| Silla | 0,45 m | Salto |
| Mesa | 0,75 m | Desde silla o hielera |
| Cajas apiladas | 0,9 m | Por pasos |
| Capó de cabina | 1,0 m | Desde mesa no; con torre de 2 |
| Toldo | 1,9 m | Torre de 2 desde la mesa o de 3 desde el suelo |
| Techo de caravana | 2,4 m | Desde el toldo, saltando |
| Antena | 2,9 m | Torre de 2 en el techo |

El campista alcanza mesa y hielera sin problema, y sube al techo por la escalera trasera. Debajo de caravana y mesa solo cabe un gnomo: son refugios, pero sin objetos que se puedan perder.

### Huecos de conejo
Forman un circuito de 4: **Jardín → Tienda → Muelle → Leñera → Jardín**. Se ven como agujeros reales y ninguno está a menos de 6 m de la fogata.

### Qué se elimina del mapa actual
Árbol gigante, rampa, Grieta, Rendija, túneles, torres de escaleras, Serrería y sectores lejanos. Se reutilizan terreno, vegetación, jaula, estatuas, modelos y agua.

---

## 8. Cómo se conecta todo
```text
Cena del campista ──lo sabotean──> Travesuras
       ^                               |
       |                          exigen papeles
  debe volver                          v
       |                         Gnomos juntos ──voz──> Campista oye
Campista caza <──lo atrae── Cebo y burla
       |
       └── jaula ──frena la travesura──> Rescate obligado
```

Cada decisión tiene coste:
- **Campista:** si cocina, le hacen la travesura; si caza, se quema la cena. Si carga a un gnomo, pierde la cámara.
- **Gnomo:** si habla, lo oyen; si se calla, no coordina. Si rescata, se retrasa la lista.

---

## 9. Plan de implementación
Se hace por fases. Cada una termina con una partida real antes de continuar.

| Fase | Contenido | Se prueba |
| --- | --- | --- |
| **0. Papel** | Corregir este documento | Reglas y partida guiada |
| **1. Mapa gris** | Escena nueva con bloques a escala, sin arte | Alturas, tiempos y torre |
| **2. Lista mínima** | Director, travesuras 1, 2, 3, 4 y 9, HUD simple | Si se juntan y hablan |
| **3. Social** | Jefe, voz a 12 m, burla, señales | Si hablan y chocan |
| **4. Engaño** | Pose, estatuas propias, explosivo, huecos | Si esconderse suma |
| **5. Cena y manual** | Receta completa y cuaderno | Si se entiende sin ayuda |
| **6. Pulido** | Arte, sonidos, álbum, resto de travesuras | Partida completa |

**Reglas técnicas:** cada estado sigue `CLAUDE.md`. Las acciones sobre objetos ajenos van por RPC a la autoridad, y el prompt usa el mismo predicado que la validación. Cada fase debe explicar qué pasa con late joiner, cambio de master y jugador que se va. Antes de implementar, cada fase se convierte en una tarjeta en `Docs/plan/`.

---

## 10. Cómo lo probamos
### Prueba en papel, sin programar
Con dibujo del mapa, fichas y cronómetro: un árbitro revela travesuras y lleva tiempos. Sirve para detectar reglas confusas.

### Prueba actuada, con el juego actual
Con las reglas de palabra, en una zona pequeña, el árbitro dicta las travesuras. Comprueba si hablar y repartir papeles da risa antes de construir nada.

### Prueba del prototipo: 10 partidas
| Pregunta | Se mide | Bien si | Mal si |
| --- | --- | --- | --- |
| ¿Se juntan? | Tiempo con 2 o más gnomos a menos de 10 m | Más del 50 % | Menos del 25 % |
| ¿Hablan? | Observación | Planean casi siempre | Silencio frecuente |
| ¿Hay choque? | Contactos con el campista por partida | 8 o más | Menos de 4 |
| ¿Hay equilibrio? | Victorias | 40 a 60 % por bando | Más de 70 % de un bando |
| ¿Se entiende? | Preguntas tras la primera partida | Pocas | Nadie sabe el objetivo |
| ¿Hay tiempo muerto? | Segundos seguidos en jaula | Menos de 25 s | Más de 40 s |
| ¿Quieren más? | «¿Otra?» | Sí sin insistir | No |

---

## 11. Riesgos y decisiones abiertas
**Riesgos**
- **Sensación de tareas:** se combate con travesuras centradas en el campista.
- **Jefe artificial:** si decir la instrucción resulta forzado, se quita y todos la leen.
- **Jugadores que no hablan:** por eso existen señales rápidas.
- **Campista desbordado:** si tres gnomos lo saturan, baja la cantidad de travesuras o sube su cámara.
- **Contenido:** cada travesura es trabajo propio.
- **Escala:** cambiar el mapa implica construir la caravana y objetos a escala.

**Decisiones para Bryan**
1. ¿5 travesuras te parecen bien, o preferís menos y más largas?
2. ¿El Jefe de la Travesura te divierte, o todos deben leerla?
3. ¿La caravana te convence como pieza central?
4. ¿La cámara sigue paralizando, o se usa solo para detectar?
5. ¿Qué travesuras quitarías o añadirías?
