---
name: amiga-installer-reference
description: Reference for the Amiga file formats, detection rules and emulator config that HstWB Installer uses. Covers adf volume names, Amiga OS and Kickstart CSV entries, best matching sets, Cloanto encrypted roms and rom.key, image templates (hstwb-image.json), packages (hstwb-package.json), user packages (_installdir), assigns, Prefs files for the Amiga install scripts, and WinUAE/FS-UAE config templates. Use when implementing or reviewing any of these in src, or when porting detection, packages, images or emulator code from the PowerShell version.
---

# Amiga installer reference

How the PowerShell version of HstWB Installer does things today, described so it can be ported to `src`. Source of truth is the code named in each section. Check it if a detail matters.

Never commit real Amiga OS or Kickstart files, or hashes copied from them into test fixtures. They are licensed.

## Amiga OS and Kickstart entries

Files: `data/amiga-os-entries.csv`, `data/kickstart-entries.csv`. `;` separated, with a header row. Boolean columns are the strings `True`/`False`. Kickstart `Encrypted` is `Yes`/`No`.

`amiga-os-entries.csv` columns:

| Column | Meaning |
|--------|---------|
| `Name` | File name shown to the user. The same name can appear several times with different hashes (different dumps of the same disk). |
| `Required` | File must be found for the set to be complete. |
| `Set` | Set the entry belongs to, for example `Amiga OS 3.2` or a Cloanto Amiga Forever version. |
| `AmigaOsVersion` | `3.9`, `3.2`, `3.1.4` or `3.1`. |
| `KickstartVersionRequired` | Kickstart version the Amiga OS needs. |
| `Model` | Model specific modules, for example `A1200`. Empty if not model specific. |
| `Md5Hash` | Lower case hex MD5 of the file. |
| `VolumeName` | Adf volume name, for matching adfs whose MD5 differs. |
| `Filename` | File name the Amiga install scripts expect, for example `amiga-os-310-workbench.adf` or `amigaos3.9.iso`. |
| `CopyFile` | Copy the file to the install directory. |
| `InstallAmigaOsPrefs` | Prefs file name used by the Amiga install scripts. |
| `Comment` | Free text. |

`kickstart-entries.csv` columns: `Name`, `Required`, `Set`, `Model`, `KickstartVersion`, `AmigaOsVersionsSupported` (comma separated), `RunSupported` (rom can boot the emulator for install), `Md5Hash` (of the encrypted file in the Cloanto sets), `Encrypted`, `Filename`, `CopyFile`, `PrefsFile`, `Comment`.

## Detecting Amiga OS files

Code: `FindAmigaOsFiles` and the functions it calls in `modules/data.psm1`. Each match gets a `MatchType` and a `MatchRank`. A lower rank is better.

1. **MD5, rank 1.** Hash every file in the Amiga OS dir, recursive. Match on `Md5Hash`.
2. **Adf volume name, rank 2.** Only for entries with a `VolumeName` and no file yet. Only `*.adf` files in the top directory:
   - The file must be exactly 901120 bytes (a DD floppy).
   - The first 3 bytes must be `DOS`. Byte 3 is the filesystem flag.
   - The volume name is a BCPL string at offset `0x6E1B0`: one length byte, then that many ISO-8859-1 characters.
3. **File name, rank 3.** `FindMatchingAmigaOsEntriesByFileName` matches `Filename`. It exists but `FindAmigaOsFiles` doesn't call it.

When copying, each `Name` uses the entry with `CopyFile` set, a file found and the lowest `MatchRank`.

## Detecting Kickstart roms

Code: `FindMatchingKickstartFileHashes` in `modules/data.psm1`. Scans only the top directory of the Kickstart dir.

- A rom is **encrypted** if it starts with the 11 ASCII bytes `AMIROMTYPE1` (Cloanto Amiga Forever).
- The key is `rom.key` in the same directory.
- To decrypt: drop the 11 header bytes, then XOR each byte with the key, repeating the key: `rom[i] ^= key[i % key.Length]`.
- PowerShell takes the MD5 of the decrypted bytes, but `Md5Hash` of both Cloanto Amiga Forever sets in the CSV is of the encrypted files, so they never match by MD5. The rewrite matches both checksums, see `docs/data-sets.md`.
- Encrypted roms are skipped if `rom.key` is missing.
- When installing an encrypted rom, `rom.key` must be copied too.

