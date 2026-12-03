# Data sets

A data set is a list of Amiga OS or rom files that belong together. Roms are Kickstart, accelerator and graphics card roms. The Data view scans the user's directories and shows which data sets are found. Data sets replace `data/amiga-os-entries.csv` and `data/kickstart-entries.csv` in the PowerShell version.

The code is in `src/HstWbInstaller.Core/DataSets`.

## Json format

Each data set is a `.json` file:

```json
{
  "id": "amiga-os-3.1",
  "title": "Amiga OS 3.1",
  "type": "amigaos",
  "description": "Amiga OS 3.1 floppy disks.",
  "files": [
    {
      "id": "amiga-os-3.1-install",
      "name": "Amiga OS 3.1 Install Disk",
      "filenames": ["amiga-os-310-install.adf"],
      "md5": ["d6aa4537586bf3f2687f30f8d3099c99", "c5be06daf40d4c3ace4eac874d9b48b1"],
      "required": true
    }
  ]
}
```

| Property | Description |
|----------|-------------|
| `id` | Unique id. Upper and lower case are the same. |
| `title` | Title shown to the user. Sets are sorted by it. |
| `type` | `amigaos` or `rom`. Sets are grouped by it. |
| `description` | Optional description. |
| `files[].id` | Id of the file, unique in the data set. Upper and lower case are the same. |
| `files[].name` | Optional name shown to the user. The first filename is shown without it. |
| `files[].version` | Optional version of a rom, for example `3.1`. |
| `files[].models` | Optional list of the Amiga models a Kickstart rom is for, for example `["A500", "A600", "A2000"]`. |
| `files[].boards` | Optional list of the accelerators or graphics cards a rom is for, for example `["picasso4"]`. |
| `files[].filenames` | One or more filenames the file is known by. |
| `files[].md5` | Optional MD5 checksums, one for each known version of the file. For encrypted Kickstart roms it's the checksum of the decrypted rom or of the encrypted file. |
| `files[].required` | `true`, if the set isn't valid without the file. |

### Rom models and boards

