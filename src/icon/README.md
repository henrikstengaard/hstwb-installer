# HstWB Installer icon

<img src="hstwb-installer.svg" alt="HstWB Installer icon" width="128" height="128">

The icon shows what HstWB Installer does: it installs Amiga OS and software from floppy disks onto a hard disk. The hard disk is the main part, with floppies and an arrow going into it. It uses the same flat, gray line style as HST Commander, and has simplified, pixel-aligned versions so it stays clear at 16x16 and 32x32.

## Sources

| File | Description |
|------|-------------|
| `hstwb-installer.svg` | Master icon, 512x512, used for 48x48 and larger. |
| `hstwb-installer-16x16.svg` | Simplified, pixel-aligned version for 16x16. |
| `hstwb-installer-32x32.svg` | Simplified, pixel-aligned version for 32x32. |
| `hstwb-installer.html` | Preview of the icons on a dark background. |

## Generated files

| File | Description |
|------|-------------|
| `hstwb-installer.png` | 1024x1024 render of the master icon. |
| `hstwb-installer-<size>.png` | PNGs at 16, 32, 48, 64, 128, 256 and 512. |
| `hstwb-installer.ico` | Windows icon with 16, 32, 48, 64, 96, 128 and 256. Used by the GUI and TUI. |
| `hstwb-installer.icns` | macOS icon. |
| `../../hstwb_installer.ico` | Copy of `hstwb-installer.ico` used by the PowerShell version (launcher, install, WiX and build release). |

## Build

The scripts need [ImageMagick](https://imagemagick.org/script/download.php#windows) 7 and Python with [Pillow](https://pypi.org/project/pillow/). Run them in this order from this directory:

```
make-png.cmd
make-ico.cmd
python make-icns.py
```

1. `make-png.cmd` renders the PNGs from the SVGs.
2. `make-ico.cmd` builds `hstwb-installer.ico` from the PNGs and copies it to `../../hstwb_installer.ico`.
3. `make-icns.py` builds `hstwb-installer.icns` from the PNGs.
