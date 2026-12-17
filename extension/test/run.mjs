// Bundle le fichier de test (TS + imports en .js) avec esbuild, puis l'exécute.
import * as esbuild from 'esbuild';
import { pathToFileURL } from 'node:url';
import { writeFileSync, mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';

const root = path.dirname(new URL(import.meta.url).pathname);
const outfile = path.join(mkdtempSync(path.join(tmpdir(), 'tgp-test-')), 'bundle.mjs');

await esbuild.build({
  entryPoints: [path.join(root, 'detection.test.ts')],
  bundle: true,
  format: 'esm',
  platform: 'node',
  outfile,
  logLevel: 'warning',
});

await import(pathToFileURL(outfile).href);
