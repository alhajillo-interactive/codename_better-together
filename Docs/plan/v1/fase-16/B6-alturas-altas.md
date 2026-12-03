# B6 — Alturas altas: lanzar, plataformas y torre de 3 (tarjeta)
Diseño: `Docs/v2/bots-gnomo.md` §17 A y `Docs/v2/nivel-D-alturas.md` (tabla de alturas y rutas). Reglas de la fase en `README.md`.
**Worker:** Sonnet · **Auditor:** Opus (red, autoridad y física) · **Depende de:** B5 (`38ef35c`) · Iteraciones máx.: 3 · Sin commit hasta que lo pida el orquestador.

Decisión de Bryan (2026-11-26): de B6 solo entra «Alturas altas». Más travesuras, campista contra 3 bots y menú quedan fuera.

## Objetivo
Que los bots lleguen a las repisas de 2 m o más (toldo, techo de la caravana, antena, parasol y copa del helecho) igual que un jugador:
- **Lanzar** (2 gnomos): el de abajo lanza a quien lleva encima (`GnomeStack.ThrowRider`).
- **Plataformas** (1 gnomo): bejín, balancín de hoja y jarra géiser (`LaunchPad`; hay 6 en `AlturasRed`). Hoy se lanza el propio gnomo que aterriza encima.
- **Torre de 3 con el humano arriba**: con 1 humano y 2 bots no hay tres bots, así que los dos bots hacen la base y el medio y el humano trepa.

## Lee antes (solo lo necesario)
- `Bot/BotHeightGraph.cs` (tipos, `NeedsPartner`, `TryRoute`, `TryFindPullUp`/`TryFindPartnerLink`).
- `Editor/V2/HeightGraphBuilder.cs`: `LinksFor`, `Validate`, `Launch`, `Body`.
- `Bot/BotLinkRecipes.cs`, `Bot/BotCoordinator.Links.cs`, `Bot/BotNavigator.cs` (`TryGetNeededLink`, caídas).
- `Bot/GnomeBotBrain.Job.cs`: `StepThrow`, `StepClimb` y `StepHold`.
- `Player/GnomeStack.cs`: `TryClimbOnto`, `CanThrowRider`, `ThrowRider` y los RPC de lanzar (el retraso de bot está en torno a la línea 800).
- `Player/PlayerMovement.cs`: `_landedPad`, `LaunchSpeedForApex` y `KnockbackSpeedForDistance`.
- `Environment/LaunchPad.cs`.

## Cambios exactos

### 1. Tipos nuevos de enlace (`BotHeightGraph.cs`)
Añadir **al final** del enum, para no romper el asset serializado:
- `Throw`: 2 gnomos; el que va abajo lanza al de arriba.
- `Pad`: 1 gnomo; se sube a la plataforma y sale lanzado.
- `Tower3Human`: 2 bots y el humano arriba. Solo se usa con un humano.

Reglas:
- `NeedsPartner` incluye `Throw` (y no `Pad`).
- Nuevo `NeedsHuman => kind == Tower3Human`.
- Coste en `TryRoute`:
  - `Pad` cuesta como un salto más 2 s;
  - `Throw` como `Boost` más 3 s;
  - `Tower3Human` queda **excluido** de la búsqueda de los bots, salvo que la llamada pase `allowHuman: true` (parámetro opcional nuevo; las llamadas actuales no cambian).
- `PadIndex` (int, −1 si no aplica) en `HeightLink`: guarda la plataforma de la escena por orden estable (ver 2c). Va al final del struct, con su `[Tooltip]`.

### 2. Generación y validación en el editor (`HeightGraphBuilder.cs`)
El agente **no ejecuta** el menú; lo hace el orquestador o Bryan.

