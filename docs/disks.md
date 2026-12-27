# Disks

The Configuration page can create a disk image, partition it and format it, so users don't need a ready-made image. It can also partition and format an image that is already in the configuration. The user picks a type, a size and a file system. Everything else is automatic.

The code is in `src/HstWbInstaller.Core/Disks`. The Install page installs to the disk images, see [install-scripts.md](install-scripts.md#install).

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

A disk smaller than 2 GB only has `DH0` with the whole disk. A PiStorm disk is at least 4 GB, so it always has `Work`.

`FileSystemHelper.CalculateRdbPartitionSizes` in Hst Imager splits the rest, so the last partition isn't very small. The last partition gets what is left after the others are rounded to whole cylinders. There can be at most 32 partitions.

## File systems

The user picks the DOS type of the partitions. `AmigaFileSystem` has one value for each, and `DiskFormatTexts.GetTitle` shows it in upper case. The lists show `DiskFormatTexts.GetOption`: the DOS type and a short label of how it differs, for example "PDS3: PFS3, direct SCSI" or "DOS7: FFS, long filenames, dir cache".

| DOS type | File system | Largest partition | From |
|----------|-------------|-------------------|------|
| `PFS3` | PFS3 with TD64 or NSD commands. | About 101 GB, the maximum of PFS3 minus 10 cylinders. | pfs3aio in `pfs3aio.lha` on Aminet, or a selected file. |
| `PDS3` | PFS3 with direct SCSI commands. The default. | The same as `PFS3`. | The same as `PFS3`. |
| `SFS0` | Smart File System. | 128 GB minus 10 cylinders, the maximum of SFS with blocks of 512 bytes. | SmartFilesystem in `SFS.lha` on Aminet, or a selected file. |
| `DOS3` | FFS with international mode. | 2 GB | A selected file, or else `L:FastFileSystem` on the Install disk of Amiga OS 3.1 in the data set `amiga-os-3.1`. An adf file in an iso file is copied to a temporary file first. |
| `DOS4` | FFS with directory cache. | 2 GB | The same as `DOS3`. |
| `DOS5` | FFS with international mode and directory cache. | 2 GB | The same as `DOS3`. |
| `DOS6` | FFS with long file names. | 2 GB | A selected file with FastFileSystem from Amiga OS 3.1.4 or newer. |
| `DOS7` | FFS with long file names and directory cache. | 2 GB | The same as `DOS6`. |

PFS3, PDS3 and SFS0 are downloaded from Aminet by default (`DiskFormat.Download`). The file is downloaded the first time, and kept in `file-systems` in the [user directory](data-sets.md#settings). A warning tells the user before it's downloaded.

The user can select a file instead (`DiskFormat.FileSystemPath`): the file system itself, or an lha, adf or iso file with it. `AmigaFileSystemHelper.FindFileSystemInMedia` in Hst Imager finds the file system in it by name: `pfs3aio`, `SmartFilesystem` or `FastFileSystem`. It's copied to a temporary directory, and added to the Rigid Disk Block from there.

FFS partitions (`DOS3` to `DOS7`) are at most 2 GB, also with a file from Amiga OS 3.1.4 or 3.2. FFS from Amiga OS 3.1 can't read what is after the first 4 GB of a disk on many Amigas, as it doesn't use TD64 or NSD. A warning tells the user to use PFS3, PDS3 or SFS0 for larger disks.

FastFileSystem from Amiga OS 3.1 doesn't have long file names. So `DOS6` and `DOS7` need a selected file. `DiskFormatter` reads the version string of FastFileSystem, and fails if it's older than 46.13, the same as Hst Imager checks. A file without a version string is used as it is.

## Sizes

The size is in GB with decimals, for example 0.5. `DiskPartitioner.FromGigabytes` rounds it to whole MB. `DiskFormatTexts.ParseGigabytes` reads a size with a dot, or with the decimal separator of the user.

| Type | Smallest | Largest |
|------|----------|---------|
| RDB | 0.1 GB | 2048 GB, 63 GB with FFS. |
| PiStorm | 4 GB: 2 GB for the FAT32 partition and about 2 GB for the Amiga partitions. | 130 GB, 65 GB with FFS. The PiStorm RDB partition can be at most 128 GB, the same as Hst Imager makes. |

With FFS the largest size is what fits in 32 partitions of 2 GB.

## Classes

| Class | Description |
|-------|-------------|
| `DiskFormat` | Type (`DiskLayout`), size, file system (`AmigaFileSystem`), and if the file system is downloaded or which file it's copied from. |
| `DiskPartitioner` | Plans the Amiga partitions, and has what prevents a disk from being created and what the user should know. It doesn't change anything, so the pages show the partitions while the user changes the settings. |
| `DiskFormatter` | Creates the disk image, partitions it and formats it, on the thread it's called on. |
| `DiskFormatTexts` | The types and file systems to choose from, and texts for them, so the GUI and TUI show the same. |
| `DiskCreator` | Gets the file system, and creates or partitions a disk image on another thread. It has what prevents it and what the user should know, also about the file system. |
| `DiskOverviewReader` | Reads the partition tables of a disk image as a `DiskOverview`, so the pages can show how it's partitioned. |

`DiskFormatter.FormatAsync` runs these commands from Hst.Imager.Core with one `CommandHelper`:

1. Finds the file system. Nothing is changed if it isn't found.
2. `BlankCommand` creates the disk image, sparse where the file system supports it. An existing file is replaced. A `.vhd` file is a vhd. Other extensions are raw images.
3. PiStorm: `MbrInitCommand` or `GptInitCommand`, `MbrPartAddCommand` or `GptPartAddCommand` and `MbrPartFormatCommand` or `GptPartFormatCommand` for the FAT32 partition. Then `MbrPartAddCommand` or `GptPartAddCommand` for the PiStorm RDB partition.
4. `RdbInitCommand`, `RdbFsAddCommand`, and `RdbPartAddCommand` and `RdbPartFormatCommand` for each Amiga partition. The Rdb commands use the path `disk.img/mbr/2` or `disk.img/gpt/2` for the PiStorm RDB partition.

It reports one line for each step, and can be stopped between the steps. A new disk image is deleted, if it fails or is stopped. An existing one is then only partly formatted.

Hst Imager's `FormatCommand` does nearly the same, but its FAT32 partition is 1 GB, and it picks other sizes for `DH0`. So the commands are run one by one instead.

## Configuration page

`DiskCreator` has:

- `GetDefaultFormat`: RDB with PDS3 downloaded from Aminet, and the size of the disk image rounded to 0.1 GB, or 8 GB for a new one.
- `GetProblems` and `GetWarnings`: what `DiskPartitioner` has, and if the file system is missing or has to be downloaded.
- `CreateAsync`: creates a disk image. The page then adds it to the open configuration, as an unsaved change.
- `FormatAsync`: partitions and formats a disk image. Everything on it is deleted, and its size is changed to the selected size.

They can be stopped with a `CancellationToken`. The dialogs stay open when they are done, so the user can read the log. They set `ConfigurationRunner.IsInstalling`, so the emulator can't run and it can't install meanwhile. They fail if the emulator runs. The GUI and TUI ask before an existing disk is partitioned, and don't partition read only disks.

In the GUI, "Partition and format…" is in the settings dialog of the image. In the TUI, it's an action in the dialog of the disk. The other settings in them are only in the configuration, and don't change the image. See [configurations.md](configurations.md#json-format).

`InstallTargetReader` reads the Rigid Disk Block at the start of the disk, or else in the first PiStorm RDB partition. `InstallTarget.RdbPath` is then `mbr/2` or `gpt/2`, and `AmigaVolumes` opens the partitions inside it. The Install page warns that WinUAE and FS-UAE may not be able to start a PiStorm disk.

## Partition overview

The Configuration page shows how each disk image is partitioned, like Hst Imager does: a bar for each partition table, with a part for each partition, as wide as its share of the table.

`DiskOverviewReader.ReadAsync` reads the disk image with `DiskInfoReader` from Hst.Imager.Core, on another thread. It returns a `DiskOverview` with these partition tables, each a `DiskOverviewTable`:

1. The GUID Partition Table, or else the Master Boot Record. The protective MBR of a GPT isn't shown.
2. The Rigid Disk Block at the start of the disk.

The Rigid Disk Block in the first PiStorm RDB partition isn't one of them. It's in `DiskOverviewPart.Table` of that partition, and its parts are a share of the partition. The GUI and TUI show it below the partition with the same width, so it's clear that it's inside it.

Each `DiskOverviewPart` is the partition table itself, a partition or space that isn't used. A partition is named by the device name of the Amiga partition (`DH0`), or else by its file system (`FAT32`, `PiStorm RDB`) or partition type. A DOS type is shown as `PDS3` and not `PDS\3`. Space that isn't used and is less than 1 % of the table isn't shown, for example the first MB before the MBR partitions. `DiskFormatTexts.DescribePart` and `FormatPartSize` make the same texts for the GUI and TUI, for example "DH0, PDS3, 1 GB".

A disk image without partition tables has no tables, and a missing or damaged one throws an `IOException`. The overview is cached by the full path, and read again when the length or last write time of the file changes. So the pages can ask for it after each change. `Read` waits for it, for the TUI.

## What isn't supported

- Physical drives and SD cards. Write the disk image to one with Hst Imager.
- Other partitions, sizes or volume names, FFS partitions larger than 2 GB, and more than one PiStorm RDB partition.

## Tests

`DiskPartitionerTests` check the partitions and sizes. `DiskOverviewReaderTests` check the partition tables of RDB, PiStorm MBR and PiStorm GPT disks, and the cache. `DiskFormatterTests`, `DiskCreatorTests` and `InstallerTests` create disks of up to 5 GB with a made-up file system, see `TestDisks.FileSystem`. `DiskCreatorTests` put it in the download directory, so nothing is downloaded. The images are sparse, so the tests are fast. Never use real Amiga OS files in tests.
