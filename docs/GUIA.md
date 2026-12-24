# Cómo aplicar el parche de UMK3 para Fightcade 2

[Inicio](../README.md) · [Descargas](https://github.com/paoloreist/UMK3-FC2-Desync-Fix/releases/latest) · [English](ENGLISH.md)

> [!IMPORTANT]
> **Usá tu ROM original de Ultimate Mortal Kombat 3 (USA) para Sega Genesis / Mega Drive.** Tiene que ser un `.bin` de 4 MiB (4.194.304 bytes), sin modificar. No uses Modern, otra región ni una ROM parcheada. La descarga no incluye el juego.
>
> **Si ya tenés un `umk3u.zip` verificado, dejalo como está.** No lo descomprimas, renombres ni reemplaces. Ambos jugadores deben comprobar el código **`UMK3-S11-677A33B3`** antes de jugar.

## 1. Prepará la instalación

Descargá `UMK3-FC2-v14.1-Sin-ROM.exe`. La edición para Windows no tiene firma digital. Podés comparar la huella con `SHA256SUMS.txt` de la misma publicación con este comando de PowerShell desde la carpeta de descarga.

```powershell
Get-FileHash .\UMK3-FC2-v14.1-Sin-ROM.exe -Algorithm SHA256
```

Cerrá el emulador FBNeo de esa instalación. Abrí el aplicador y elegí **Examinar** para indicar la carpeta que contiene `Fightcade2.exe`. También podés usar **Buscar automáticamente**. Si hay varias copias, verificá la ruta antes de continuar. La instalación integrada de GenZero está protegida.

![Ventana del aplicador](Aplicador.png)

## 2. Comprobá la carpeta

Pulsá **Comprobar**. El aplicador reconoce los archivos de la referencia 2.1.45 y las correcciones anteriores compatibles. Si indica que el emulador o el lanzador son desconocidos, frená ahí. No fuerces una actualización ni cambies archivos del emulador a mano.

| Lo que aparece | Qué hacer |
| --- | --- |
| Código `UMK3-S11-677A33B3` y ROM verificada | Usá **Abrir verificado**. No hace falta volver a aplicar. |
| Instalación compatible | Pulsá **Aplicar parche** y confirmá la carpeta. |
| Falta `umk3u.zip` | Al aplicar, elegí tu `.bin` original USA. El aplicador crea el ZIP localmente. |
| ZIP incompatible o ilegible | Comprobá que esté cerrado. Si corresponde a otra ROM, guardalo completo en otra carpeta antes de reintentar. |
| ROM incorrecta | Verificá la región y el contenido. Cambiar la extensión o el nombre no convierte el juego. |

El ZIP se guarda en `emulator\fbneo\roms\megadrive\umk3u.zip`. Se comprueba el contenido de la imagen del juego. La huella SHA-256 del **BIN descomprimido** es `75dd7e0c182a759a7e5beabbca7581ff11336c416fa4711804cf6f148fbc45c0`. La huella del ZIP puede variar según la compresión.

## 3. Compará el código con tu rival

Usá **Copiar código**. Los dos tienen que ver `UMK3-S11-677A33B3` y tener la ROM verificada. El aplicador comprueba tu instalación local. La comparación con el rival es manual.

Con **Crear acceso…** podés abrir esta copia con verificación previa. Si el monitor avisa durante una partida, comprobá el estado al terminar. El aviso describe los archivos en disco. No interrumpe la partida ni reinstala automáticamente el parche.

## 4. Después de actualizar Fightcade

Volvé a pulsar **Comprobar**. Si el parche se perdió y el nuevo archivo es compatible, cerrá FBNeo y reaplicá. Si el archivo es desconocido, usá **Guardar diagnóstico…**, revisá el informe y [abrí un issue](https://github.com/paoloreist/UMK3-FC2-Desync-Fix/issues). No adjuntes ROM, datos de cuenta ni mensajes privados.

Para deshacer el cambio, cerrá FBNeo y pulsá **Restaurar original**. Se necesita el respaldo verificado que se creó al aplicar. El juego y sus ajustes se conservan.
