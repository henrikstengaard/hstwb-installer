/**
 * Use an icon for the disks of the other partitions. The first one that exists is used.
 */
export function copyDiskIcon(...paths) {
  const icon = paths.find((path) => exists(path));
  if (!icon) {
    return;
  }

  // the first volume is the one the Amiga boots from, which has its own icon
  for (const volume of volumes.slice(1)) {
    copy(icon, `${volume}:Disk.info`);
  }
}
