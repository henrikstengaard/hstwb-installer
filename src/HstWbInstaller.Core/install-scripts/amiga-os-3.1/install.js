/// <reference path="../hstwb-installer.d.ts" />

import { copyDiskIcon } from "hstwb/icons.js";
import { addBootStartup } from "hstwb/startup.js";

installWorkbench();
installLocale();
installExtras();
installFonts();
installInstall();
installStorage();
installVideo();
cleanUpIcons();
installCpuLibraries();

writeText("SYSTEMDIR:Prefs/AmigaOS", "3.1");
log("Amiga OS 3.1 is installed");

function installWorkbench() {
  log("Copying Workbench disk");
  const disk = adf("amiga-os-3.1-workbench");
  copy(`${disk}:`, "SYSTEMDIR:", { all: true });
}

function installLocale() {
  log("Copying Locale disk");
  const disk = adf("amiga-os-3.1-locale");
  copy(`${disk}:`, "SYSTEMDIR:Locale", { all: true });
}

function installExtras() {
  log("Copying Extras disk");
  const disk = adf("amiga-os-3.1-extras");
  copy(`${disk}:`, "SYSTEMDIR:", { all: true });
}

function installFonts() {
  log("Copying Fonts disk");
  const disk = adf("amiga-os-3.1-fonts");
  copy(`${disk}:`, "SYSTEMDIR:Fonts", { all: true });
}

function installInstall() {
  log("Copying Install disk");
  const disk = adf("amiga-os-3.1-install");

  makeDir("SYSTEMDIR:Tools");
  for (const tool of ["BRU", "HDBackup", "HDBackup.help", "HDBackup.info", "HDToolBox", "HDToolBox.info"]) {
    copy(`${disk}:HDTools/${tool}`, "SYSTEMDIR:Tools/");
  }

  copy(`${disk}:HDTools/S/BRUtab`, "SYSTEMDIR:S/");
  copy(`${disk}:HDTools/S/HDBackup.config`, "SYSTEMDIR:S/");
  copy(`${disk}:L/FastFileSystem`, "SYSTEMDIR:L/");
  copy(`${disk}:Libs/68040.library`, "SYSTEMDIR:Libs/");

  // only on the disk for Amiga models with workbench.library on disk instead of in rom
  if (exists(`${disk}:Libs/workbench.library`)) {
    copy(`${disk}:Libs/workbench.library`, "SYSTEMDIR:Libs/");
  }

  copy(`${disk}:Update/Disk.info`, "SYSTEMDIR:");
}

function installStorage() {
  log("Copying Storage disk");
  const disk = adf("amiga-os-3.1-storage");
  copy(`${disk}:`, "SYSTEMDIR:Storage", { all: true });
  copy(`${disk}:Printers.info`, "SYSTEMDIR:Storage.info");
}

function installVideo() {
  const [monitor, screenMode] = options.video === "pal"
    ? ["PAL", "ScreenMode_PAL_640x256.prefs"]
    : ["NTSC", "ScreenMode_NTSC_640x200.prefs"];

  log(`Setting screen mode to ${monitor}`);
  makeDir("SYSTEMDIR:Devs/Monitors");
  copy(`SYSTEMDIR:Storage/Monitors/${monitor}`, "SYSTEMDIR:Devs/Monitors/");
  copy(`SYSTEMDIR:Storage/Monitors/${monitor}.info`, "SYSTEMDIR:Devs/Monitors/");

  makeDir("SYSTEMDIR:Prefs/Env-Archive/Sys");
  copy(`INSTALLDIR:${screenMode}`, "SYSTEMDIR:Prefs/Env-Archive/Sys/screenmode.prefs");
}

function cleanUpIcons() {
  log("Cleaning up icons");

  iconPos("SYSTEMDIR:Prefs", 12, 20);
  iconPos("SYSTEMDIR:Prefs/Printer", 160, 48);

  iconPos("SYSTEMDIR:Utilities", 98, 4);
  iconPos("SYSTEMDIR:Utilities/Clock", 91, 11);
  iconPos("SYSTEMDIR:Utilities/MultiView", 7, 4);

  iconPos("SYSTEMDIR:Tools", 98, 38);
  iconPos("SYSTEMDIR:Tools/IconEdit", 111, 4);
  iconPos("SYSTEMDIR:Tools/Commodities/Blanker", 8, 84);
  iconPos("SYSTEMDIR:Tools/Commodities/ClickToFront", 99, 4);
  iconPos("SYSTEMDIR:Tools/Commodities/CrossDOS", 99, 44);
  iconPos("SYSTEMDIR:Tools/Commodities/Exchange", 8, 4);
  iconPos("SYSTEMDIR:Tools/Commodities/FKey", 99, 84);

  iconPos("SYSTEMDIR:System", 184, 4);
  iconPos("SYSTEMDIR:WBStartup", 184, 38);
  iconPos("SYSTEMDIR:Devs", 270, 4);

  const storageWindow = { drawerX: 480, drawerY: 77, drawerWidth: 107, drawerHeight: 199 };
  iconPos("SYSTEMDIR:Storage", 270, 38, storageWindow);
  iconPos("SYSTEMDIR:Storage/Monitors", 10, 106, storageWindow);
  iconPos("SYSTEMDIR:Storage/Printers", 10, 140, storageWindow);

  iconPos("SYSTEMDIR:Expansion", 356, 20);
  iconPos("SYSTEMDIR:Disk", null, null, { drawerX: 28, drawerY: 29, drawerWidth: 452, drawerHeight: 93 });

  copyDiskIcon("SYSTEMDIR:Prefs/Env-Archive/Sys/def_disk.info", "SYSTEMDIR:Disk.info");
}

// 680x0 libraries for accelerators. MMULib-Startup enables the one for the cpu each time the Amiga boots
function installCpuLibraries() {
  log("Installing 680x0 libraries");

  addBootStartup();
  copy("INSTALLDIR:Add-MMULib-Startup", "SYSTEMDIR:S/Boot-Startup");
  copy("INSTALLDIR:MMULib-Startup", "SYSTEMDIR:S/");
  copy("INSTALLDIR:TestCPU", "SYSTEMDIR:C/");

  const temp = "SYSTEMDIR:HstWB-Installer-Temp";
  extract("INSTALLDIR:MMULib.lha", temp);
  copy(`${temp}/MMULib/Libs/680?0.library`, "SYSTEMDIR:Libs");
  copy(`${temp}/MMULib/Libs/mmu.library`, "SYSTEMDIR:Libs/");
  remove(temp, { all: true });
}
