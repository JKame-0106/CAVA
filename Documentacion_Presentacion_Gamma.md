# Cava de Vinos — Escena del Crimen (Diorama 3D Interactivo)
> **Documentación Grupal e Individual (Equipo: José Moreno, Carlos y Briana)**  
> **Libro de Arte en Figma:** https://www.figma.com/design/vmZlIU1V7UuVix67nnADyU/Biblioteca-de-referencias  
> **Motor:** Unity 6 (`6000.3.11f1`, URP) | **Modelado:** Blender 5.3 | **Texturizado:** Substance 3D Painter (`2048×2048` PBR)

---

# Diapositiva 1: Portada Grupal — Cava de Vinos: Escena del Crimen

## *"Una cava de vinos clandestina y terrorífica donde la oscuridad guarda los secretos más oscuros."*
* **Proyecto Final — Gráfica 2:** Diorama 3D interactivo de exploración atmosférica en tercera persona.
* **Integrantes del grupo (3):** **José Moreno**, **Carlos** y **Briana**.
* **Flujo completo de producción:** Figma (*Libro de Arte*) → IA Arquitectónica (*Plano y cotas*) → Unity ProBuilder (`1:1`) → Blender 5.3 → Substance 3D Painter (`2K` PBR) → Unity 6 URP.

`[INSERTAR BEAUTY SHOT PORTADA: Entrada exterior bajo la lluvia o Salón Principal iluminado con faroles]`

---

# PARTE 1 — SECCIÓN GRUPAL: LIBRO DE ARTE, ARQUITECTURA, TÉCNICAS E ILUMINACIÓN

---

# Diapositiva 2: Libro de Arte — Referencias Visuales y Moodboard (Figma)

## Dirección Artística y Narrativa Ambiental
* **Concepto central:** Bodega subterránea clásica en piedra, abandonada y convertida en el escenario de un asesinato reciente.
* **Recopilación colaborativa:** Todas las referencias de arquitectura, iluminación, desgaste, props y atmósfera se centralizaron en el tablero de **Figma** (*Biblioteca de Referencias — Página 1*, 30 imágenes curadas).
* **Narrativa ambiental (Environmental Storytelling):** Un rastro de sangre desciende desde el umbral exterior y los peldaños de la escalera hasta el cadáver central, rodeado de barriles destruidos, botellas rotas, vidrios esparcidos y telarañas densas.

*(Imagen integrada en Canva: `figma_artbook_page1.png` — Figma `Biblioteca de referencias`, Página 1)*

---

# Diapositiva 3: Libro de Arte — Estudio de Materiales y Paleta (Figma)

## Cohesión de Superficies y Contraste Cromático
* **Estudio PBR de superficies** (Figma *Biblioteca de Referencias — Página `materiales`*): mampostería de piedra húmeda, tablones de madera envejecida, hierro forjado oxidado y vidrio verde oscuro de bodega.
* **Paleta contrastada:** Azules fríos nocturnos en el exterior lluvioso frente a tonos ámbar cálidos de farol y rojo oscuro coagulado en el interior.
* **Cohesión entre propios y externos:** Los materiales PBR propios (`M_Barril.mat` y `M_Botellas_Vidrio.mat`) se reutilizaron también sobre los escombros de barriles destruidos y vidrios rotos externos para mantener una identidad visual única.

*(Imagen integrada en Canva: `figma_artbook_materiales.png` — Figma `Biblioteca de referencias`, Página `materiales`)*

---

# Diapositiva 4: De las Referencias al Plano con IA y Arquitectura en ProBuilder