`models` and `boards` tell what hardware a rom is for. The Configuration view uses them to show the roms that fit, see [configurations.md](configurations.md#roms). They don't affect the scan and match.

- All Kickstart roms in the data sets that come with the application have `version` and `models`. They are set on the files, as a data set can have roms for several models. The rom key has neither.
- Accelerator and graphics card roms have `boards`. The names are the same as `accelerator.board` and `graphicsCard.type` in [configurations](configurations.md#json-format).
- CyberStorm MK III, CyberStorm PPC and Blizzard PPC roms are flash memory with data of the board itself, so they are different on each board. They have no checksums and only match by filename.
- Each version of a rom is its own file in the data set. Only one found file is used for each, so versions that share a file would hide each other.
- The checksums of the other accelerator roms are from files with the same SHA-1 as in `rommgr.cpp` in WinUAE.

A file in a data set with Kickstart roms:

```json
{
  "id": "kickstart-3.1.4-46.143-a500-a600-a2000",
  "name": "Kickstart 3.1.4 (46.143) (A500, A600, A2000) Rom",
  "version": "3.1.4",
  "models": ["A500", "A600", "A2000"],
  "filenames": ["kick.a500.46.143"],
  "required": false
}
```

Differences from `data/kickstart-entries.csv`:

- The csv file only has one model for each rom. `models` has all the models the rom is for, also when its name and id only have one. For example, the 3.1 (40.063) rom is for A500, A600 and A2000, and the 1.2 and 1.3 roms are for A500, A1000 and A2000.
- Kickstart 3.2.1 roms have version `3.2.1`. They have `3.2` in the csv file.

The CDTV rom in Kickstart 3.2 is an extended rom. It can't start an Amiga by itself.

### File ids

The install process will use the file ids to find the files it needs, so it doesn't depend on names and filenames. Don't change the id of a file in the data sets that come with the application.

- The same file has the same id in every data set. For example, `kickstart-3.1-40.068-a1200` is in the original Kickstart set and both Cloanto Amiga Forever sets.
- Amiga OS ids are `amiga-os-<version>-<disk>`, for example `amiga-os-3.2-modules-a1200`.
- Kickstart ids are `kickstart-<version>-<revision>-<models>`, for example `kickstart-3.1.4-46.143-a500-a600-a2000`. The rom key is `kickstart-rom-key`.
- Accelerator ids start with `accelerator-` and graphics card ids with `graphics-card-`.
- A user's data set that replaces one from the application must use the same file ids to work with the install process.

## Directories

| Directory | Description |
|-----------|-------------|
| `data-sets` next to the application | Data sets that come with the application. The source is `src/HstWbInstaller.Core/data-sets`, which is copied to the output of the GUI and TUI. |
| `HstWB Installer/data-sets` in the local application data directory | The user's own data sets. A data set here replaces one with the same id from the application. |

The local application data directory is `%LOCALAPPDATA%` on Windows, `~/.local/share` on Linux and `~/Library/Application Support` on macOS. `AppPaths` has the paths.

`DataSetLoader` loads the files. A file that isn't valid is reported as an error, and the other files are still loaded.

## Scan

`DataScanner` finds all files in the data directories and their subdirectories, and calculates their MD5 checksums.

- A file is scanned once, also when directories overlap.
- Links to directories are not followed, as they can loop.
- A directory that is missing or a file that can't be read is reported as an error, and the scan continues. Subdirectories without access are skipped. A subdirectory that can't be read for other reasons, for example on a damaged disc, is reported, and the other directories are still scanned.
- Files larger than 1 GB can only match by filename.
- Kickstart roms from Cloanto Amiga Forever are encrypted and start with `AMIROMTYPE1`. They are decrypted with `rom.key` from the same directory, and have two checksums: of the decrypted rom and of the encrypted file. Without the key they have no checksums and can only match by filename, as they can't be used. See `KickstartRom`.
- Checksums are kept in memory by path, size and modified time, so only new and changed files are read in the next scan.

### Iso files

The files inside `.iso` files are also scanned, without mounting or unpacking them. `IsoImage` reads them with the `LTRData.DiscUtils.Iso9660` package, a maintained fork of DiscUtils.

- The iso file itself is also scanned, as Amiga OS 3.9 is matched by the checksum of the iso file.
- `ScannedFile.ImagePath` is the path of the iso file, and `Path` is the path inside it with `/` on all operating systems. Show `DisplayPath` to the user. A file with an `ImagePath` can't be opened by its path.
- Encrypted Kickstart roms need `rom.key` in the same directory inside the iso file.
- Files that can't be read in an iso file are reported as one error, as there can be many in a damaged one. Such an iso file is read again in the next scan. Other iso files are only read again when they have changed.
- A damaged iso file can make DiscUtils throw any type of exception, so all of them are caught.
- Only ISO 9660 is supported, with Joliet or Rock Ridge for long filenames. UDF, bin/cue and iso files inside iso files are not.

## Match

`DataSetMatcher` finds the best match for each file in a data set:

| Match | When |
|-------|------|
| `Checksum` | A file has one of the MD5 checksums, whatever its name is. Also when the filename matches and the set has no checksums for the file. For an encrypted rom, either of its checksums can match. |
| `Filename` | A file has one of the filenames, but its checksum doesn't match or isn't known. |
| `Missing` | Neither matches. |

When several files match, one outside iso files is preferred, and then one with a matching filename.

The status of the data set comes from its files:

| Status | When | Shown as |
|--------|------|----------|
| `Valid` | All files that are found match by checksum. | Green check |
| `ValidWithWarning` | One or more files only match by filename. | Yellow triangle, `!` in the TUI |
| `Invalid` | A required file is missing, or none of the files are found. | Red error |

The Cloanto Amiga Forever sets have checksums of the encrypted files, which tell the versions of Amiga Forever apart. The decrypted roms are the same as the original ones, so encrypted roms also match the "Kickstart Original" set.

Missing files that aren't required are ignored. A set without required files is valid when at least one file is found.

The PowerShell version also matches adf files by volume name. Data sets don't.

## Settings

`DataLibrary` puts it together for the GUI and TUI: the data directories, the data sets and the scan. It reads the data sets again in each scan. `Matches` has the result of the last scan that completed, and `Scanned` is raised when it changes.

The data directories are saved in `settings.json` in `HstWB Installer` in the local application data directory:

```json
{
  "dataDirectories": ["C:\\Amiga\\Adf", "C:\\Amiga\\Rom"]
}
```

The Run view has its settings in the same file, see [emulators.md](emulators.md#run). `SettingsStore` loads and saves it. A file that isn't valid is reported, and kept as `settings.json.bak` the next time the settings are saved. The ini files from the PowerShell version are not read.