**a) Throw.** Por cada par de islas con desnivel de 0,85 a 2,6 m y distancia horizontal entre bordes ≤ 4,5 m:
- calcula el origen en la isla baja, a la distancia que da el alcance real;
- simula la trayectoria con los valores de `GnomeStack` (`_throwHeight` y `_throwDistance`, leídos del prefab Gnome con `SerializedObject`, igual que `LoadBody`). Usa la misma conversión que `PlayerMovement.LaunchSpeedForApex` y `KnockbackSpeedForDistance` (si son privadas, replica la fórmula y cita el origen en un comentario). Parte de los pies del jinete: pies del de abajo más la altura de montado, que es la de la torre de 2 que ya usa el constructor;
- acepta el enlace si el gnomo aterriza apoyado (< 2 cm) en la isla destino, sin chocar antes con la arista. Usa el `CapsuleHit` y el `Settle` existentes;
- prueba hasta 3 orígenes a lo largo del borde y se queda con el que aterriza más cerca del centro de la repisa.

**b) Tower3Human.** Por cada par con desnivel de 0,85 a 1,45 m (y que no tenga ya `Boost` ni `Tower2`), crea el enlace con el mismo criterio de validación que `Tower2`, pero con la altura de partida de un tercer gnomo (2 × altura de montado).

**c) Pad.** Recorre los `LaunchPad` de la escena, ordenados por ruta jerárquica (orden estable). Para cada uno:
- simula el lanzamiento desde el centro de su cara superior con `Height` y `Push` (vy = `LaunchSpeedForApex(Height)` + `Push.y`), con la fórmula de `PlayerMovement` (busca dónde aplica `_landedPad`);
- si aterriza apoyado en otra isla, crea el enlace `Pad` desde la isla de la plataforma (o desde la isla del suelo cercana, si la plataforma no tiene NavMesh) hasta la de aterrizaje, con `origin` en el centro de la plataforma y `PadIndex`;
- registra en la consola las plataformas que no llevan a ninguna isla.

**d) Informe.** El recuento por tipo se añade al log que ya existe, y se mantiene la lista de islas inalcanzables, que ahora debería encoger.

### 3. Ejecución en tiempo de ejecución

**`Pad` (en solitario, `BotNavigator`):** cuando la ruta del grafo empieza con un `Pad`:
- va hasta el borde de la plataforma, salta encima con el salto normal (la plataforma mide como mucho 0,45 m) y deja que `PlayerMovement` lo lance;
- dirige en el aire con el control aéreo normal de `PlayerMovement` (como un humano con el stick) hacia el destino; el editor simula el mismo control y busca la isla más alta alcanzable;
- al aterrizar en la isla destino, sigue la ruta. Si cae fuera, se replanifica;
- máximo 2 intentos por plataforma cada 20 s; después marca el enlace como fallido durante 60 s, con el mismo mecanismo que ya usa para los enlaces que fallan.

**`Throw` (`BotLinkRecipes`):** receta genérica de 2 plazas, construida al vuelo como las de `Boost`/`Tower2`:
1. A va al origen y B llega a su lado;
2. B trepa sobre A (`Climb`);
3. A se gira hacia el destino (`Face`);
4. A lanza (`Throw`; `StepThrow` ya existe);
5. B aterriza en la repisa (`Hold`, hasta que B toca suelo).

A se queda abajo. El coordinador (`BotCoordinator.Links`) lo trata como `Boost`: el ayudante ha de estar en la isla de origen.

**El último que se queda abajo:** si con `Throw` o `Tower3Human` un gnomo no tiene enlace de vuelta hacia arriba (no hay `PullUp` de ≤ 0,85 m), **se queda de vigía**:
- se coloca a 2–4 m del origen, mirando hacia fuera;
- usa el ladrido «¡Os vigilo!» (entrada nueva en `BotBarkTable`, en español);
- vuelve a seguir al humano cuando este baja.

Es una decisión de diseño: no se fuerzan rutas imposibles. Hay que exponerlo en `BotDirector` como estado de papel `Lookout`, que ya existe o se añade como valor del enum que use F7.

**`Tower3Human` (contrato con el humano):**
- **Disparadores:**
  - (a) el humano está a ≤ 1,5 m del `origin` de un enlace `Tower3Human` durante ≥ 1,5 s, sin otra intención más fuerte en `BotIntentReader`;
  - (b) el humano hace ping a un punto de la isla destino.
