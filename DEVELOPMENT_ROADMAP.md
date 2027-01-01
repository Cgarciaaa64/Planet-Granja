# Imperio Animal: hoja de ruta

**Fase actual:** 5. Animales avanzados (bloque 2 en curso)
**Estado:** especies, reproducción y crías terminadas y comprobadas el 01/01/2027; faltan genética, razas y enfermedades
**Siguiente tarea:** revisión de la reproducción por el responsable. Después, genética. La Fase 6 **no empieza sin su autorización**.

Leyenda: [x] hecho y comprobado · [ ] pendiente

---

## Fase 1. Fundamentos del mundo

- [x] Proyecto de Unity 6 con estructura modular
- [x] Ajustes gráficos (URP, sombras, oclusión ambiental, posprocesado)
- [x] Terreno 3D de 1536 × 1536 m en 9 teselas; zona recorrible de 1000 × 1000 m
- [x] Entorno natural: pradera, bosques, montañas, río, lago, hierba, flores, arbustos y rocas
- [x] Viento, agua con refracción y espuma, cielo con nubes
- [x] Cámara libre: desplazamiento, giro, inclinación, zoom hacia el cursor y suavizado
- [x] Teclado y ratón; desplazamiento opcional con el cursor en el borde
- [x] Ayuda de controles (F1) y menú (Esc)
- [x] Pruebas automáticas y versión compilada para Windows

Autorizada por el responsable el 30/12/2026 y guardada en git.

### Pruebas realizadas
- **22 pruebas automáticas superadas**: 16 de lógica (límites, suavizado y zoom de cámara; continuidad del terreno, río y pradera) y 6 sobre la escena real con teclado y ratón simulados.
- **Juego compilado** revisado con capturas en 7 puntos del mapa.
- **Rendimiento** a 1920 × 1080 en GTX 1660 Super e i5-10400F, sin límite de fotogramas:

| Vista | Media | p99 |
|---|---|---|
| Inicio | 149 fps | 14,0 ms |
| A ras de hierba | 124 fps | 10,2 ms |
| Lago | 124 fps | 14,1 ms |
| Río | 153 fps | 17,1 ms |
| Dentro del bosque | 98 fps | 16,2 ms |
| Aérea | 355 fps | 5,2 ms |
| Montaña | 126 fps | 14,8 ms |

**Errores encontrados y corregidos**
- Letras ausentes de forma intermitente en el juego compilado: se usa una fuente preparada de antemano. El primer arreglo no llegaba a aplicarse en el juego compilado; corregido en la Fase 2 y comprobado con 24 arranques idénticos (antes fallaban 7 de 24).
- Velo y puntos blancos en el terreno: Unity 6.7 tomaba el brillo del alfa de la textura.
- Compilación de más de 10 minutos: solo se genera para DirectX 12. Ahora tarda unos 20 s (unos 5 minutos la primera vez en un equipo nuevo).

### Limitaciones y errores conocidos
- Árboles, hierba, rocas y texturas son **provisionales**, creados por código. De cerca los árboles se ven estilizados; se sustituirán por modelos definitivos (Fase 10, o antes si se adquieren).
- La roca se estira en las paredes más verticales.
- Las matas de hierba dejan de verse a 170 m; el cambio puede notarse a ras de suelo.
- El tacto de la cámara no lo ha valorado todavía una persona; se ajusta en `Settings/CameraRigSettings`.
- La interfaz usa una fuente preparada (Inter, licencia OFL) con el generador de texto clásico. Unity marca ambos como obsoletos: habrá que revisarlos al cambiar de versión.
- Requiere DirectX 12.
- No hay sonido, ciclo de día ni animales: no pertenecen a esta fase.

---

## Fase 2. Sistema de construcción

- [x] Modo construcción (B) con panel, categorías e iconos
- [x] Colocación con vista previa verde o roja y motivo cuando no se puede
- [x] Validación: pendiente, agua, límites del terreno y solapamiento
- [x] Giro de 15° o libre; cuadrícula de 1 m opcional
- [x] Vallas de madera y alambre por tramos, adaptadas al terreno, con cierre automático del recinto
- [x] Puertas que parten de un poste o esquina, se orientan con el ratón y enlazan por el otro extremo; también pueden sustituir a un tramo
- [x] Las puertas se abren y se cierran
- [x] Caminos de tierra y de grava pegados al terreno
- [x] Granero, establo, refugio, comedero y bebedero
- [x] Selección, resalte, traslado y eliminación
- [x] Deshacer y rehacer (200 pasos)
- [x] Árboles y hierba se retiran al construir y vuelven al deshacer
- [x] Guardar (F5) y cargar (F9), con copia de la partida anterior

