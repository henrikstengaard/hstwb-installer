# HstWB Installer technical documentation

These documents describe how the C# rewrite in [`src`](../src/README.md) is built. The READMEs in `src` describe what each project is and how to run it. Technical and implementation details belong here.

| Document | Description |
|----------|-------------|
| [architecture.md](architecture.md) | Projects, dependencies, rules for what goes where, main views and shared build settings. |
| [gui.md](gui.md) | GUI structure, navigation, pages, styles and how to add a main view. |
| [tui.md](tui.md) | TUI structure, navigation and how to add a main view. |
| [data-sets.md](data-sets.md) | Data sets with Amiga OS and rom files: json format, scan, match and settings. |
| [configurations.md](configurations.md) | Amiga configurations: json format, rules for what hardware fits together, and files. |
| [emulators.md](emulators.md) | Find and run WinUAE and FS-UAE, and convert configurations to them: options, disks and what isn't supported. |

Keep these documents up to date. Update them in the same change as the code they describe.
