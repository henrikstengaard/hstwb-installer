# Emulators

A [configuration](configurations.md) doesn't depend on the emulator. It's converted to the format of the emulator when it's run.

The code is in `src/HstWbInstaller.Core/Emulators`. The Run view in the GUI and TUI uses it.

## Classes

| Class | Description |
|-------|-------------|
| `EmulatorType` | The emulators: WinUAE and FS-UAE. |
| `Emulator` | An installed emulator with its type, executable file and name. It also has how to start it. |
| `EmulatorFinder` | Finds installed emulators. |
| `ConfigurationRunner` | The selected configuration and emulator, and runs them. The Run views show it. |
| `EmulatorConfiguration` | The converted configuration: `Create` converts, `Save` writes the file, and `Warnings` has what the emulator doesn't support. |
| `WinUaeConfiguration` | Converts to a `.uae` file. |
| `FsUaeConfiguration` | Converts to a `.fs-uae` file. |
| `UaeHardware` | Hardware options that both emulators have. |

`EmulatorConfiguration.Create` corrects the configuration with `ConfigurationRules.Normalize` first. What an emulator doesn't support is left out, and there is a warning about it. Show the warnings to the user. Missing files are not checked here, as `ConfigurationRules.GetWarnings` does that.

## Find emulators

`EmulatorFinder` looks for files where the emulators are normally installed. The paths are in groups, and the first file that exists in each group is used. So only the 64-bit version of WinUAE is found, when the 32-bit version is in the same directory.

| Operating system | Paths |
|------------------|-------|
| Windows | `WinUAE` and `Cloanto\Amiga Forever\WinUAE` in both program files directories. `FS-UAE` in the documents, user and local application data directories. |
| macOS | `FS-UAE.app` in `/Applications` and `~/Applications`, and `fs-uae` in `PATH` and the Homebrew directories. |
| Linux | `fs-uae` in `PATH`, `/usr/local/bin`, `/usr/bin`, `/usr/games` and `/snap/bin`. |

The user can also select any other file. `Emulator.Create` knows the type from the filename, or from the product name in a Windows executable. The version is only known on Windows. WinUAE can only be used on Windows.

## Run

`ConfigurationRunner` runs a saved configuration:

