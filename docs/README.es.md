<p align="center">
  <img src="../assets/icons/editor-256.png" width="96" alt="Sandcastle Editor">
  <img src="../assets/icons/launcher-256.png" width="96" alt="Iniciador de Sandcastle">
</p>

<h1 align="center">Sandcastle</h1>

<p align="center">
  <a href="../README.md">English</a> · <a href="README.de.md">Deutsch</a> · <a href="README.fr.md">Français</a> ·
  <b>Español</b> · <a href="README.pt.md">Português</a>
</p>

Sandcastle es una interfaz sencilla para **Windows Sandbox**: el Windows limpio y aislado que se ejecuta en una
ventana de tu PC y lo olvida todo al cerrarlo. En lugar de escribir archivos `.wsb` a mano, creas configuraciones en
un editor guiado en el que cada opción se explica con claridad, y las inicias con un clic.

Windows Sandbox no incluye nada de esto: de serie abre un Windows vacío que sirve para navegar un poco, y todo lo
demás –carpetas compartidas, un comando de inicio o herramientas preinstaladas– obliga a editar XML a mano.
Sandcastle es la interfaz que Microsoft dejó fuera, y convierte Windows Sandbox en una herramienta para trabajar de
verdad: probar software, abrir archivos poco fiables o tener una caja de herramientas lista para usar.

Sandcastle consta de dos programas:

| Programa | Función |
|---|---|
| **Sandcastle Editor** | Crear, editar, duplicar y eliminar configuraciones; importar y exportar archivos `.wsb`; hacer copias de seguridad de todas las configuraciones y restaurarlas. |
| **Iniciador de Sandcastle** | Muestra tus configuraciones como mosaicos y las inicia con un clic; crea accesos directos en el escritorio. |

## Funciones

- **Todas las opciones de Windows Sandbox**: red, carpetas compartidas (solo lectura o escritura), comando de inicio,
  aceleración gráfica (vGPU), micrófono, cámara web, impresoras, portapapeles, cliente protegido y memoria, cada una
  con una explicación de lo que hace y de su efecto en la seguridad.
- **Instalación automática de programas** en cada inicio: 7-Zip, Notepad++, VLC, Firefox, Sysinternals y miles más
  del catálogo de winget. Los instaladores se descargan una vez y se instalan de forma desatendida, incluso si el
  espacio aislado no tiene Internet.
- **Plantillas** para casos habituales: navegación segura, probar software, caja de herramientas, aislamiento máximo.
- **Comprobación en vivo** que avisa de carpetas inexistentes, carpetas compartidas con escritura arriesgadas y otros errores.
- **Accesos directos en el escritorio** que inician una configuración directamente.
- **Copia de seguridad y restauración** de todas las configuraciones en un único archivo `.zip`, por ejemplo para llevarlas a otro PC.
- **Cinco idiomas**: English, Deutsch, Français, Español, Português; por defecto, el idioma de Windows.
- Modo claro y oscuro, igual que Windows.

## Requisitos

- Windows 10 u 11 **Pro, Enterprise o Education** con la característica *Windows Sandbox* activada
  (menú Inicio → «Activar o desactivar las características de Windows» → *Windows Sandbox* y reiniciar).
- [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download); no es necesario en las compilaciones autónomas.
- Para la instalación automática de programas: el Administrador de paquetes de Windows (*Instalador de aplicación*
  de Microsoft Store).

## Primeros pasos

1. Descarga y extrae un archivo de versión o compílalo tú mismo (ver abajo).
2. Inicia **Sandcastle.Editor.exe**, haz clic en **Nueva configuración** y elige una plantilla.
3. Ajusta las opciones, **Guarda** e inicia el espacio aislado desde el editor (**Probar**) o con
   **Sandcastle.Launcher.exe**.

Mantén ambos programas en la misma carpeta: así se encuentran entre sí.

## Solución de problemas

**«Se perdió la conexión con el entorno de Windows Sandbox» o el espacio aislado se queda bloqueado al cargar:**
suele deberse al controlador gráfico. Cambia *Aceleración gráfica (vGPU)* a *Desactivado* en la configuración.

## Compilación

```powershell
.\build.ps1                                   # compilar (Release)
.\build.ps1 -Package zip                      # carpeta lista para usar + .zip en artifacts\release
.\build.ps1 -Bump minor -Icons -Clean -Package both -Tag   # versión completa
```

Requiere el SDK de .NET 11. Las opciones del script, la estructura del proyecto, las traducciones y los iconos se
describen en la documentación para desarrolladores (en inglés): **[DEVELOPMENT.md](DEVELOPMENT.md)**.

## Licencia

[GPL-3.0-or-later](../LICENSE) - Copyright (c) 2026 LostPing. Las versiones modificadas que se distribuyan deben publicarse con la misma licencia, incluido su código fuente.