## Pipeline Arquitectónico: Figma → IA Arquitectónica → Unity ProBuilder (`1:1`)
1. **Generación de plano conceptual con IA:** Se entregaron todas las referencias del Libro de Arte de Figma a una herramienta de IA arquitectónica para sintetizar una **planta superior (top-down)**, un **corte lateral** y las **dimensiones exactas por sección** (`Geometria_Unity.json` / `Blueprint_Cava_Unity.pdf`).
2. **Construcción nativa en Unity ProBuilder (`Diorama_Cava`):** Traducción exacta a escala humana real (`1 unidad = 1 metro`, jugador de `1.72 m`, altura interior uniforme de `5.60 m`) con **6 zonas conectadas**: Patio Exterior (`Y = 2.40 m`), Escalera de 12 peldaños con barandal, Salón Principal (`12 × 8 m`), Pasillo de Vinos, Oficina Antigua, Sala de Cata y Anexo.
3. **Edición a nivel de vértices/caras:** Las salas laterales se ampliaron modificando directamente la geometría ProBuilder manteniendo `Transform Scale = (1,1,1)` para conservar el grosor real de los muros (`0.35 m`) y evitar deformaciones en las UVs.
4. **Volumen arquitectónico y arcos limpios:** Vigas, ménsulas y arcos fajones en techo + **5 accesos interiores** con `PF_Arco` sin caras superpuestas (`0` Z-fighting).

*(Imagen integrada en Canva: lámina conceptual y plano top-down `Cava de Vinos - Escena de Asesinato`)*

---

# Diapositiva 5: Técnicas de Materiales — Parallax Occlusion Mapping y PBR `2K`

## Relieve Realista con Rendimiento Óptimo en URP
* **Parallax Occlusion / Height Mapping (POM) en muros y suelos:** Aplicado sobre ProBuilder mediante materiales `URP/Lit` con mapeo **World Space (`1 m = 1 UV`)** y tangentes recalculadas:
  * Muros (`M_Cava_Muros_POM_Base`): set `OldRockWall` (`BaseColor`, `Normal`, `Height`, `AO`).
  * Suelos (`M_Cava_Suelos_Base`): set `CobblestonePath` (`BaseColor`, `Normal`, `Height`, `AO`).
* **Flujo PBR `2048×2048` en Substance 3D Painter:** Baking High-to-Low por coincidencia de nombres (`_high`/`_low`) generando `Normal`, `AO`, `Curvature`, `World Space Normal` y `Thickness`, exportado a Unity URP (`BaseColor`/`BaseMap`, `Normal`, `MetallicSmoothness`/`MaskMap`, `Height` y `Emissive`).
* **Reutilización de materiales propios:** `M_Barril.mat` viste los 33 barriles intactos + 21 piezas de barriles destruidos; `M_Botellas_Vidrio.mat` viste las botellas propias + 10 botellas rotas + 10 grupos de vidrio esparcido.

`[INSERTAR CAPTURA UNITY: Primer plano de muro de piedra POM junto a PF_Arco y barriles rotos/intactos]`

---

# Diapositiva 6: Técnicas de Iluminación Atmosférica y VFX en Tiempo Real

## Contraste Cinematográfico: Tormenta Exterior vs. Penumbra Cálida Interior
* **Patio Exterior Nocturno:**
  * Skybox nocturno `Night MoonBurst` (`AllSkyFree`).
  * Sistema de partículas de lluvia (`FX_Lluvia_Exterior`) sobre el patio de acceso.
  * **Relámpagos visuales sin audio (`FX_Relampago_Exterior` / `ExteriorLightningFlash.cs`):** `Spot Light` (`range = 19.5 m`) + relleno puntual (`11 m`) con **pulso doble blanco-azulado frío** (`0.12 s` + caída + `0.20 s` → `0`) cada **26–34 s**, confinado al exterior para no iluminar el sótano cerrado.
* **Interior de la Cava:**
  * **9 faroles interactivos (`PF_FAROL` / `CavaFarolInteractuable.cs`):** Point Lights cálidas con parpadeo sutil por Perlin Noise y mapa `Emissive` en cristales.
  * **Polvo ambiental reactivo a la luz (`01_FX_Polvo_Interior`):** 6 emisores confinados exactamente al volumen interior de cada sala usando **`Universal Render Pipeline/Particles/Lit`** (`M_Polvo_Ambiente_Lit.mat`, `Soft Particles` + `Camera Fading`), apenas perceptibles en oscuridad y visibles al atravesar los haces de luz.