**Resultado esperado:** construir una pequeña granja sobre el terreno. **Conseguido.** Autorizada y guardada en git el 31/12/2026.

### Pruebas realizadas
- **49 pruebas automáticas superadas**: 35 de lógica y 14 en la escena real. Una abre el panel y construye con el ratón simulado un corral cerrado con puerta, bebedero y refugio.
- 400 órdenes aleatorias deshechas y rehechas, comparando el resultado paso a paso.
- Granja de muestra a 1920 × 1080: entre 127 y 224 fps.
- Prueba de carga con **7.708 piezas**: 244 fps en vista aérea; cargar esa partida cuesta 0,4 s.

### Ajustes tras la revisión del responsable
- 31/12/2026: las puertas ya no exigen una valla previa. Miden 3 m y se estiran entre 1,5 y 5 m para llegar a un poste cercano.

### Limitaciones y errores conocidos
- Los modelos son provisionales, creados por código.
- Los edificios se apoyan en el punto más alto y sus cimientos cubren el desnivel. **No hay herramientas para allanar o modelar el terreno**: están en la visión general, pero no en la lista de esta fase.
- No hay escalado de piezas, piezas sueltas de pared o tejado, decoración, iluminación ni lagos artificiales.
- Vallas y caminos no se trasladan: se eliminan y se vuelven a trazar. Los caminos son rectos entre dos puntos, sin curvas.
- El comedero, el bebedero y los edificios todavía no tienen función: la reciben con los animales en la Fase 3.
- Construir es gratis hasta la Fase 4.
- Hay una sola partida guardada, y se guarda a mano.
- Regenerar el mundo con otra semilla o tamaño invalida las partidas anteriores; el juego avisa y no las carga.

---

## Fase 3. Primeros animales (tres vacas)

- [x] Simulación en C# puro, separada de la presentación
- [x] Tres niveles de detalle según la distancia a la cámara
- [x] Desplazamiento que evita vallas, edificios, agua, árboles, rocas y pendientes; las puertas abiertas dejan pasar
- [x] Vaca articulada: camina apoyando los cascos en el terreno, pasta, come, bebe, se tumba y se levanta
- [x] Hambre, sed, energía y salud; pasto, forraje, agua y descanso en el refugio
- [x] Producción de leche según la alimentación y la salud
- [x] Colocar, seleccionar y mover vacas; ficha individual, lista del rebaño y avisos
- [x] Comederos que se vacían y se rellenan; bebederos con grifo
- [x] Reloj de la granja con pausa y velocidad rápida
- [x] Vacas, comederos y hora incluidos en la partida guardada

**Resultado esperado:** tres vacas funcionales en un corral construido por el jugador. **Conseguido: el primer prototipo jugable está completo.** Autorizada y guardada en git el 01/01/2027.

### Pruebas realizadas
- **72 pruebas automáticas superadas**: 51 de lógica y 21 en la escena real.
- Tres vacas viven dos días en un corral cerrado en cada nivel de detalle: ninguna se sale, ninguna enferma y hacen todas las actividades.
- Un paso de 24 horas da el mismo resultado que 1.440 de un minuto. La leche producida cerca y lejos difiere menos de un 5 %.
- Vistas cercana y lejana comprobadas en el juego compilado.
- Rendimiento medido el 01/01/2027 con el equipo libre, a 1920 × 1080: entre 104 y 223 fps, sin pérdida apreciable respecto a la Fase 2.
- Coste solo de la simulación, con el equipo ocupado: 2.000 vacas repartidas por el mapa, 1,1 ms por fotograma de media, con picos de hasta 61 ms.

### Ajustes tras la revisión del responsable
- 31/12/2026: destellos blancos en las vacas. Un cálculo de brillo se disparaba en los bordes de cascos y patas, y otro en briznas de hierba vistas de canto. Corregidos, con una prueba que revisa todos los píxeles.

