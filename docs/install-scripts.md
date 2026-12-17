# Install scripts

Amiga OS is installed by scripts in JavaScript. A script copies files from adf files to a disk image and changes them. It runs in HstWB Installer and not in an emulator, so it's done in seconds. Users can change the scripts and add their own.

The code is in `src/HstWbInstaller.Core/Installation`, and the scripts are in `src/HstWbInstaller.Core/install-scripts`. The Install view in the GUI and TUI uses them.

Only Amiga OS 3.1 from adf files can be installed for now.

## Classes

| Class | Description |
|-------|-------------|
| `Installer` | The selected script, options, configuration and disk, and installs them. The Install views show it. |
| `InstallScript`, `InstallScriptLoader` | Reads the scripts and their options from json. |
| `InstallTarget`, `InstallTargetReader` | The formatted partitions on a disk image. |
| `AmigaVolumes` | Mounts partitions, adf files and directories, and works with the files on them. |
| `ScriptRunner` | Runs a script. |
| `ScriptApi` | The functions that scripts can use. |

These packages do the work:

| Package | Used for |
|---------|----------|
| `Hst.Imager.Core` | Opens disk images, adf files and archives, and reads and writes the files on them. |
| `Hst.Amiga` | Partition tables and Amiga file systems. |
| `Hst.Amiga.Vm` | AmigaDOS patterns. It can also run Amiga programs, which isn't used yet. |
| `Jint` | Runs JavaScript. It's written in .NET, so users don't have to install anything. |

## Files

Each script has its own directory:

```
install-scripts/
  hstwb-installer.d.ts     the functions, for editors
  shared/                  scripts that are imported with "hstwb/"
  amiga-os-3.1/
    install.json           what it is and its options
    install.js             the script
    files/                 files the script needs, which is INSTALLDIR:
```

`install.json`:

```json
{
  "id": "amiga-os-3.1",
  "title": "Amiga OS 3.1",
  "description": "Installs Amiga OS 3.1 from adf files.",
  "dataSet": "amiga-os-3.1",
  "options": [
    {
      "id": "video",
      "title": "Video",
      "choices": [
        { "id": "pal", "title": "PAL 640 x 256" },
        { "id": "ntsc", "title": "NTSC 640 x 200" }
      ]
    }
  ]
}
```

| Property | Description |
|----------|-------------|
| `id` | Unique id. |
| `title`, `description` | Texts to show to the user. The description can be left out. |
| `dataSet` | Id of the [data set](data-sets.md) with the files to install. All its required files must be found. |
| `options` | Choices for the user, which the script has in `options`. The first choice is the default. Can be left out. |

Files in `files` are copied to the Amiga as they are. `.gitattributes` makes git keep their line endings, as AmigaDOS scripts can't have Windows line endings.

### Your own scripts

