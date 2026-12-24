# UMK3 Genesis · Fightcade 2 desync fix

[Download for Windows](https://github.com/paoloreist/UMK3-FC2-Desync-Fix/releases/latest) · [Español](GUIA.md)

> [!IMPORTANT]
> Supply your own **unmodified Ultimate Mortal Kombat 3 (USA) Genesis ROM**, a 4 MiB `.bin` file (4,194,304 bytes). Do not use Modern, a patched game or another region. Leave an already verified `umk3u.zip` untouched. The patch download contains no ROM.

This is a community patch for the standalone Windows installation of Fightcade 2. The reference client is 2.1.45. The user interface is in Spanish. Both players need the same correction code, **`UMK3-S11-677A33B3`**.

1. Download `UMK3-FC2-v14.1-Sin-ROM.exe`. It is unsigned. Compare its SHA-256 against the release checksums. Close FBNeo.
2. Select **Examinar** (Browse), choose the folder containing `Fightcade2.exe`, then click **Comprobar** (Check).
3. Select **Aplicar parche** (Apply patch). When prompted, choose your original US Genesis BIN. The tool creates the local ZIP if missing. If another ZIP conflicts, keep it safe in a separate folder before retrying. It is never overwritten.
4. Compare the patch code with your opponent. Click **Abrir verificado** to start the verified client. If you already have v11 and your ZIP is verified, you can skip reinstallation.
5. Check again after each Fightcade update. Reapply only if the original files are recognized. The monitor detects changes on disk and never patches a running game automatically.

**Restaurar original** restores the verified FBNeo backup without changing your ROM. Unknown client versions and GenZero installations are blocked. [Report problems](https://github.com/paoloreist/UMK3-FC2-Desync-Fix/issues) without uploading game files or account details.

Installer 14.1 produces the same patched FBNeo binary as version 14. Local verification covers patching, reapplying and restoring. An Internet match between two PCs remains unverified for this release.