## Choosing the best matching set

- **Amiga OS** (`FindBestMatchingAmigaOsSet`, `ValidateSet`): group entries by `Set`. Inside a set keep one entry per `Name` (case insensitive), preferring one with a file. A set is complete when every `Required` name has a file. Pick the first complete set in CSV order.
- **Kickstart** (`FindBestMatchingKickstartSet`): pick the set with the most entries that have a file. The code sorts by a `Priority` column that the CSV doesn't have, so in practice it's the first set in CSV order among those with the highest count.

## Image templates

Directory: `images/`. Code: `ReadImages` in `modules/config.psm1`.

Each image is a zip with `hstwb-image.json` and the image data (for example `2gb.zip` with the hdf inside). Zips without `hstwb-image.json` are ignored. File names describe the layout, for example `4gb_hdf_rdb_dh0-1.0gb-pds3_dh1-2.6gb-pds3.zip`: 4 GB hdf with an RDB, DH0 1.0 GB PFS3, DH1 2.6 GB PFS3. `dos7` means FFS with `DOS\7`.

```json
{
  "name": "2GB: HDF RDB, DH0 (100MB DOS\\07), DH1 (1.7GB DOS\\07)",
  "harddrives": [
    {
      "type": "hdf", "readOnly": "rw", "device": "DH0", "volume": "",
      "path": "2gb.hdf", "size": 1900000000,
      "sectors": 0, "surfaces": 0, "reserved": 0, "blockSize": 512, "bootPriority": 0,
      "partitions": [
        { "device": "DH0", "volume": "Workbench" },
        { "device": "DH1", "volume": "Work" }
      ]
    }
  ]
}
```

`sectors`, `surfaces` and `reserved` of 0 mean the emulator reads the geometry from the RDB.

## Packages

Directory: `packages/`. Code: `ReadPackages` in `modules/config.psm1`, `SortPackageNames` and `GetDependencyPackageNames` in `modules/data.psm1`. Download list: `data/hstwb-packages.json`.

A package is a zip with `hstwb-package.json` at the root, an AmigaDOS `Install` script, the content (often an inner zip) and README files. A package zip without `hstwb-package.json` is an error.

```json
{
  "contentIds": ["hstwb", "amigaos"],
  "name": "HstWB",
  "version": "1.2.2",
  "priority": 1,
  "assigns": [{ "name": "SYSTEMDIR" }],
  "dependencies": [{ "name": "BetterWB" }],
  "amigaOsVersions": ["3.1", "3.1.4", "3.2"]
}
```

- Packages are keyed by lower case name. If two zips have the same name, keep the newest version.
- `amigaOsVersions` filters the packages shown for the selected Amiga OS. Missing or empty means all versions. A package that lists none of the supported versions is an error.
- `assigns` are Amiga assigns the user can set for the package (where it installs). They are stored per package in the assigns ini and on the Amiga in `SYSTEMDIR:Prefs/HstWB-Installer/Packages/Assigns.ini`.
- Install order: sort by `priority` (missing means 9999), then by name, then topological sort so dependencies install first. Selecting a package also selects its dependencies, recursively.
- Installed package versions are written to `SYSTEMDIR:Prefs/HstWB-Installer/Packages/Packages.ini` on the Amiga.

## User packages

Directory: `user-packages/` by default, or the user's own directory. Code: `DetectUserPackages` in `modules/config.psm1`. See `user-packages/readme.txt`.

- Each subdirectory is one user package. Its name is the directory name.
- It must have an `_installdir` file with the Amiga path to install to, for example `SYS:`. Directories without it are ignored.
- By default all files are copied to that path.
- An optional `_install` AmigaDOS script replaces the default copy. It can use the `USERPACKAGEDIR:` assign (root of the user package) and the `$INSTALLDIR` variable (the path from `_installdir`).

## Assigns

Code: `DefaultAssigns`, `ValidateAssigns` in `modules/config.psm1`.

Global defaults: `SystemDir = DH0:` and `HstWBInstallerDir = DH1:HstWBInstaller`. Package assigns are stored in sections named after the package.

