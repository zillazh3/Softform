<div align="center">

<img src="https://raw.githubusercontent.com/zillazh3/Softform/main/assets/icon/softform_logo_oscuro.png" alt="Logo de Softform" width="140">

# Softform

**Física de cuerpo blando para avatares de VRChat (pechos y glúteos).**

### [**Página de instalación &rarr; zillazh3.github.io/Softform**](https://zillazh3.github.io/Softform/)

[Instalación](#instalación) &nbsp;&middot;&nbsp; [Inicio rápido](#inicio-rápido) &nbsp;&middot;&nbsp; [Cómo se usa](#cómo-se-usa) &nbsp;&middot;&nbsp; [Costo](#costo-y-presupuesto) &nbsp;&middot;&nbsp; [Preguntas frecuentes](#preguntas-frecuentes) &nbsp;&middot;&nbsp; [English](README.md)

</div>

---

Softform construye las cadenas de PhysBones, los constraints, una capa de FX y un submenú radial al momento de armar el avatar (NDMF + Modular Avatar). El avatar original nunca se modifica.

Requisitos: Unity 2022.3, VRChat Avatars SDK >= 3.10.6, NDMF >= 1.15.0, Modular Avatar >= 1.19.0. La versión en inglés es más detallada.

## Instalación

**Con el VRChat Creator Companion (recomendado)**

1. Abre la **[página de instalación](https://zillazh3.github.io/Softform/)** y pulsa **Add to VCC**. O abre **VCC > Settings > Packages > Add Repository** y pega `https://zillazh3.github.io/Softform/index.json`.
2. En tu proyecto agrega **Softform** desde la lista de paquetes. VCC también instala NDMF y Modular Avatar si faltan.

**Con el .unitypackage** (de los [releases de GitHub](https://github.com/zillazh3/Softform/releases) o de Booth): instala primero el VRChat Avatars SDK, NDMF y Modular Avatar (con VCC) y luego importa el `.unitypackage`.

## Inicio rápido

1. Abre **Tools > Softform > Setup** y elige tu avatar (usa el que tengas seleccionado, o el único de la escena).
2. Softform muestra los huesos de pecho y de glúteo, la malla del cuerpo y los blendshapes de tamaño que encontró por nombre. Corrige lo que esté mal y pulsa **Agregar Softform Breast** y / o **Agregar Softform Glutes**. Un solo deshacer lo quita. Crea un objeto **Softform** bajo el avatar y lo selecciona.
3. Elige un preset en el componente, y sube el avatar o usa Build & Test. Todo se genera al armar el avatar y el componente se elimina del avatar final.

También puedes agregar los componentes a mano: **Softform > Softform Breast** / **Softform > Softform Glutes** en cualquier objeto bajo el avatar, y **Suggest bones by name** en el inspector. Los PhysBones y los contactos sí se simulan en Play; instala Gesture Manager para probar el menú radial.

## Cómo se usa

- El inspector tiene cuatro pestañas: **Setup** (huesos, mesh), **Physics** (preset y valores), **Effects** (gravedad, tacto; volumen en los glúteos) e **Info** (idioma, costo y rank). Los problemas aparecen arriba de todas las pestañas y muchos tienen un botón para arreglarlos. El idioma (Auto / English / Español México) se cambia en la pestaña Info.
- **Presets:** 15 presets listos (Natural, Sport, Firm, Perky, Soft, Heavy, Jelly y la familia bouncy). Puedes editar los valores, **guardar el actual como preset nuevo**, o **importar / exportar JSON** para compartirlos (hay ejemplos en la carpeta `Presets` del paquete). Solo se construye el preset elegido, así que el conteo de PhysBones se mantiene bajo. Con **Mirror L/R**, el lado derecho recibe una pequeña variación fija (**Asymmetry**) para que no se muevan como espejo perfecto.
- **Glúteos:** los huesos del glúteo ya deben existir y tener pesos en tu avatar (créalos en Blender; Softform no los crea ni los pesa). Hay tres presets (*Glute Natural* por defecto, *Glute Firm*, *Glute Bouncy*), colliders de muslo para sentarse, plano de piso opcional, volumen (aplastar y ensanchar), tacto y nalgada con sonido, partículas y rebote exagerado, y seguimiento del tamaño con tus blendshapes. Los valores son un punto de partida: afínalos en Play.
- **Tacto:** las manos de otros jugadores (y las tuyas) aplastan el pecho o el glúteo al acercarse. *Touch Others* y *Touch Self* pueden estar en **Off** (no se construye), **En el menú** (un toggle) o **Siempre activo** (sin entrada de menú ni bit sincronizado). *Allow Others Grab* agrega un toggle y un segundo juego de PhysBones que otros pueden agarrar (duplica PhysBones y transforms).
- **Tamaño:** si el control de tamaño de tu avatar es un blend tree 1D que anima blendshapes, enuméralos en *Shape and size* y Softform lo sigue. Si lo hacen toggles de VRCFury u otra cosa, activa *Manual size source* y da el parámetro y los pesos.
- **Menú radial:** cada módulo agrega un submenú; con dos módulos aparece además **All** (`SF/On`, 1 bit) que apaga todo.

| Entrada | Significado | Bit sincronizado |
|---|---|---|
| On | Interruptor general del módulo | sí |
| Gravity | Estirar / aplastar / abrir según la postura | sí |
| Touch Others | Las manos de otros aplastan (si está "En el menú") | sí |
| Touch Self | Tus propias manos aplastan (si está "En el menú") | sí |
| Allow Grab | Otros pueden agarrar (solo si Allow Others Grab está activo) | sí |

## Costo y presupuesto

Build por defecto del módulo de pechos: 3 PhysBones, 6 transforms afectados, 8 contactos y 4 bits sincronizados. El panel de rendimiento muestra el conteo en vivo y el rank en PC / Quest.

| Límite "Excellent" de VRChat (PC) | Valor |
|---|---|
| Componentes PhysBone | 4 |
| Transforms afectados | 16 |
| Colliders | 4 |
| Colisiones por revisar | 32 |
| Contactos | 8 |

Parámetros sincronizados: todos los módulos de Softform juntos usan como máximo 8 bits; el módulo de pechos solo, 5. La pareja por defecto (pechos + glúteos) usa 6.

## Preguntas frecuentes

- **¿Funciona en Quest?** Todavía no: no hay variante para Quest. Cualquier AudioSource (el sonido de la nalgada) deja el avatar en Very Poor en Quest.
- **"No hand PhysBoneColliders found":** agrega VRCPhysBoneColliders a tus manos (se detectan solos en rigs humanoides) o asígnalos en *Hand colliders*.
- **"Base bones are not X-symmetric":** las bases izquierda y derecha están a más de 5 mm de ser espejo; corrige el rig o ignora el aviso.
- **"Existing PhysBone ... will be disabled":** los PhysBones que ya mueven esos huesos se desactivan al armar para que no peleen con Softform.
- **Los colliders no siguen el tamaño cuando lo cambian toggles de VRCFury:** activa *Manual size source* y da el parámetro y los pesos por blendshape.
- **Parámetros sincronizados sobre el presupuesto:** apaga *Allow Others Grab* (el botón de arreglo lo hace), pon un toggle de tacto en *Siempre activo*, o libera memoria de parámetros en otro lado.
- **Seated / AFK:** Softform usa los parámetros Bool integrados de VRChat `Seated` y `AFK`; Softform no los sincroniza.
- **Compatibilidad con Avatar Optimizer (AAO):** Softform elimina su componente antes de Trace and Optimize y solo genera componentes estándar de VRChat y Modular Avatar. No necesitas configurar nada.

El texto en español del inspector está escrito a mano; las correcciones son bienvenidas.

## Créditos y licencia

- Logo de **Lord_Aspen**, usado con su permiso. El logo no está cubierto por la licencia de abajo.
- Los sonidos de nalgada (`Audio/SF_Slap_1..5.wav`) fueron grabados por el autor para Softform y están cubiertos por la licencia.
- Código, presets, sonidos y documentación: MIT, ver [LICENSE.md](LICENSE.md).
