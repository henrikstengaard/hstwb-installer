# Disks

The Install page can create a disk image, partition it and format it, so users don't need a ready-made image. The user picks a type, a size and a file system. Everything else is automatic.

The code is in `src/HstWbInstaller.Core/Disks`. `Installer` in `src/HstWbInstaller.Core/Installation` uses it, see [install-scripts.md](install-scripts.md#install).

## Types

| Type | Partitions |
|------|------------|
| RDB | A Rigid Disk Block with the Amiga partitions on the whole disk. For emulators, and for Amigas with an IDE or SCSI disk or a CF card. |
| PiStorm MBR | A Master Boot Record with two partitions. The first is FAT32, 2 GB, named `BOOT`, which a PiStorm with Emu68 boots from. The second is a PiStorm RDB partition (type `0x76`) with the rest of the disk and the Amiga partitions. |
| PiStorm GPT | The same as PiStorm MBR, but with a GUID Partition Table. The PiStorm RDB partition has the type `3F82EEBC-87C9-4097-8165-89D6540557C0`. |

The partitions in the MBR and GPT start at sector 2048 (1 MB). The last 100 sectors aren't used. Hst Imager keeps them free, and GPT has its backup there.

## Amiga partitions

| Device | Volume | Size |
|--------|--------|------|
| `DH0` | `Workbench` | 1 GB, bootable. |
| `DH1` | `Work` | The rest. |
| `DH2`, `DH3` … | `Work2`, `Work3` … | When `Work` would be larger than a partition can be with the file system. |

`FileSystemHelper.CalculateRdbPartitionSizes` in Hst Imager splits the rest, so the last partition isn't very small. The last partition gets what is left after the others are rounded to whole cylinders. There can be at most 32 partitions.

## File systems

| File system | DOS type | Largest partition | From |
|-------------|----------|-------------------|------|
| PFS3 | `PDS3` | About 101 GB, the maximum of PFS3 minus 10 cylinders. | pfs3aio in `pfs3aio.lha` on Aminet. It's downloaded the first time, and kept in `file-systems` in the [user directory](data-sets.md#settings). |
| FFS | `DOS3` | 2 GB | `L:FastFileSystem` on the Install disk of Amiga OS 3.1 in the data set `amiga-os-3.1`. An adf file in an iso file is copied to a temporary file first. |

`AmigaFileSystemHelper.FindFileSystemInMedia` in Hst Imager finds the file system in the lha or adf file. It's copied to a temporary directory, and added to the Rigid Disk Block from there.

FFS from Amiga OS 3.1 can't read what is after the first 4 GB of a disk on many Amigas, as it doesn't use TD64 or NSD. A warning tells the user to use PFS3 for larger disks.

## Sizes

The size is in whole GB.

| Type | Smallest | Largest |
|------|----------|---------|
| RDB | 2 GB | 2048 GB, 63 GB with FFS. |
| PiStorm | 4 GB | 130 GB, 65 GB with FFS. The PiStorm RDB partition can be at most 128 GB, the same as Hst Imager makes. |

With FFS the largest size is what fits in 32 partitions of 2 GB.

## Classes

| Class | Description |
|-------|-------------|
| `DiskFormat` | Type (`DiskLayout`), size and file system (`AmigaFileSystem`). |
| `DiskPartitioner` | Plans the Amiga partitions, and has what prevents a disk from being created and what the user should know. It doesn't change anything, so the pages show the partitions while the user changes the settings. |
| `DiskFormatter` | Creates the disk image, partitions it and formats it, on the thread it's called on. |
| `DiskFormatTexts` | The types and file systems to choose from, and texts for them, so the GUI and TUI show the same. |

`DiskFormatter.FormatAsync` runs these commands from Hst.Imager.Core with one `CommandHelper`:

1. Finds the file system. Nothing is changed if it isn't found.
2. `BlankCommand` creates the disk image, sparse where the file system supports it. An existing file is replaced. A `.vhd` file is a vhd. Other extensions are raw images.
3. PiStorm: `MbrInitCommand` or `GptInitCommand`, `MbrPartAddCommand` or `GptPartAddCommand` and `MbrPartFormatCommand` or `GptPartFormatCommand` for the FAT32 partition. Then `MbrPartAddCommand` or `GptPartAddCommand` for the PiStorm RDB partition.
4. `RdbInitCommand`, `RdbFsAddCommand`, and `RdbPartAddCommand` and `RdbPartFormatCommand` for each Amiga partition. The Rdb commands use the path `disk.img/mbr/2` or `disk.img/gpt/2` for the PiStorm RDB partition.

It reports one line for each step, and can be stopped between the steps. A new disk image is deleted, if it fails or is stopped. An existing one is then only partly formatted.

Hst Imager's `FormatCommand` does nearly the same, but its FAT32 partition is 1 GB, and it picks other sizes for `DH0`. So the commands are run one by one instead.

## Install page

`Installer` has:

- `GetDefaultFormat`: RDB with PFS3 and the size of the selected disk image, or 8 GB.
- `GetFormatProblems` and `GetFormatWarnings`: what `DiskPartitioner` has, and if the Install disk is missing or pfs3aio has to be downloaded.
- `CreateDiskAsync`: creates a disk image, adds it to the selected saved configuration and selects it. If the configuration is open on the Configuration page, the disk is also added there, and its other changes are kept without being saved.
- `FormatDiskAsync`: partitions and formats the selected disk image. Everything on it is deleted, and its size is changed to the selected size.

Both use the same lock as installing, so the emulator can't run meanwhile, and `StopAsync` stops them. The GUI and TUI ask before an existing disk is partitioned.

`InstallTargetReader` reads the Rigid Disk Block at the start of the disk, or else in the first PiStorm RDB partition. `InstallTarget.RdbPath` is then `mbr/2` or `gpt/2`, and `AmigaVolumes` opens the partitions inside it. A warning says that WinUAE and FS-UAE may not be able to start a PiStorm disk.

## What isn't supported

- Physical drives and SD cards. Write the disk image to one with Hst Imager.
- Other partitions, sizes or volume names, other file systems such as SFS or FFS from Amiga OS 3.1.4 and 3.2, and more than one PiStorm RDB partition.
- Sizes that aren't whole GB.

## Tests

`DiskPartitionerTests` check the partitions and sizes. `DiskFormatterTests` and `InstallerTests` create disks of 4 GB with a made-up file system, see `TestDisks.FileSystem`. The images are sparse, so the tests are fast. Never use real Amiga OS files in tests.