## Settings files

`setup.ps1` and `run.ps1` read and write ini files in `%LOCALAPPDATA%\HstWB Installer`:

- `hstwb-installer-settings.ini`. Sections: `Image` (`ImageDir`), `AmigaOs` (`InstallAmigaOs`, `AmigaOsDir`, `AmigaOsSet`), `Kickstart` (`InstallKickstart`, `KickstartDir`, `KickstartSet`), `Packages` (`InstallPackage1..n`, `PackageFiltering`), `UserPackages` (`UserPackagesDir`, `InstallUserPackage1..n`), `Emulator` (`EmulatorFile`), `Installer` (`Mode`: `Install`, `BuildSelfInstall`, `BuildPackageInstallation`, `BuildUserPackageInstallation`, `Test`).
- `hstwb-installer-assigns.ini`. Section `Global` plus one section per package.

`UpgradeSettings` renames old keys. See the `port-powershell-feature` skill.

If `%AMIGAFOREVERDATA%` is set, defaults are `Shared\adf` for Amiga OS and `Shared\rom` for Kickstart in that directory.

## How an install runs

Code: `RunInstall` in `run.ps1`. `RunBuildSelfInstall` works the same way but puts the installer on the image so it runs on first boot.

1. Build a temp `install` directory from `amiga/install`, `amiga/largeharddisk`, `amiga/shared`, `amiga/amiga-os-*`, `amiga/kickstart`, `amiga/generic`, `amiga/packages` and `amiga/userpackages`.
2. Write **Prefs files** into `install/Prefs`. These are small or empty files whose names tell the Amiga scripts what to do, for example `Install-Amiga-OS` containing `Amiga-OS-310-ADF`, `Amiga-OS-32-ADF`, `Amiga-OS-314-ADF` or `Amiga-OS-390`, plus model specific files like `Amiga-OS-32-A1200-ADF`, and the Kickstart `PrefsFile` names from the CSV. Look at `RunInstall` for the full list before writing them.
3. Copy the selected set's files to `install/Temp/Amiga-OS` and `install/Temp/Kickstart`, renamed to `Filename`.
4. Extract the selected packages to a temp `packages` directory and generate the AmigaDOS install and menu scripts (`Build*ScriptLines`).
5. Write the emulator config from the templates and start the emulator. Back up an existing `hstwb-installer.log` in the image directory as `hstwb-installer_<n>.log` first.

The Amiga side runs AmigaDOS scripts with 68000 binaries (`amiga/`) so it works on as many Amiga models as possible.

## Emulator config

Templates: `winuae/*.uae` and `fs-uae/*.fs-uae`. Placeholders look like `[$Name]` and are replaced with plain string replacement (`Build*ConfigText` in `run.ps1`).

- `hstwb-installer_a500` / `_a1200` (and the Cyberstorm PPC A4000 ones for WinUAE): the machine config. `[$KickstartRomFile]` is the rom used to boot, which must be a Kickstart entry with `RunSupported`.
- `harddrives_boot`, `harddrives_noboot`: mount the install, packages and user packages host directories as Amiga volumes.
- `harddrives_selfinstall`: mounts the Amiga OS, Kickstart and user packages directories for a self install.
- `harddrives_run` (WinUAE): runs the image without install directories.

Mounted volumes:

| Volume | Host directory | Access | Boot priority |
|--------|----------------|--------|---------------|
| `INSTALLDIR:` | temp install dir | rw | 6 (boots first) |
| `PACKAGESDIR:` | temp packages dir | rw | -128 |
| `USERPACKAGESDIR:` | user packages dir | ro | -128 |

WinUAE writes each drive twice, as `filesystem2=` and `uaehf<n>=`, with the index after the image's own drives. It also adds a `cd0` IDE drive for Amiga OS 3.9. FS-UAE uses `hard_drive_<n>`, `hard_drive_<n>_label`, `_priority` and `_read_only`, with `/` in paths.

Emulator detection (`FindEmulators` in `modules/config.psm1`) only checks fixed Windows paths: WinUAE in Program Files (also under Cloanto Amiga Forever) and FS-UAE in `%LOCALAPPDATA%\fs-uae`. The rewrite needs per-OS detection.