1. `Refresh` finds the emulators and the saved configurations. A configuration that is opened on the Configuration page since the last time is selected. The GUI and TUI call it each time the page is shown.
2. `GetWarnings` has the warnings of the configuration and of the emulator. They don't prevent it from running.
3. `RunAsync` writes the converted configuration to `emulators` in the [user directory](data-sets.md#settings), starts the emulator and waits until it exits.

- The filename is the name of the configuration, as FS-UAE has saved states for each filename. The file is written again each time, so changes to it are lost.
- Only one emulator runs at a time, as two can't use the same disks.
- The emulator keeps running, if HstWB Installer is closed.
- With `HasUnsavedChanges`, the GUI and TUI ask to save the configuration first. It's otherwise run as it's saved.
- On macOS and Linux the emulator is started with `sh`, which sends its output to `/dev/null`. The log of FS-UAE would otherwise be written on top of the TUI.

The selected emulator and configuration are `emulator` and `runConfiguration` in `settings.json`.

## Hardware

FS-UAE is based on WinUAE, so `UaeHardware` sets the hardware for both. WinUAE has the options as they are. FS-UAE has them with the prefix `uae_`, for example `uae_cpu_model`. They are set after FS-UAE's own options, which can't set all of it: CPU speed, floppy drive types, an A2000 and some accelerators.

The order matters, as an option can reset the ones before it. `cpu_model` removes the FPU, so `fpu_model` is after it.

| Setting | Options |
|---------|---------|
| Model | `chipset_compatible` sets the mainboard: ide, clock, memory controllers and more. `chipset` is `ocs`, `ecs_agnus`, `ecs` or `aga`. An A500 and A1000 with more than 512 KB chip memory need `ecs_agnus`. |
| CPU and FPU | `cpu_model` and `fpu_model`. A 68EC020 is a 68020 with `cpu_24bit_addressing=true`. There is no MMU. |
| JIT | `cachesize` is the cache in KB, and 0 is off. `compfpu` is JIT for the FPU. |
| CPU speed | Original is `cpu_speed=real` with `cpu_compatible=true`. It also has `cycle_exact=true` up to a 68020. JIT and PPC accelerators turn both off. Max is `cpu_speed=max`. |
| Memory | `chipmem_size` is in 512 KB, `bogomem_size` (slow) in 256 KB, and `fastmem_size` and `z3mem_size` in MB. 512 KB fast memory is `fastmem_size_k`. |
| Accelerator | `cpuboard_type` and `cpuboardmem1_size` in MB. |
| Graphics card | `gfxcard_type` and `gfxcard_size` in MB. A Picasso IV is `PicassoIV_Z2` or `PicassoIV_Z3`. |
| Floppies | `nr_floppies` and `floppy0type`: -1 is no drive, 0 is DD and 1 is HD. |

## Disks

- Images use the UAE controller (`uaehf.device`). It works with all models and large disks. The install scripts in `amiga` require it.
- An image normally has a partition table. One that starts with `DOS` is only a partition, and needs another geometry. An empty image gets a partition table when it's partitioned on the Amiga.
- The device name is the one in the configuration. Without one, `ConfigurationRules.GetDeviceName` uses `DH` and the index of the disk for images, and `DIR` and the index for directories. Partitions are often named `DH0` and up, so directories don't use these names.
- The boot priority is -128, if the disk isn't bootable.
- The emulator reads the device names and boot priorities from the image, if it has a Rigid Disk Block. WinUAE still uses -128 for all partitions in it, so none of them are bootable.
- Cd-rom drives are units of `uaescsi.device`. The emulators also show the cd-rom as a volume, so no cd-rom file system is needed on the Amiga.

## WinUAE

- Paths have Windows separators. The path of a disk is in quotes, if it has a comma.
- An option with a value that isn't ASCII has `.utf8` after its name, for example `floppy0.utf8`. WinUAE otherwise reads it with the code page of Windows.
- `hardfile2` and `filesystem2` are the disks. WinUAE also writes them as `uaehf0` and up, but ignores these when it has the others. Cd-rom drives only have `uaehf`.
- There can be 8 cd-rom drives.
- PPC accelerators need the `qemu-uae` plugin in the `plugins` directory of WinUAE. WinUAE doesn't include it.
- A Blizzard 2060 takes about a minute to start at original speed, as it searches for SCSI devices.

## FS-UAE

The options are from FS-UAE 3.2.35.

- Paths have `/` on all operating systems.
- There is no A2000. It's an A500 with `uae_chipset_compatible = A2000`.
- JIT also needs `jit_compiler = 1`. FS-UAE otherwise ignores `uae_cachesize` and shows a warning.
- There can be 10 disks and 1 cd-rom drive.
- A disk with a comma in its path can't be used.
- An image that is a single partition is always `DH` and its index, as `hard_drive_0_device` is only used for directories. There is a warning, if it has another device name. The boot priority is used for both.
- FS-UAE 3.1 also ignores the device name of directories.
- FS-UAE doesn't write to floppy images. It saves the changes in its own directory.
- A path with a space before a semicolon can't be used, as the rest of it is read as a comment.
- PPC accelerators need the `qemu-uae` plugin, version 3.8 or later. FS-UAE doesn't include it, and the one in Amiga Forever is too old. Without it, FS-UAE crashes when a Blizzard PPC starts. A CyberStorm PPC starts, until something uses the PPC.

## Roms

The emulators decrypt roms from Cloanto Amiga Forever with the `rom.key` in the same directory. A configuration has the path of the encrypted rom.

WinUAE opens flash roms for writing, for example CyberStorm, Blizzard PPC and Picasso IV. A flash update on the Amiga changes the file, and its checksum then doesn't match the data set.

## Add an emulator

1. Add it to `EmulatorType`, `EmulatorConfiguration`, `Emulator` and `EmulatorFinder`.
2. Add a class that converts to its format. Use `UaeHardware`, if it's based on UAE.
3. Add it to the tests in `EmulatorConfigurationTests`, and start the emulator with the converted configurations.
