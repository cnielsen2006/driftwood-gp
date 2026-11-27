// Launcher used by .vscode/launch.json:   node tools/run.mjs <windows|android-device|android-emulator>
// Runs tools/run.sh with a real bash. On Windows plain `bash` is often the WSL stub (no distro installed), so Git for Windows' bash is looked up explicitly.
import { spawnSync, execFileSync } from 'node:child_process';
import { existsSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');

function findBash() {
  if (process.platform !== 'win32') return 'bash';
  const candidates = [];
  try {   // <git>/mingw64/libexec/git-core  ->  <git>/bin/bash.exe
    const exec = execFileSync('git', ['--exec-path'], { encoding: 'utf8' }).trim();
    candidates.push(join(exec, '..', '..', '..', 'bin', 'bash.exe'));
  } catch { /* git not on PATH */ }
  for (const base of [process.env.ProgramFiles, process.env['ProgramFiles(x86)'], process.env.LOCALAPPDATA && join(process.env.LOCALAPPDATA, 'Programs')]) {
    if (base) candidates.push(join(base, 'Git', 'bin', 'bash.exe'));
  }
  return candidates.map((c) => resolve(c)).find((c) => existsSync(c));
}

const bash = findBash();
if (!bash) {
  console.error('run: Git for Windows bash not found. Install Git for Windows (https://git-scm.com) and try again.');
  process.exit(2);
}
const r = spawnSync(bash, [join(root, 'tools', 'run.sh'), ...process.argv.slice(2)], { cwd: root, stdio: 'inherit' });
process.exit(r.status ?? 1);
