# Configurations

A configuration describes an Amiga to run in an emulator or install to. It only has the most important settings, and it doesn't depend on the emulator. The user edits configurations in the Configuration view.

The code is in `src/HstWbInstaller.Core/Configurations`.

See [emulators.md](emulators.md) for how a configuration is converted to the configuration of an emulator.

## Classes

| Class | Description |
|-------|-------------|
| `AmigaConfiguration` | The settings. Immutable records with the same structure as the json. |
| `ConfigurationRules` | What hardware fits together: defaults of each model, valid options, corrections and warnings. |
| `ConfigurationChoices` | The settings with options to choose from, with the names shown to the user. Both UIs use them. |
| `ConfigurationRom` | The rom files of the Kickstart, accelerator and graphics card, and which found roms fit. Both UIs use it. |
| `RomOption` | A found rom to choose. Copies it, if it's inside an iso file. |
| `ConfigurationFileType` | Types of files to select, with their file extensions. |
| `ConfigurationStore` | Loads, saves, renames and deletes the files. |
| `ConfigurationEditor` | The open configuration and if it has unsaved changes. Both UIs use it. |

## Files

Each configuration is a `.json` file in `HstWB Installer/configurations` in the local application data directory. See [data-sets.md](data-sets.md#directories) for where that is.

- The name of the configuration is the filename, so it isn't in the json. Changing the name renames the file.
- A name must be a valid filename on all operating systems, so the files can be copied between them.
- Saving never overwrites another configuration. Names that only differ in upper and lower case are the same.
- A file that isn't valid is listed, and the error is shown when it's opened.

## Json format

```json
{
  "description": "Amiga 1200 with Blizzard 1260",
  "model": "a1200",
  "kickstartRom": "C:\\Amiga\\Rom\\kick.rom",
  "cpu": { "model": "68060", "fpu": "internal", "jit": true, "speed": "max" },
  "memory": { "chip": 2048, "slow": 0, "fast": 0, "zorro3": 0 },
  "accelerator": { "board": "blizzard1260", "memory": 65536, "rom": "C:\\Amiga\\Rom\\1260.rom" },
  "graphicsCard": { "type": "picasso4", "memory": 4096, "rom": "C:\\Amiga\\Rom\\picasso4.rom" },
  "floppies": [{ "type": "dd", "path": "C:\\Amiga\\Adf\\install.adf" }],
  "disks": [
    { "type": "image", "path": "C:\\Amiga\\workbench.hdf", "readOnly": false },
    { "type": "directory", "path": "C:\\Amiga\\Work", "readOnly": false, "deviceName": "WORK", "volumeName": "Work", "bootable": true, "bootPriority": 0 }
  ],
  "cdRoms": [{ "path": "C:\\Amiga\\AmigaOS3.9.iso" }]
}
```

All memory sizes are in KB. `model`, `cpu.model` and `memory.chip` are required. Don't change the names of the values, as the users' files have them.

| Property | Description |
|----------|-------------|
| `description` | Optional description. |
| `model` | `a500`, `a500plus`, `a600`, `a1000`, `a1200`, `a2000`, `a3000` or `a4000`. The chipset follows from it. |
| `kickstartRom` | Path of the Kickstart rom. |
| `cpu.model` | `68000`, `68010`, `68ec020`, `68020`, `68030`, `68040` or `68060`. |
| `cpu.fpu` | `none`, `68881`, `68882` or `internal`, which is the one inside a 68040 or 68060. |
| `cpu.jit` | `true` to translate Amiga code to code for the computer, which is much faster. |
| `cpu.speed` | `original` is about the speed of a real Amiga. `max` is as fast as possible. |
| `memory.chip`, `memory.slow` | Chip and slow memory. |
| `memory.fast`, `memory.zorro3` | Zorro II and Zorro III fast memory. |
| `accelerator.board` | `none`, `blizzard1230iv`, `blizzard1260`, `blizzard2060`, `blizzardppc`, `cyberstormmk3` or `cyberstormppc`. |
| `accelerator.memory`, `accelerator.rom` | Memory on the board, and the path of its rom. |
| `graphicsCard.type` | `none`, `uaegfxZorro2`, `uaegfxZorro3`, `picasso2`, `picasso2plus` or `picasso4`. |
| `graphicsCard.memory`, `graphicsCard.rom` | Memory on the card, and the path of its rom. Only a Picasso IV has a rom. |
| `floppies[].type` | `none`, `dd` or `hd`, from DF0 to DF3. `none` is no drive. |
| `floppies[].path` | Path of the disk image in the drive. `null`, if it's empty. |
| `disks[].type` | `image` is a hard disk image. `directory` is a directory on the computer, which is a volume on the Amiga. |
| `disks[].path`, `disks[].readOnly` | Path of the disk, and if the Amiga can't write to it. |
| `disks[].deviceName` | Name of the device, for example `DH0`. Empty is automatic: `DH` or `DIR` and the index of the disk. |
| `disks[].volumeName` | Only for directories. An image has its own. |
| `disks[].bootable` | `false`, if the Amiga can't boot from the disk. It's `true` by default. |
| `disks[].bootPriority` | From -127 to 127. The Amiga boots from the bootable disk with the highest one. |
| `cdRoms[].path` | Path of the cd-rom image in the drive. `null`, if it's empty. |

The device name and boot priority of an image are only used, if it's a single partition without a partition table. The partitions in a partition table have their own. See [emulators.md](emulators.md#disks). The volume name of an image is changed with Hst Imager.

## Rules

`ConfigurationRules.Normalize` changes settings that don't work with the others to the closest ones that do. It's used after each change and when a file is opened. A file that is corrected has unsaved changes when it's opened.

- An accelerator only fits some models, and limits the CPU.
- JIT, Zorro III memory and UAEGFX Zorro III need a CPU with 32-bit addressing. That is a 68020 or better, but not a 68EC020.
- A 68040 and 68060 only have an internal FPU. A 68000 and 68010 have none.
- More than 2 MB of chip memory leaves no room for Zorro II memory and graphics cards.
- A boot priority of -128 or less is changed to a disk that isn't bootable, as the emulators use -128 for that.
- A Picasso IV works in both Zorro II and Zorro III. It uses Zorro III when the CPU has 32-bit addressing.

These changes set more than the setting itself:

- Changing the model sets the CPU, memory, accelerator and graphics card to what the model was sold with. The Kickstart rom, floppies, disks and cd-roms are kept. The fast memory on the mainboard of an A3000 and A4000 is set as Zorro III memory.
- Changing the CPU to a 68040 or 68060 enables its FPU.
- Changing the accelerator or graphics card removes the path of its rom, as it's for the old board.

`ConfigurationRules.GetWarnings` returns what may prevent the configuration from running, for example a missing file or no Kickstart rom. A configuration with warnings can still be saved. Two disks with the same device name is also a warning, as WinUAE leaves one of them out. `GetDiskProblems` has what is wrong with the names of one disk, and the disk dialogs use it too.

## Roms

The configuration has the paths of the roms. `ConfigurationRom.GetOptions` returns the roms the user can choose, so the user doesn't have to find the files. The user can also select any other file.

The options are roms from data sets that are found in the data directories. See [data-sets.md](data-sets.md#rom-models-and-boards).

- Kickstart roms fit by `models`. An A500 rom also fits an A500+, and an A4000D rom fits an A4000. An A4000T rom doesn't.
- Accelerator and graphics card roms fit by `boards`.
- The rom must match by checksum, or by filename if the data set has no checksums for it. The rest of the data set can be missing, as only the rom is used.
- A rom that is found more than once is only shown once.
- The rom in the configuration is always an option, also when it isn't found or is for other hardware. It's kept when the model changes.

Emulators can't read a rom inside an iso file. `RomOption.CopyFromImage` copies it when the user selects it, and the configuration has the path of the copy.

- The copy is `HstWB Installer/roms/<MD5 of the file>/<filename>` in the local application data directory. The path is the same each time, so it's only copied once and the option is found again.
- `rom.key` is copied to the same directory, if the rom is encrypted.
- The rom isn't copied if it has changed since the scan.
- Copies are not deleted with the configuration, as other configurations can use them.

The Configuration view calls `DataLibrary.EnsureScannedAsync` when it's shown, and updates the options when `DataLibrary.Scanned` is raised.

## Add a setting

1. Add it to `AmigaConfiguration` with a default value, so existing files can still be loaded.
2. Add its options to `ConfigurationRules`, and correct it in `Normalize` if it depends on other settings.
3. Add it to `ConfigurationChoices`, and to `GetChoices` in `ConfigurationRulesTests`.
4. Add it to the Configuration view in the GUI, with an icon, and in the TUI.
5. Convert it for each emulator. See [emulators.md](emulators.md).
