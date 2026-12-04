const STARTUP_SEQUENCE = "SYSTEMDIR:S/Startup-Sequence";

/**
 * Run S:Boot-Startup from the startup sequence before SetPatch.
 */
export function addBootStartup() {
  const lines = readText(STARTUP_SEQUENCE).split("\n");

  if (lines.some((line) => /Execute S:Boot-Startup/i.test(line))) {
    return;
  }

  const setPatch = lines.findIndex((line) => /SetPatch/i.test(line));
  if (setPatch < 0) {
    fail("Boot startup can't be added, as SetPatch isn't found in the startup sequence.");
  }

  lines.splice(setPatch, 0,
    "If Exists S:Boot-Startup",
    "  Execute S:Boot-Startup",
    "EndIf");
  writeText(STARTUP_SEQUENCE, lines.join("\n"));
}