`[INSERTAR BEAUTY SHOT UNITY: Contraste de iluminación interior con faroles y polvo flotante]`

---

# Diapositiva 7: Técnicas de Gameplay, Animación Humanoid y Optimización

## Exploración Realista, Colisiones Reales y Build Ligera
* **Locomoción Humanoid fluida (sin salto):** Avatar `IdleAvatar` + `AC_Player_Cava.controller` con **Blend Tree 2D Freeform Directional** (`MoveX`, `MoveZ`, `Speed` con `dampTime = 0.14 s`) alineado a la cámara. Se eliminó completamente el salto (`Space`/`Jump` y estados `Jump/Fall`), dejando gravedad firme para subir/bajar escaleras con fluidez.
* **Interacciones programadas en C# (`10` scripts propios):**
  * **Portón doble (`CavaPuertaDobleInteractuable`)** y **9 faroles (`CavaFarolInteractuable`)** con triggers compactos separados.
  * **4 bancas exteriores reescaladas a proporción humana** (`1.28 m → 0.86 m`, asiento `~0.46 m`) con animación de **sentado en 2 fases** (`Sitting` transición → `Sitting02` loop).
  * **6 bloques de estantes de botellas (`CavaEstanteBotellasInteractuable`):** acopla `PF_BotellaVino` a `RightHand_Socket` (`Picking Up Object`) y la suelta con `Rigidbody` + `CapsuleCollider` (`soltar`).
  * **Investigación detectivesca (`CavaPistaInteractuable` + `CavaSubtitulosUI`):** animación agachada (`Standing To Crouched → Kneeling Inspecting → Crouched To Standing`) en el cadáver y el muro con sangre + subtítulos UI en español con fade suave.
* **Colisiones reales y optimización:**
  * Colliders sólidos ajustados a barriles, botellas, estantes, cajas, bancas, cadáver y **collider compuesto de 3 `BoxCollider` en `PF_Arco`** (pilares + dintel, 5/5 pasos libres); sangre y telarañas sin collider.
  * Auditoría y limpieza de **371 archivos sin referencia**: `Assets/` se redujo de **~2.18 GB a `218.32 MB`** (`-90%`, **`0` referencias rotas**).

`[INSERTAR CAPTURA UNITY: Modo Play inspeccionando pista con el panel inferior de subtítulos visible]`

---

# Diapositiva 8: Reparto Grupal de Modelos Propios (3 Integrantes)

## Distribución Equilibrada del Equipo (Cumplimiento ≥ 25% Propios)

| Integrante | Modelos Propios Asignados | Geometría Final | Mapas PBR (`2048×2048`) | Integración en `DIORAMS.unity` |
| :--- | :--- | :--- | :--- | :--- |
| **José Moreno** | **1. Caja de Vino + 8 Botellas + 24 Clavos** (`caja de vino.blend`) | High: `1,127,136` → Low: **`28,348` tris** (`-97.48%`) | `SUBCAVA.spp` • 3 materiales (12 mapas) | 25 cajas + 10 botellas sueltas + 57 estantes + interacción `RightHand_Socket` |
| **José Moreno** | **2. Portón / Puerta Doble** (`02_Portal_Puerta_Doble.blend`) | **`8,632` tris** (`4,620` verts) | `subpuerta.spp` • 3 materiales (9 mapas) | `PF_puerta` interactiva en acceso principal con colisiones dinámicas |
| **Carlos** | **1. Barril de Vino** (`barril_low.fbx`) | **`1,144` tris** (`576` verts) | `M_Barril` • 3 mapas (`BaseMap`, `Normal`, `MaskMap`) | 33 barriles con `CapsuleCollider` + material reutilizado en 21 piezas rotas |
| **Carlos** | **2. Arco de Piedra Interior** (`03_Arco_Interior.blend`) | **`1,260` tris** (`672` verts) | `subarco.spp` • `M_Piedra_Arco` (3 mapas) | 11 arcos (5 pasos + 6 nichos) con collider compuesto de 3 partes |
| **Briana** | **1. Farol de Pared** (`04_Farol_Pared.blend`) | **`1,476` tris** (`832` verts) | `subfarol.spp` • 2 materiales + `Emissive` (7 mapas) | 9 faroles interactivos `PF_FAROL` con luz cálida parpadeante |
| **Briana** | **2. Cartel de la Cava** (`01_Cartel_Cava.blend`) | **`3,470` tris** (`1,795` verts) | `sebcartel.spp` • 2 materiales (6 mapas) | `Pf_cartel` en la fachada exterior sobre el portón |
| **Briana** | **3. Caja de Madera** *(en entrega)* | *Pendiente de integración final* | *Espacio reservado* | Actualmente representada por `12` placeholders blancos (`Placeholder_Caja_Faltante_01..12`) |
| **Grupo (Compartido)** | **Arquitectura ProBuilder (`Diorama_Cava`) + 10 Scripts C#** | 6 salas, escalera, bóvedas/vigas | POM `OldRockWall` + `CobblestonePath` | Base arquitectónica e interactividad completa del diorama |

