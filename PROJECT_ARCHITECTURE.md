# Imperio Animal: arquitectura técnica

Documento vivo. Lo marcado como **[existe]** está en el código; lo marcado como **[previsto · Fase N]** es diseño acordado que **todavía no se ha programado**.

## 1. Tecnología

| Decisión | Elección | Motivo |
|---|---|---|
| Motor | Unity 6.7 LTS (6000.7.1f1), C# | Requisito del proyecto; LTS reciente, con soporte largo |
| Render | URP 17.7, Forward+ | El objetivo es mover miles de animales en una GPU media. HDRP reduce demasiado ese margen |
| Dibujado masivo | GPU Resident Drawer | Agrupa miles de objetos iguales en la GPU sin un sistema propio |
| API gráfica | DirectX 12 | Una sola API reduce a la mitad la compilación de shaders |
| Entrada | Input System 6.7 | Controles reasignables y simulables en pruebas |
| Interfaz | UI Toolkit | Interfaces de gestión densas, con estilos separados del código |
| Pruebas | Unity Test Framework 1.9 | EditMode para lógica pura, PlayMode para la escena real |

No se usan paquetes de pago ni de terceros. DOTS/Entities, Cinemachine y Netcode **no** están instalados: se valorarán cuando una fase los necesite.

## 2. Principios

1. **Simulación separada de la presentación.** El estado del juego vivirá en C# puro; los GameObjects solo lo representan. Es lo que permite simular animales lejanos sin objeto visible, guardar partida y añadir multijugador.
2. **Los datos definen el contenido.** Especies, edificios y recursos serán `ScriptableObject`. Añadir una especie no debe exigir una clase nueva.
3. **Dependencias en un solo sentido**, impuestas por *assembly definitions*: si un módulo usa otro que no debe, no compila.
4. **Un único punto de ensamblado** (`GameBootstrap`). Sin singletons ni búsquedas globales.
5. **Nada anticipado.** Cada fase añade sus módulos; aquí solo se fija dónde encajan.

## 3. Módulos

```
Core  <──  World        (terreno, agua, vegetación, ambiente)
Core  <──  CameraSystem (cámara libre)
Core  <──  Construction (estado, reglas, historial, vistas y herramienta)
Core, Construction  <──  Animals (simulación, navegación, animación y vistas)
Core, Construction, Animals  <──  Economy (dinero, inventario, ventas y gastos)
UI                      (menú, ayuda, animales, cuentas y panel de construcción; no conoce al resto)
Game        → une todos los anteriores (GameBootstrap) y guarda la partida
Diagnostics → recorrido automático de capturas y rendimiento
Editor      → generación del mundo, configuración y compilación (no va en el juego)
Tests       → EditMode y PlayMode
```

`CameraSystem` no depende de `World`: ambos comparten la interfaz `IWorldGround` de `Core`. Cambiar el sistema de terreno no afecta a la cámara.

## 4. Fase 1 **[existe]**

### Mundo
- **`WorldDefinition`**: semilla, teselas, nivel del agua y zona jugable.
- **`TerrainSampler`**: función determinista `(x, z) → altura, materiales, densidad de bosque` en coordenadas de mundo. Las teselas contiguas encajan sin costuras y ampliar el mapa consiste en evaluar más teselas.
- **`WorldRuntime`**: teselas activas, altura y rayos contra el suelo. Implementa `IWorldGround`.
- **`VegetationMap` + `VegetationSpawner`**: cada árbol es un dato (tipo, posición, giro, escala). Al construir en la Fase 2 se podrá retirar un árbol concreto y guardar solo la diferencia.
- **`WorldEnvironment`**: viento y color del cielo como valores globales de los shaders; punto de entrada del clima y el ciclo de día.

El mundo se **genera en el editor** (`Imperio Animal > Regenerar mundo`) y se guarda en `Generated/`. Esa carpeta no se edita a mano: se sobrescribe.

### Cámara
- **`CameraRig`**: lógica pura (foco, giro, inclinación, distancia), con pruebas unitarias.
- **`CameraRigController`**: lee la entrada y mueve la cámara de Unity.
- **`CameraRigSettings`**: todos los valores ajustables sin tocar código.

### Recursos provisionales
Texturas, árboles, hierba y rocas se generan por código. Son sustituibles: basta cambiar los prefabs de `VegetationSpawner` y las capas de terreno por modelos definitivos.

## 4 bis. Fase 2: construcción **[existe]**