- **Respuesta:** los dos bots libres más cercanos montan la torre en el origen (A base y B encima de A, con `Climb`; receta nueva de 2 plazas) y la sujetan.
  - Tina (o el bot que guía) dice «¡Torre de tres! Sube».
  - Aparece el prompt normal de trepar del humano (lo da el sistema de pila existente; **no se crea otro**).
- **Sujeción:**
  - `Hold` dura hasta que el humano ha trepado y se ha bajado hacia la repisa, o 8 s sin que trepe.
  - Al terminar, la torre se deshace (B se baja hacia el destino si el humano ya está arriba; si no, hacia el origen).
  - Enfriamiento de 30 s si el humano no trepó.
- **Reglas que siguen valiendo:**
  - «el humano lleva la voz cantante»;
  - el bot no se mueve con un humano encima (B2.3);
  - amenaza del campista: cancela limpio.
- Los valores (radios, tiempos, enfriamientos) van en `BotBalance`, con `[Tooltip]`. Normal usa los números de esta tarjeta.

### 4. Depuración
- F7 muestra el tipo del siguiente enlace de la ruta y el papel `Lookout`.
- Las rutas de la vista de escena pintan `Throw` en naranja, `Pad` en verde y `Tower3Human` en violeta.

### 5. Tests EditMode (`HeightGraphTests`)
- Los enlaces nuevos se serializan y el asset antiguo (sin `PadIndex`) carga con `PadIndex = 0`: hay que tratar 0 como válido solo si `kind == Pad`.
- `TryRoute` sin `allowHuman` nunca devuelve `Tower3Human`.
- Si el grafo tiene enlaces `Throw`, el toldo es alcanzable desde el suelo para 2 gnomos (`Inconclusive` si no se ha regenerado).

## Qué NO hacer
- No tocar `Assets/Photon`, escenas, prefabs ni `ProjectSettings`.
- No cambiar las físicas de `PlayerMovement`, `GnomeStack` ni `LaunchPad`, ni sus valores. Solo se leen.
- No crear RPC nuevos salvo que haga falta para el disparador (b) (el ping ya se replica: úsalo).
- No crear un sistema nuevo de prompts.
- Nada de asignaciones por frame. Los buffers del grafo siguen reutilizándose.

## Red y robustez
- **Late joiner:** no se replica nada nuevo; los bots y los enlaces viven en el master.
- **Migración de master:** el nuevo master reconstruye las rutas. Una torre a medias se deshace por las reglas existentes de cancelación de trabajos.
- **Sale el humano a mitad de `Tower3Human`:** se cancela y la torre se deshace.
- **Un bot en vuelo (`Throw`/`Pad`) durante la migración:** su `PlayerMovement` ya simula en la autoridad nueva; el navegador replanifica al aterrizar.

## V2 (Bryan)
1. **Grafo:** regenéralo (*GnoMore → V2 → Bots → Generar grafo de alturas*). El log muestra enlaces `Throw`, `Pad` y `Tower3Human`, y menos islas inalcanzables.
2. **Lanzar:** sube al toldo por la mesa con torre de 3. Al llamarlos, un bot lanza al otro desde la mesa y el lanzador se queda de vigía, con «¡Os vigilo!».
3. **Plataforma:** desde el suelo, pinga la copa del helecho o el parasol. El bot va a la jarra o al balancín, sale lanzado y aterriza apoyado. Comprueba que no atraviesa ni flota.
4. **Torre de 3 para ti:** quédate quieto junto a la mesa, bajo el toldo, unos 2 s. Los dos bots montan la torre, Tina dice «¡Torre de tres! Sube» y tú trepas. Si no trepas en 8 s, la deshacen.
5. **Campista:** si el campista se acerca durante la torre, se deshace limpio.
6. **Rendimiento:** `PerfProbe` con 2 bots, sin cambios respecto a B5.
