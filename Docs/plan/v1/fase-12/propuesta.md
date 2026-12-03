# Fase 12: propuesta tras el debate

Resultado de dos rondas entre el orquestador (Opus) y el investigador (Sonnet). La evidencia está en `investigacion.md`. **Nada de esto está probado en partida**: los números son hipótesis y no hay nada implementado.

## Causa raíz
No existe un motivo obligatorio para que perseguidor y perseguido se encuentren. Lo divertido (atrapar) depende de un encuentro accidental, y está detrás de lo que no divierte (buscar lo escondido).

## La idea: «El Gran Atraco»
Tira y afloja por una sola despensa. El campista lleva comida a su fogata; los gnomos, a su madriguera en el árbol.

- **Un medidor único y visible** para todos: piezas en la fogata contra piezas en la madriguera. Gana quien lo lleve a su extremo.
- **Dilema del campista:** con algo en las manos no puede levantar la cámara (ya funciona así). Recoger o cazar, nunca las dos cosas a la vez.
- **Dilema del gnomo:** cargar frena y delata. Una foto lo petrifica y suelta la pieza, que queda libre en el suelo.
- **Enjaular a los 3** gana la partida al instante, para que cazar valga por sí mismo.
- **Final a los 4:00:** robar de la reserva rival cuesta lo mismo que recoger, para forzar el contacto.
- **Salchicha:** pieza final y más valiosa del campista. Cocinar sigue existiendo.
- **Bombas de agua:** apagan la fogata un rato corto; sin fuego, el campista no puede cocinar ni entregar. Es el verbo ofensivo del gnomo.
- **Rescate:** tarea de 3 s, ruidosa; el enjaulado sacude barrotes y su voz se oye.
- **Piezas grandes:** exigen dos gnomos, para la comedia física.

**Se elimina:** esconder objetos, fósforos únicos y leños como condición de victoria.
**Se conserva:** cámara, jaula, torre, túneles, agua, mapa, voz, semilla de variación. Las misiones de fotos y mariposas quedan fuera del primer prototipo.

## Por qué esta versión
| Problema | Cómo se resuelve |
| --- | --- |
| El gnomo no tiene nada que hacer | Roba, carga, huye, rescata y apaga el fuego |
| Un objeto decide la partida | Hay muchas piezas y ninguna es imprescindible |
| Lugares inaccesibles | Una pieza sólo está en la despensa, en manos, en el suelo o en una reserva |
| Acampar | Si el campista no recoge, el medidor se va hacia los gnomos |
| Sin encuentro | Ambos bandos quieren las mismas piezas |

## Riesgos que el debate dejó abiertos
1. **1 contra 3 en recolección:** el medidor necesita un peso por pieza del campista. Sin él pierde; demasiado alto y no necesita cazar.
2. **Tunneling:** el campista puede obsesionarse con un gnomo.
3. **Precedentes escasos:** no hallamos análisis serios de una captura de bandera asimétrica 1 contra 3. Es terreno poco explorado, no una fórmula probada.
4. **Investigación limitada:** casi sin Reddit y sin charlas GDC completas.

## Parámetros iniciales
300 s · 9 piezas · victoria a ±5 · pieza del campista ×3 · carga al 75 % de velocidad · petrificación de 4 s.

## Prueba antes de construir
Prototipo mínimo: piezas con `Carryable`, reservas, medidor y cámara actual. 10 partidas con 4 personas.

**Se descarta si:**
- El campista caza menos del 15 % del tiempo y gana al menos la mitad.
- El campista pierde más del 80 % aunque cace más de la mitad del tiempo.
- Hay menos de 4 contactos por partida.
- Más del 20 % termina empatado o antes de los 2:30.
- Los gnomos dicen que esperan sin hacer nada.

**Plan B si falla:** captura de bandera pura, con reloj y madriguera de dos bocas.