---

# Diapositiva 9: Fuentes y Enlaces de Assets Externos (≤ 75%)

## Catálogo de Recursos Externos y Verificación de Porcentaje

| Asset / Recurso Externo | Uso en Escena | Plataforma / Fuente | Enlace de Referencia |
| :--- | :--- | :--- | :--- |
| **Cadaver 2** (Wili34986) | Víctima central (`scene`) + pista | Sketchfab (`CC-BY-4.0`) | https://sketchfab.com/3d-models/cadaver-2-0bbb660ac4334ada85a65427a2a07a02 |
| **Broken Glass** (mkelly2024) | 10 grupos de vidrio roto (con `M_Botellas_Vidrio`) | Sketchfab (`CC-BY-4.0`) | https://sketchfab.com/3d-models/broken-glass-f32b81b4692e412e9f2c621f2d0597b6 |
| **Wooden Barrels 01** (`wooden_barrels_01`) | 17 piezas rotas de barril (con `M_Barril`) | Poly Haven (`CC0`) | https://polyhaven.com/a/wooden_barrels_01 |
| **Bottles & Shelves** (solo bases) | 57 bases de estantes fusionadas con botellas propias | Sketchfab | https://sketchfab.com (pack `bottles-and-shelves`) |
| **Broken Bottle** (`ct4012-2020-broken-bottle`) | 10 botellas rotas (con `M_Botellas_Vidrio`) | Sketchfab | https://sketchfab.com (pack `ct4012-2020-broken-bottle`) |
| **Destroyed Wooden Barrel** (`Barrel2`) | 3 barriles destruidos (con `M_Barril`) | Sketchfab | https://sketchfab.com (pack `destroyed-wooden-barrel`) |
| **Blood Spattered** (`sangre.fbx`) & **Cobwebs** (`Cobweb.fbx`) | 28 manchas de sangre + 37 telarañas | Sketchfab | https://sketchfab.com |
| **Private Investigator + 13 Clips** | Personaje jugador + animaciones Humanoid | Adobe Mixamo | https://www.mixamo.com |
| **AllSky Free — 10 Sky / Skybox Set** (`Night MoonBurst`) | Skybox nocturno exterior | Unity Asset Store (`rpgwhitelock`) | https://assetstore.unity.com/packages/2d/textures-materials/sky/allsky-free-10-sky-skybox-set-146014 |
| **Demo City By Versatile Studio** (10 props urbanos) | Entorno calle exterior + 4 bancas reescaladas | Unity Asset Store (`Versatile Studio`) | https://assetstore.unity.com |
| **Texturas PBR Piedra/Empedrado** (`OldRockWall`, `CobblestonePath`) | Muros y suelos POM en ProBuilder | Librerías PBR (`ambientCG` / PBR) | https://ambientcg.com |