### Limitaciones y errores conocidos
- Los picos con miles de animales vienen de coincidir muchas decisiones en un fotograma. Con tres vacas no se notan; se repartirán en la Fase 11.
- La leche se acumula en la ubre (16 L) y ahí se detiene: **ordeñar pertenece a la Fase 4**.
- El forraje se rellena gratis hasta la Fase 4.
- La salud baja sin comida o agua, pero las vacas no mueren. No hay enfermedades (Fase 5).
- El pasto no se agota. Las vacas no beben del río ni del lago.
- No entran en el establo ni en el granero; sí en el refugio.
- Las vacas de pie pueden asomar la cabeza entre las tablas de una valla.
- Las puertas nuevas miden al menos 2 m para que quepa una vaca.

---

## Fase 4. Producción y economía

- [x] Ordeño de una vaca o de todas a la vez
- [x] Inventario de leche y forraje con capacidad; el tanque y el granero la amplían
- [x] Dinero, con contabilidad por categorías y cierre diario
- [x] Venta al mayorista, con precio que varía cada día
- [x] Primera tienda: vende sola de 9:00 a 20:00, con precio a elección del jugador y clientela limitada
- [x] Gastos: construcción, forraje, agua, cuidados y mantenimiento
- [x] Compra y venta de vacas; las tres primeras son gratuitas
- [x] Devolución de la mitad al eliminar una pieza, y del total al deshacer
- [x] Ventana de cuentas (C) y saldo siempre visible
- [x] Dinero, existencias y precios incluidos en la partida; las partidas de la Fase 3 siguen cargando

**Resultado esperado:** producir leche con las vacas, venderla y obtener dinero. **Conseguido.** Autorizada y guardada en git el 01/01/2027.

### Pruebas realizadas
- **90 pruebas automáticas superadas**: 65 de lógica y 25 en la escena real.
- Equilibrio simulado durante 30 días con un jugador que atiende la granja cada seis horas: compra la tienda el día 5, nunca entra en números rojos y termina con unos 4.000 €.
- Granja de muestra con tienda y tanque, a 1920 × 1080: entre 118 y 194 fps.
- La tienda ingresa lo mismo calculada de una vez o en miles de pasos.

### Limitaciones y errores conocidos
- Se ordeña pulsando un botón: los trabajadores que lo harán solos llegan en la Fase 6.
- La tienda atiende a una clientela calculada; los visitantes que caminan y compran son la Fase 8.
- Solo hay dos recursos (leche y forraje). La leche no caduca y no se transforma en queso ni mantequilla.
- Los almacenes son comunes: no hay que transportar nada entre edificios hasta que haya vehículos (Fase 7).
- Con saldo negativo no se puede comprar, pero no hay quiebra ni préstamos.
- El equilibrio se ha comprobado con 3 vacas, no con un rebaño grande.
- Límite de 40 vacas.

---

## Fase 5. Animales avanzados

### Bloque 1. Nuevas especies
- [x] Sistema de especies reutilizable: cada una es un plano (cuerpo y movimiento) y una ficha (números)
- [x] Ovejas: lana; se ven más delgadas al esquilarlas
- [x] Cabras: leche de cabra
- [x] Gallinas: huevos, que se recogen enteros
- [x] Cerdos: engordan y crecen a la vista; se venden por su peso
- [x] Pienso, comedero bajo y bebedero bajo: cada animal usa solo lo que alcanza
- [x] Gallinero, solo para gallinas
- [x] Cuentas y tienda con varios productos, cada uno con su precio y clientela

### Bloque 2. Cría
- [x] Sexos: se elige al comprar; toro, macho cabrío y gallo con modelo propio
- [x] Reproducción decidida por el jugador: premio de cría a una hembra, un parto por premio
- [x] Cortejo animado, gestación y nacimientos
- [x] Crías con modelo propio, que maman, siguen a su madre y crecen hasta adultas
- [ ] Genética: características que se heredan y varían
- [ ] Razas
- [ ] Enfermedades y cuidados veterinarios

**Resultado esperado:** sistema de animales escalable y reutilizable. **Parcial:** lo es para añadir especies; falta la cría.

### Pruebas realizadas
- **143 pruebas automáticas superadas**: 114 de lógica y 29 en la escena real. Las de especies usan las fichas reales del juego.
- Sin premio, ninguna especie cría en diez días. Con un premio, exactamente un parto, y las crías llegan a adultas sanas, cerca y lejos de la cámara.
- Cada especie vive tres días, cerca y lejos de la cámara, sin escaparse ni enfermar. También las cinco juntas en un mismo corral.
- Beneficio por animal y día, con venta al mayorista:

