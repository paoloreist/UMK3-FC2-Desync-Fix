# UMK3 · Fightcade 2 Desync Fix

**Sega Genesis / Mega Drive · Windows · Aplicador 14.1 · Corrección v11**  
[English guide](docs/ENGLISH.md) · [Guía de instalación](docs/GUIA.md) · [Código fuente](src/) · [Compilación y pruebas](docs/COMPILAR.md)

Parche de la comunidad para los problemas de desincronización de **Ultimate Mortal Kombat 3** en Fightcade 2. Se aplica al emulador FBNeo de una instalación independiente de Fightcade. La corrección de CPU, audio y ventanas se limita a UMK3.

> [!IMPORTANT]
> **Usá tu ROM original de Ultimate Mortal Kombat 3 (USA) para Sega Genesis / Mega Drive.** Tiene que ser un `.bin` de 4 MiB (4.194.304 bytes), sin modificar. No uses Modern, otra región ni una ROM parcheada. La descarga no incluye el juego.
>
> **Si ya tenés un `umk3u.zip` verificado, dejalo como está.** No lo descomprimas, renombres ni reemplaces. Ambos jugadores deben comprobar el código **`UMK3-S11-677A33B3`** antes de jugar.

### [Descargar el aplicador para Windows](https://github.com/paoloreist/UMK3-FC2-Desync-Fix/releases/latest/download/UMK3-FC2-v14.1-Sin-ROM.exe)

[Notas de la versión y sumas SHA-256](https://github.com/paoloreist/UMK3-FC2-Desync-Fix/releases/latest) · [Reportar un problema](https://github.com/paoloreist/UMK3-FC2-Desync-Fix/issues)

## Antes de jugar

1. Cerrá FBNeo y ejecutá el aplicador. Elegí **Examinar** y seleccioná la carpeta que contiene `Fightcade2.exe`.
2. Pulsá **Comprobar**. Si la instalación es compatible, elegí **Aplicar parche**. Si falta el ZIP, seleccioná tu `.bin` original cuando te lo pida.
3. Compará el código con tu rival y usá **Abrir verificado**. Después de cada actualización de Fightcade, repetí la comprobación.

Si ya tenés la corrección v11 activa y la ROM verificada, podés seguir jugando. El cambio de la edición 14 a la 14.1 está en cómo se aporta el juego. El emulador corregido es idéntico.

<details>
<summary>Ver la ventana del aplicador</summary>

![Aplicador de UMK3 con la búsqueda de Fightcade, la comprobación y el aviso de ROM USA](docs/Aplicador.png)
</details>

## Compatibilidad

| Componente | Referencia |
| --- | --- |
| Fightcade | 2.1.45 para Windows, con verificación de archivos por SHA-256 |
| Juego | UMK3 de Genesis USA, identificador `md_umk3u` |
| Corrección | `UMK3-S11-677A33B3` |
| Restauración | **Restaurar original** recupera FBNeo desde el respaldo verificado y conserva la ROM |

El aplicador bloquea versiones desconocidas y protege las instalaciones de GenZero. Una actualización puede reemplazar FBNeo. El monitor avisa si cambian archivos y espera tu confirmación para reparar. Las pruebas de esta edición fueron locales. Todavía falta una partida entre dos PC por Internet.

Proyecto independiente de **paoloreist**. El [reporte original en Fightcade](https://github.com/fightcadeorg/fightcade-motd/issues/113) documenta el origen del parche. Para el juego nativo de Windows, consultá el [repositorio separado de UMK3 Sega](https://github.com/paoloreist/UMK3-Sega).
