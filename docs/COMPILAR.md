# Compilación y verificación

[Inicio](../README.md) · [Guía de uso](GUIA.md)

## Compilar en Windows

Se necesita Python 3.9 o posterior y .NET Framework 4.8 con el compilador C# de 64 bits en `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`. Desde la raíz del repositorio, ejecutá lo siguiente en PowerShell.

```powershell
python -B build.py
```

La salida es `build\UMK3-FC2-v14.1-Sin-ROM.exe`. El compilador puede generar una huella diferente en cada ejecución. La referencia para comprobar el **resultado** del parche es el SHA-256 de FBNeo corregido.

| Archivo | SHA-256 |
| --- | --- |
| FBNeo original compatible | `95cf89875dd4eafd591369d73683c5a5d58d7c4ae33127b627d3bf92cbb928d7` |
| FBNeo con corrección v11 | `677a33b38836aef29c7b1be90589f9a7a1349d68b00857a14447f4f84c430525` |
| Datos del parche v11 | `efa9536ad35a148a34af511b1ae0d841486cf1db923530946513bc51da4f43f7` |

## Qué se incluye

- [Aplicador](../src/Aplicador.cs), [control de ROM](../src/UserRom.cs) y [aplicación del parche](../src/ScopedPatch.cs).
- [Acceso verificado](../src/VerifiedAccess.cs), [monitor](../src/PatchMonitor.cs) y [diagnóstico](../src/Diagnostics.cs).
- [Descarga](../src/Descarga.cs) e [instalación opcional](../src/Instalacion.cs) del cliente de referencia.
- `src/scoped_delta.bin` contiene los 1.918 bytes de cambios binarios de v11. Se conserva el delta original. El proyecto permite compilar el aplicador, no regenerar el delta desde las fuentes de FBNeo. No incluye el emulador, el cliente ni el juego.

## Repetir la prueba aislada

Usá la carpeta de tu instalación compatible con el FBNeo original o su respaldo verificado y tu propia copia de Genesis USA. Podés pasar como tercer argumento un ZIP compatible de una instalación anterior.

```powershell
python -B tests/verify.py "D:\Fightcade" "D:\Juegos\UMK3-USA.bin"
```

[La prueba](../tests/verify.py) copia los archivos necesarios en una carpeta temporal y ejecuta el aplicador sobre esa copia. No inicia el cliente ni usa cuentas. Verifica el rechazo de archivos incorrectos, la creación del ZIP y del respaldo, la huella de FBNeo, el código de diagnóstico, la reaplicación, la restauración, la protección de GenZero y el bloqueo de versiones desconocidas.

En la publicación 14.1 también se probó la conservación del ZIP de la edición 14. Las pruebas no cubren una partida real por Internet, una sesión ranked, la descarga del cliente ni todas las actualizaciones futuras.