* **Verificación de rúbrica:** **8 activos propios / 29 totales = `27.6%` propios globales** (**`44.4%`** propios dentro de la cava) — cumple el mínimo **≥ 25%**.

---

# Diapositiva 10: Galería de Beauty Shots en Unity

1. `[INSERTAR BEAUTY SHOT 1: Entrada exterior bajo lluvia nocturna y relámpago con portón doble, cartel, farol y bancas]`
2. `[INSERTAR BEAUTY SHOT 2: Descenso por la escalera de piedra con sangre en peldaños, telarañas y vista del Salón]`
3. `[INSERTAR BEAUTY SHOT 3: Escena central del crimen con cadáver, mancha en muro, vineras del muro oeste y polvo iluminado]`
4. `[INSERTAR BEAUTY SHOT 4: Pasillo de Vinos con arcos murales, estantes con botellas propias y barriles destruidos]`
5. `[INSERTAR BEAUTY SHOT 5: Gameplay del detective recogiendo una botella del estante o inspeccionando pista con subtítulo]`

---

# PARTE 2 — SECCIÓN INDIVIDUAL 1: JOSÉ MORENO

---

# Diapositiva 11: José Moreno — Asset 1: Caja de Vino y Botellas (Referencias)

* **Rol en escena:** Asset héroe modular (`25` cajas completas + `10` botellas sueltas + decenas de botellas integradas en los `57` estantes de la cava + botella interactiva física en gameplay).
* **Referencias visuales (Libro de Arte en Figma):** Estudio de tablones rústicos envejecidos con astillado en aristas, `24` clavos metálicos forjados y `8` botellas tipo Burdeos de vidrio verde oscuro con división interior.

`[INSERTAR CAPTURA DESDE FIGMA: Referencias específicas de caja de madera oscura, botellas y clavos]`

---

# Diapositiva 12: José Moreno — Caja de Vino: Esculpido High-Poly (`1,127,136` Tris)

* **Archivo fuente:** `caja de vino.blend` (colecciones `A4_*`).
* **`A4_01_Madera` (7 tablas con `Multiresolution` niveles 2–3):** **`1,065,216` triángulos** esculpidos con vetas profundas, golpes y desgaste en esquinas.
* **`A4_03_Clavos` (24 clavos con `Subdivision Surface`):** **`36,864` triángulos**.
* **`A4_02_Botellas` (8 botellas de vino):** **`25,056` triángulos** (`3,132` tris por botella).
* **Total High-Poly evaluado:** **`1,127,136` triángulos (~1.13 M)**.

*(Imágenes integradas en Canva: `03_Proceso_A4_SculptMode.png` y `06_Beauty_A4_HighPoly_1.png`)*

---

# Diapositiva 13: José Moreno — Caja de Vino: Retopología Low-Poly (`28,348` Tris) y UVs

| Componente | High-Poly (`A4_*`) | Low-Poly (`A5_*` / `CajaVino_Low.fbx`) | Reducción |
| :--- | ---: | ---: | :-: |
| Madera (7 tablas) | 1,065,216 tris | **1,420 tris** (`744` verts, `Weighted Normal`) | **-99.87%** |
| Clavos (24 piezas) | 36,864 tris | **1,872 tris** (`984` verts — `78` tris/clavo) | **-94.92%** |
| Botellas (8 piezas) | 25,056 tris | **25,056 tris** (`3,132` tris/botella reutilizable) | Malla héroe |
| **TOTAL** | **1,127,136 tris** | **28,348 tris (`14,272` vértices)** | **-97.48%** |

* **UVs (`UVMap`):** Costuras ocultas en aristas naturales, empaquetado limpio en 3 Texture Sets con densidad de texeles uniforme.

*(Imágenes integradas en Canva: `04_Proceso_A5_LowPoly_Wireframe.png`, `05_Proceso_A5_UV_Editing.png` y `08_Beauty_A5_LowPoly_1.png`)*

---

# Diapositiva 14: José Moreno — Caja de Vino: Baking PBR `2K` e Integración Unity