```
ConstructionTool (ratón y teclado) ─┐
BuildPanel → ConstructionHud ───────┴→ ConstructionSession → ConstructionState → ConstructionView
                                        (valida, historial)    (datos)             (objetos, árboles, hierba)
```

- **`BuildableDefinition`**: ficha de cada pieza (tipo, huella, desnivel admitido, modelo). `BuildableCatalog` las reúne. Añadir una pieza no requiere código.
- **`PlacedRecord`**: una pieza construida, como dato puro con identificador estable. Es lo que se guarda.
- **`ConstructionSession`**: única puerta para modificar lo construido. La usan igual el jugador, las pruebas y la granja de muestra; en la Fase 12 la usará el servidor.
- **`ConstructionChange`**: cambio atómico y reversible (piezas quitadas, piezas añadidas, vegetación retirada). Un solo tipo cubre colocar, mover, eliminar y abrir puertas, y su inverso es el paso de deshacer.
- **`PlacementRules`**: decide si algo cabe, sin modificar nada. `SpatialGrid` evita comparar con todo el mapa.
- **`ConstructionView`**: refleja el estado en la escena. Es sustituible y la lógica no depende de ella.
- **`IVegetation` / `IGroundCover`**: `Construction` retira árboles y hierba sin conocer el módulo `World`.
- **Partidas**: `GameSave` (versión, mundo y construcción) en JSON, en `%USERPROFILE%/AppData/LocalLow/Imperio Animal/Imperio Animal/Partidas`. Se escribe en un archivo temporal y se sustituye al final.

Para la Fase 3, las vallas cerradas y las puertas abiertas ya están disponibles como segmentos en `ConstructionState`.

## 4 ter. Fase 3: animales **[existe]**

```
SimulationClock → AnimalSimulation → AnimalBehaviour (decide y actúa) → VitalsModel (necesidades)
                        │                   ├→ NavGrid (caminos) ← FarmObstacles ← construcción y árboles
                        │                   └→ FacilityRegistry (comederos, bebederos, refugios)
                        └→ HerdView → AnimalView + AnimalRig (cerca y media) · figuras en bloque (lejos)
```

- **`SpeciesDefinition`**: ficha de especie (ritmos, capacidades, modelo). **`Animal`**: un individuo como dato puro; es lo que se guarda.
- **`VitalsModel`**: avanza cualquier tiempo de forma exacta, cortando en cada umbral. Es la base de los niveles de detalle.
- **`AnimalBehaviour.Advance(segundos)`**: el mismo código sirve para un paso de 16 ms o de varios minutos; encadena las actividades que quepan. Los niveles solo cambian **cada cuánto** se llama, no las reglas.
- **`NavGrid`**: cuadrícula de 0,5 m calculada por bloques cuando hace falta; al construir solo se recalculan los bloques afectados. No usa el NavMesh de Unity porque debe funcionar sin objetos en escena.
- **`AnimalRig`**: animación por código con cinemática inversa. Sirve para cualquier cuadrúpedo con la misma jerarquía de huesos.
- **`SculptedBody`** (editor): modela cuerpos fundiendo volúmenes y calcula malla y pesos. Los modelos definitivos sustituirán el prefab de la ficha.
- Los animales usan azar propio, sin depender del orden ni de los fotogramas.

## 4 quater. Fase 4: economía **[existe]**

- **`Ledger`**: saldo y movimientos diarios por categoría. Todo el dinero pasa por él, en **céntimos enteros** para no acumular errores de redondeo.
- **`Inventory`** y **`ResourceDefinition`**: existencias con capacidad. La capacidad es la base más la de cada edificio (`storedResource` y `storageCapacity` en su ficha).
- **`FarmBusiness`**: reglas del negocio (ordeñar, vender, comprar, tienda, cierre del día), sin interfaz ni escena. `Advance(desde, hasta)` admite cualquier intervalo y cruza medianoches.
- **`IWallet`** (Core): `ConstructionSession` cobra y devuelve sin conocer la contabilidad. El importe viaja dentro de `ConstructionChange`, así que deshacer y rehacer mueven también el dinero.
- Los precios están en las fichas de piezas, especies y recursos; los ajustes generales, en `EconomySettings`.
- Las partidas llevan versión (3). Cada bloque nuevo tiene un valor por defecto para que las anteriores sigan cargando.

## 4 quinquies. Fase 5: especies **[existe]**

