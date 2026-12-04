// Functions and values for install scripts. Editors such as Visual Studio Code use this file to suggest and check them.
// It isn't used when the scripts are run.
//
// Paths are Amiga paths with a volume name, for example "SYSTEMDIR:S/Startup-Sequence".
//
//   SYSTEMDIR:   The partition the Amiga boots from.
//   DH0:, DH1:   The partitions of the disk by device name. See volumes.
//   INSTALLDIR:  The "files" directory next to the script. It's read only.
//
// The last name in a path can be an AmigaDOS pattern where it's noted. For example "#?.info" is all icons,
// "680?0.library" has any character at the question mark and "~(Disk.info)" is everything except Disk.info.
//
// A function that fails stops the installation, for example when a file doesn't exist. Use exists() for files that can be missing.

/** The selected choice for each option in install.json, by the id of the option. */
declare const options: { readonly [id: string]: string };

/** Device names of the formatted partitions on the disk, for example ["DH0", "DH1"]. The first is the one the Amiga boots from. */
declare const volumes: readonly string[];

/**
 * Insert an adf file from the data set. It's read only.
 * @param id Id of the file in the data set.
 * @returns Name of the volume to use in paths, or null if the file is optional and isn't found.
 */
declare function adf(id: string): string | null;

/**
 * Copy a file, the contents of a directory, or what matches a pattern. Files that exist are replaced, also if they are protected.
 * Dates, comments and protection bits are also copied.
 * @param from File, directory or pattern.
 * @param to Directory, which is created if it doesn't exist. For a single file it's a directory that exists, or the new name of the file.
 * @param settings Set all to true to copy directories too.
 */
declare function copy(from: string, to: string, settings?: { all?: boolean }): void;

/** Check if a file or directory exists, or if any matches a pattern. */
declare function exists(path: string): boolean;

/** Create a directory and the ones it's in. Nothing is changed, if it exists. */
declare function makeDir(path: string): void;

/**
 * Remove a file, a directory or what matches a pattern, also if it's protected.
 * @param settings Set all to true to remove directories that aren't empty.
 */
declare function remove(path: string, settings?: { all?: boolean }): void;

/** Rename or move a file or directory on the same volume. */
declare function rename(from: string, to: string): void;

/**
 * Change the protection bits of a file, a directory or what matches a pattern.
 * @param bits The bits to add "+rwed", remove "-p" or set "rwed".
 */
declare function protect(path: string, bits: string): void;

/** Read a text file. The lines end with "\n". */
declare function readText(path: string): string;

/** Write a text file. It's replaced, if it exists. End the lines with "\n". */
declare function writeText(path: string, text: string): void;

/** Extract an lha, lzx or zip file to a directory. The directory is created if it doesn't exist. */
declare function extract(archive: string, to: string): void;

/**
 * Change where an icon is shown.
 * @param path File, drawer or disk with the icon, without ".info". The icon of a disk is "SYSTEMDIR:Disk".
 * @param x Horizontal position, or null to keep it.
 * @param y Vertical position, or null to keep it.
 * @param settings Position and size of the window a drawer or disk opens in. The ones that aren't set are kept.
 */
declare function iconPos(path: string, x?: number | null, y?: number | null,
  settings?: { drawerX?: number, drawerY?: number, drawerWidth?: number, drawerHeight?: number }): void;

/** Show the user what is being done. */
declare function log(text: string): void;

/** Stop the installation with an error. */
declare function fail(text: string): never;

declare module "hstwb/startup.js" {
  /** Run S:Boot-Startup from the startup sequence before SetPatch. */
  export function addBootStartup(): void;
}

declare module "hstwb/icons.js" {
  /** Use an icon for the disks of the other partitions. The first one that exists is used. */
  export function copyDiskIcon(...paths: string[]): void;
}