| Especie | Precio | Ingresa | Cuesta | Gana | Se paga en |
|---|---|---|---|---|---|
| Vaca | 480 € | 33,34 € | 2,18 € | 31,16 € | 15 días |
| Cerdo | 90 € | 12,57 € | 1,49 € | 11,08 € | 8 días |
| Cabra | 170 € | 9,67 € | 1,02 € | 8,65 € | 20 días |
| Oveja | 140 € | 9,18 € | 0,93 € | 8,25 € | 17 días |
| Gallina | 14 € | 1,00 € | 0,16 € | 0,84 € | 17 días |

- Cría, por hembra y vendiendo las crías ya adultas:

| Especie | Premio | Crías | Gestación | Hasta adulta | Gana al día |
|---|---|---|---|---|---|
| Vaca | 150 € | 1 | 3 días | 5 días | 20 € |
| Oveja | 80 € | 1-2 | 2 días | 3,5 días | 9 € |
| Cabra | 90 € | 1-2 | 2 días | 3,5 días | 13 € |
| Cerda | 200 € | 3-5 | 2 días | 5 días | 10 € |
| Gallina | 18 € | 2-4 | 1 día | 2,5 días | 1,35 € |

- Rendimiento con 38 animales de cinco especies: entre 116 y 184 fps a 1920 × 1080.

### Ajustes tras la revisión del responsable
- 01/01/2027: se retira la lista de nombres de la pantalla; el nombre solo aparece en la ficha del animal. Un aviso sin nombres lleva a los que necesitan atención.
- 01/01/2027: los controles pasan a una pantalla propia del menú (también con F1).

### Limitaciones y errores conocidos
- El cortejo es un saludo afectuoso: no se representa el apareamiento.
- Las crías todavía no heredan nada de sus padres; llegará con la genética.
- El corderito y el lechón usan el modelo adulto a escala, con la cabeza mayor.
- Las gallinas no incuban huevos: los pollitos nacen a su lado.
- Los cerdos dejan de crecer al llegar a su peso máximo (unos 15 días): a partir de ahí solo cuestan dinero.
- Las gallinas no ponen en los ponederos: los huevos se recogen de cada gallina.
- Las especies pequeñas guardan con las vallas la misma distancia que una vaca.
- Los modelos siguen siendo provisionales, creados por código.

---

## Fase 6. Trabajadores autónomos
- [ ] Personajes, tareas, desplazamiento, profesiones, contratación, salarios y zonas

## Fase 7. Vehículos
- [ ] Tractores, camiones, todoterrenos, remolques, maquinaria y transporte

## Fase 8. Visitantes y negocios
- [ ] Visitantes, restaurantes, tiendas, mercados, servicios, satisfacción e ingresos

## Fase 9. Expansión del mundo
- [ ] Compra de terrenos, carga progresiva de teselas, biomas, ecosistemas y zonas explorables

## Fase 10. Mejoras gráficas y ambientales
- [ ] Modelos y animaciones definitivos, vegetación, clima, estaciones, día y noche, sonido

## Fase 11. Optimización
- [ ] Grandes cantidades de animales y trabajadores, memoria y mapas grandes

## Fase 12. Multijugador
- [ ] Solo cuando el modo individual sea estable

---

## Cómo trabajar con el proyecto

| Tarea | Cómo |
|---|---|
| Jugar en el editor | Abrir `Assets/_Project/Scenes/World.unity` y pulsar Play |
| Cambiar el mundo | Editar `Settings/WorldDefinition` y usar `Imperio Animal > Regenerar mundo (sin texturas)` |
| Ajustar la cámara | Editar `Settings/CameraRigSettings` |
| Rehacer los modelos construibles | `Imperio Animal > Regenerar piezas construibles` |
| Añadir una pieza | Crear una `Pieza construible` en `Settings/Construction` y añadirla al catálogo |
| Añadir una especie | Describir su plano en `Editor/AnimalBlueprints.cs` y usar `Imperio Animal > Regenerar animales` |
| Ajustar precios y gastos | Editar las fichas de `Settings/Construction`, `Settings/Species` y `Settings/Economy` |
| Compilar | `Imperio Animal > Compilar para Windows` → `Builds/Windows/ImperioAnimal.exe` |
| Pasar las pruebas | `Window > General > Test Runner` |
| Capturas y rendimiento | `ImperioAnimal.exe -ia-tour "C:\carpeta"`; con `-ia-farm`, sobre una granja de muestra |

> Regenerar el mundo **sobrescribe** `Generated/` y la escena `World.unity`.