- **`AnimalBlueprint`** (editor): plano de una especie: articulaciones, volúmenes, patas, medidas del movimiento, colores y valores iniciales. `AnimalFactory` lo convierte en mallas, prefab, icono y ficha.
- **`AnimalRig.Motion`**: medidas del movimiento. El mismo componente anima cuadrúpedos y aves.
- **`SpeciesDefinition`** decide el producto, el alimento, el tamaño del cuerpo, la altura a la que come y si engorda. Ninguna clase del juego pregunta por una especie concreta.
- **Comederos y bebederos** declaran su contenido y la altura de su borde; `Facility.Serves(especie)` decide quién puede usarlos.
- **Recursos**: añadir un producto es crear su `ResourceDefinition` e incluirla en `EconomySettings`. Las cuentas y la tienda lo muestran solas.
- Partidas, versión 4: la leche guardada en versiones anteriores se convierte en «producto».

### Reproducción **[existe]**

- `Animal` guarda sexo, celo (`inSeason`), gestación, descanso y parentesco (`mother`, `father`), que usará la genética.
- `AnimalSimulation.CheckBreeding` dice si procede el premio y, si no, por qué; `FarmBusiness.GiveBreedingTreat` lo cobra. No hay otra forma de que un animal críe.
- El encuentro lo resuelve `AnimalBehaviour` (`GoToPartner` → `BeginCourtship` → `FinishCourtship`). Si uno de los dos desaparece, el premio no se pierde.
- Los partos se atienden al terminar el recorrido del rebaño, porque amplían la lista.
- `SpeciesDefinition.ModelFor(sexo, crecimiento)` elige el modelo; `HerdView` cambia el cuerpo cuando la cría crece.
- Partidas, versión 5.

## 5. Datos del juego **[previsto]**

Patrón común: **definición** (inmutable, `ScriptableObject`, compartida) + **estado** (C# puro, uno por individuo, se guarda) + **vista** (GameObject, opcional).

| Dominio | Definición | Estado | Fase |
|---|---|---|---|
| Edificios **[existe]** | `BuildableDefinition` (incluye coste, mantenimiento y almacén) | `PlacedRecord` | 2 |
| Animales **[existe]** | `SpeciesDefinition`: necesidades, crecimiento, productos, hábitat | id, especie, edad, sexo, peso, necesidades, salud, genes, parentesco | 3 y 5 |
| Recursos **[existe]** | `ResourceDefinition`: unidad, capacidad base y precios | cantidad por recurso en `Inventory` | 4 |
| Trabajadores | `ProfessionDefinition`: tareas y habilidades | id, habilidades, salario, zona, tarea actual | 6 |

- **Identificadores**: enteros estables, nunca referencias a objetos de Unity. Los necesitan el guardado y la red.
- **Guardado**: instantánea versionada de los estados + semilla del mundo + diferencias (árboles retirados, terreno editado). Construcción y árboles retirados ya se guardan.
- **Cambios del mundo mediante órdenes** validadas en un solo sitio, como hace `ConstructionSession`. Hoy sirven para deshacer; en la Fase 12, para que los valide el servidor.

## 6. Simulación por niveles **[existe; optimización en la Fase 11]**

| Nivel | Cuándo | Qué se calcula |
|---|---|---|
| 1 Cercano | a menos de 90 m o seleccionado | cada fotograma: movimiento, animación, comportamiento, interacciones |
| 2 Medio | hasta 220 m | 5 veces por segundo: movimiento simple, necesidades, producción |
| 3 Lejano | resto | cada 2 segundos: cálculo por intervalo, sin GameObject |

- Las necesidades se expresan como **función del tiempo transcurrido** (`VitalsModel.Advance`): un paso largo equivale a muchos cortos, y hay una prueba automática que lo exige.
- Las distancias y frecuencias están en `Settings/SimulationSettings`, con margen entre niveles para evitar cambios continuos.
- Pendiente para la Fase 11: repartir el cálculo con un presupuesto de tiempo por fotograma.

## 7. Dependencias entre sistemas

```
Terreno/Cámara (1) → Construcción (2) → Animales (3) → Producción y economía (4)
                                             └→ Animales avanzados (5)
Economía + Animales → Trabajadores (6) → Vehículos (7)
Construcción + Economía + Animales → Visitantes (8)
Terreno → Expansión del mundo (9)      Todo → Gráficos (10) → Optimización (11) → Multijugador (12)
```

## 8. Convenciones

- Código en inglés; comentarios, documentación e interfaz en español.
- Unidades: metros, segundos, grados.
- Todo lo propio, dentro de `Assets/_Project`. Lo de terceros irá en `Assets/ThirdParty`.
- Imágenes y datos pesados generados se guardan con Git LFS.