* **Substance 3D Painter (`SUBCAVA.spp`):** Baking High-to-Low por nombre (`_high`/`_low`) a `2048×2048` (`Normal`, `AO`, `Curvature`, `World Space Normal`, `Thickness`).
* **3 materiales PBR exportados (`12` mapas `2048×2048` para URP):** `M_Madera_Caja`, `M_Clavos_Metal` y `M_Botellas_Vidrio` (`BaseColor`, `Normal`, `MetallicSmoothness`, `Height`).
* **Integración en Unity:** `PF_CajaVino_EscalaReal` (`0.50 × 0.34 × 0.32 m`, `BoxCollider`), `PF_BotellaVino` (`CapsuleCollider`, fusionada en los `57` estantes e interactiva en `RightHand_Socket` con `Rigidbody` al soltarla) y reutilización de `M_Botellas_Vidrio` en vidrio/botellas rotas.

*(Imagen integrada en Canva: `10_Proceso_A6_Exportacion_FBX.png`)*  
`[INSERTAR CAPTURA SUBSTANCE/UNITY: Viewport de SUBCAVA.spp y vista final en DIORAMS.unity]`

---

# Diapositiva 15: José Moreno — Asset 2: Portón y Puerta Doble Interactiva

* **Archivos fuente:** `02_Portal_Puerta_Doble.blend` → `02_Portal_Puerta_Doble.fbx` | Substance: `subpuerta.spp`.
* **Geometría game-ready:** **`8,632` triángulos (`4,620` vértices)** con `Weighted Normal` y `UVMap` limpio:
  * `Arco_Portal_Exterior`: `4,072` tris (`M_Piedra_Arco`).
  * `Puerta_Izquierda` y `Puerta_Derecha`: `2,280` tris c/u con pivotes exactos en bisagras (`M_Madera_Puerta` + `M_Metal_Herrajes`).
* **Texturizado PBR `2048×2048` (`9` mapas):** Piedra exterior húmeda, madera envejecida de gran espesor y herrajes metálicos forjados.
* **Integración en Unity (`PF_puerta`):** Script `CavaPuertaDobleInteractuable` con apertura/cierre fluido con `E / X` y colisiones sólidas dinámicas.

`[INSERTAR CAPTURA BLENDER / SUBSTANCE / UNITY: 02_Portal_Puerta_Doble.blend, subpuerta.spp y fachada exterior en DIORAMS.unity]`

---

# PARTE 3 — SECCIÓN INDIVIDUAL 2: CARLOS (PLANTILLA EDITABLE)

---

# Diapositiva 16: Carlos — Asset 1: Barril de Vino (`barril_low.fbx`)

* **Geometría Low-Poly verificada:** **`1,144` triángulos (`576` vértices)**, UV `Float2`, optimizado para instanciación masiva en bodega.
* **Material PBR `2048×2048` (`M_Barril`):** `BaseMap`, `Normal` y `MaskMap` (duelas de madera oscura envejecida y aros metálicos).
* **Integración en Unity (`PF_barril`):** **33 instancias** con `CapsuleCollider` sólido (`r = 0.35 m`, `h = 0.95 m`) + **material reutilizado en las 21 piezas de barriles destruidos** para unificar el estilo visual de toda la cava.
* **Notas del autor (Carlos):** `[Espacio editable para que Carlos agregue su proceso de modelado/esculpido y texturizado]`

`[INSERTAR CAPTURA DE CARLOS: Referencias, Blender Wireframe/UVs y Substance del Barril]`

---

# Diapositiva 17: Carlos — Asset 2: Arco de Piedra Interior (`03_Arco_Interior.blend`)

* **Geometría modular verificada:** **`1,260` triángulos (`672` vértices)** con `Weighted Normal` y `UVMap` limpio.
* **Material PBR `2048×2048` (`subarco.spp` → `M_Piedra_Arco`):** `BaseMap`, `Normal` y `MaskMap` calibrados para integrarse sin cortes con los muros POM de ProBuilder.
* **Integración en Unity (`PF_Arco`):** **11 instancias** (`5` arcos de paso entre habitaciones + `6` nichos murales para vineras) con **collider compuesto de 3 `BoxCollider`** (pilar izquierdo `0.45 m`, pilar derecho `0.45 m`, dintel superior con vano libre de `2.79 × 2.82 m`).
* **Notas del autor (Carlos):** `[Espacio editable para capturas y comentarios de Carlos]`