Put them in `install-scripts` in the [user directory](data-sets.md#settings), each in its own directory. A script with the same id as one from the application replaces it. So copy the directory `amiga-os-3.1` to change how Amiga OS 3.1 is installed. The scripts are read each time the Install page is shown.

Copy `hstwb-installer.d.ts` to `install-scripts` too. Editors such as Visual Studio Code then suggest and check the functions, when the script starts with:

```js
/// <reference path="../hstwb-installer.d.ts" />
```

## Write a script

```js
import { addBootStartup } from "hstwb/startup.js";

log("Copying Workbench disk");
const workbench = adf("amiga-os-3.1-workbench");
copy(`${workbench}:`, "SYSTEMDIR:", { all: true });

if (options.video === "pal") {
  copy("SYSTEMDIR:Storage/Monitors/PAL", "SYSTEMDIR:Devs/Monitors/");
}

addBootStartup();
```

Scripts are normal JavaScript modules with these functions and values. `hstwb-installer.d.ts` has the details.

| Function | AmigaDOS | Description |
|----------|----------|-------------|
| `adf(id)` | | Inserts an adf file from the data set, read only. Returns the name of the volume, or `null` if the file is optional and isn't found. |
| `copy(from, to, { all })` | `Copy CLONE`, `ALL` | Copies a file, the contents of a directory or a pattern. Replaces files, also protected ones. |
| `exists(path)` | `If Exists` | Also works with a pattern. |
| `makeDir(path)` | `MakeDir` | Also creates the directories it's in. It's not an error if it exists. |
| `remove(path, { all })` | `Delete FORCE`, `ALL` | Also works with a pattern. |
| `rename(from, to)` | `Rename` | Also moves on the same volume. |
| `protect(path, bits)` | `Protect` | `"+rwed"`, `"-p"` or `"rwed"`. Also works with a pattern. |
| `readText(path)`, `writeText(path, text)` | `Type`, `Echo >` | Text files are Latin-1 with `\n`. Change text with JavaScript. |
| `extract(archive, to)` | `lha x`, `unzip` | Extracts an lha, lzx or zip file. |
| `iconPos(path, x, y, { drawerX, drawerY, drawerWidth, drawerHeight })` | `IconPos` | Only changes the positions, so images in other icon formats are kept. |
| `log(text)` | `Echo` | Shows the user what is being done. |
| `fail(text)` | `Quit 20` | Stops with an error. |
| `options` | | Id of the selected choice for each option. |
| `volumes` | | Device names of the formatted partitions. The one the Amiga boots from is the first. |

Shared scripts:

| Import | Description |
|--------|-------------|
| `addBootStartup()` from `hstwb/startup.js` | Runs `S:Boot-Startup` before SetPatch in the startup sequence. |
| `copyDiskIcon(...paths)` from `hstwb/icons.js` | Uses the first icon that exists for the disks of the other partitions. |

### Paths

Paths are Amiga paths with a volume name. Names aren't case-sensitive, except that `INSTALLDIR:` depends on the operating system.

| Volume | Description |
|--------|-------------|
| `SYSTEMDIR:` | The partition the Amiga boots from. |
| `DH0:`, `DH1:` | The partitions by device name. |
| `INSTALLDIR:` | `files` in the directory of the script, read only. |
| The name from `adf` | An adf file, read only. |

The last name can be an AmigaDOS pattern, for example `#?.info`, `680?0.library` or `~(Disk.info)`. A file with exactly that name is used first.

### Errors

A function that fails stops the installation. This is different from AmigaDOS scripts, which often continue. Use `exists` for files that can be missing. The user sees the error with the file and line, and the disk is then only partly installed.

### What scripts can't do

- They only have the files on the volumes above. There is no access to other files on the computer, the network, .NET or other programs. A script can still delete everything on the disk image that it installs to.
- `import` only works with `./` in the directory of the script and with `hstwb/`. There are no npm packages.
- They can't run Amiga programs.

## Convert an AmigaDOS script

The scripts in `amiga` are the reference. `amiga-os-3.1/install.js` is converted from `amiga/amiga-os-3.1`.

- `diskwiz` and the questions to insert disks are `adf`.
- `Assign` isn't needed. Use constants in the script.
- `Search`, `sed` and `rep` are `readText`, normal JavaScript and `writeText`.
- `Prefs` files with choices are `options` in `install.json`.
- What is checked on the running Amiga, for example PAL or NTSC, has to be an option.
- `>NIL:` can hide that a file is missing. Check with the real disks, and use `exists` when it's expected.

## Install

`Installer` installs to a disk image in a saved configuration:

1. `Refresh` reads the scripts, the configurations and the disk. A configuration that is opened on the Configuration page since the last time is selected. The GUI and TUI call it each time the page is shown.
2. `GetProblems` has what prevents it from being installed. `GetWarnings` has what the user should know.
3. `InstallAsync` mounts the partitions and runs the script on another thread. `StopAsync` stops it and waits until the disk is closed.

- The image must have a Rigid Disk Block and a formatted, bootable partition. The one with the highest boot priority is the system partition. Other partitions that aren't formatted are ignored.
- The Rigid Disk Block can be at the start of the image, or in the first PiStorm RDB partition of a PiStorm disk with an MBR or GPT.
- The Configuration page can create, partition and format an image, see [disks.md](disks.md). An image from `images`, or one made with Hst Imager, also works. Directories can't be installed to.
- Nothing is deleted first. The GUI and TUI ask, when there are files on the system partition.
- It can't be installed while an emulator started from the Run page is running, or the other way around, as both would write to the same disk. Other emulators are not detected.
- Files are changed directly in the image. A disk that is only partly installed can be installed to again.

The selected configuration is `installConfiguration` in `settings.json`.

All partitions on a disk image share one opened file in `AmigaVolumes`. `VolumeFactory` in Hst Imager opens it, and closes it when all of them are written. This needs `Hst.Imager.Core` 2.0.734 or later, as earlier versions close it with the first partition.

## Tests

The tests make disk images and adf files with made-up files, see `TestDisks`. `InstallerTests` also runs the real script for Amiga OS 3.1 with them. Never use real Amiga OS files in tests.

A new script must also be tried with the real files. Install to one image with FFS and one with PFS3, and start both in an emulator.