`[INSERTAR CAPTURA DE CARLOS: 03_Arco_Interior.blend, subarco.spp y vista de arcos en Unity]`

---

# PARTE 4 — SECCIÓN INDIVIDUAL 3: BRIANA (PLANTILLA EDITABLE)

---

# Diapositiva 18: Briana — Asset 1: Farol de Pared Interactivo (`04_Farol_Pared.blend`)

* **Geometría Low-Poly verificada:** **`1,476` triángulos (`832` vértices)** divididos en `Farol_Metal` (`1,332` tris) y `Farol_Cristales` (`144` tris) con `UVMap` limpio.
* **Materiales PBR `2048×2048` (`subfarol.spp`, `7` mapas):** `M_Metal_Farol` (`BaseMap`, `Normal`, `MaskMap`) y `M_Vidrio_Farol` (`BaseMap`, `Normal`, `MaskMap` + **`Emissive`** cálido).
* **Integración en Unity (`PF_FAROL`):** **9 faroles interactivos** con Point Light parpadeante (`CavaFarolInteractuable`) y trigger compacto (`r = 0.55 m`) sin solapamientos.
* **Notas de la autora (Briana):** `[Espacio editable para capturas y notas de Briana]`

`[INSERTAR CAPTURA DE BRIANA: 04_Farol_Pared.blend, subfarol.spp (mostrando mapa Emissive) y farol encendido en Unity]`

---

# Diapositiva 19: Briana — Asset 2: Cartel de la Cava (`01_Cartel_Cava.blend`)

* **Geometría final verificada:** **`3,470` triángulos (`1,795` vértices)** en `4` piezas (`Cartel_Tablas_Fondo`, `Cartel_Marco_Perimetral`, `Cartel_Esquineros_Metal`, `Cartel_Letras_Metal`) con `Weighted Normal` y `UVMap`.
* **Materiales PBR `2048×2048` (`sebcartel.spp`, `6` mapas):** `M_Madera_Cartel` y `M_Metal_Cartel` con desgaste de intemperie.
* **Integración en Unity (`Pf_cartel`):** Punto focal exterior sobre el portón de acceso bajo la lluvia nocturna.
* **Notas de la autora (Briana):** `[Espacio editable para capturas y notas de Briana]`

`[INSERTAR CAPTURA DE BRIANA: 01_Cartel_Cava.blend, sebcartel.spp y fachada en Unity]`

---

# Diapositiva 20: Briana — Asset 3 (Caja de Madera en Progreso) y Conclusiones del Equipo

### Caja de Madera (Espacio Reservado para Briana)
* **Estado actual en escena:** Representada mediante **12 placeholders blancos** (`Placeholder_Caja_Faltante_01..12` en `03_Placeholders_Cajas_Blancas`) con escala y ubicación listas para sustitución directa al recibir el FBX y mapas PBR finales.
* `[Espacio editable para que Briana inserte conteo de triángulos, UVs, Substance y capturas de su Caja de Madera]`

### Conclusiones Finales del Equipo (José Moreno, Carlos y Briana)
* **Cohesión visual y cumplimiento de rúbrica:** **`27.6%` propios globales (`44.4%` en interior)** combinando arquitectura ProBuilder, modelos propios con PBR `2K` y adaptación visual de recursos externos.
* **Optimización técnica verificada:** **`-97.48%`** de triángulos en el asset héroe (`1,127,136 → 28,348`) y **`-90%`** de peso total del proyecto Unity (`2.18 GB → 218.32 MB`) con `0` referencias rotas.
* **Diorama explorable completo:** Experiencia interactiva atmosférica a escala humana real (`1.72 m`) lista para exposición.
