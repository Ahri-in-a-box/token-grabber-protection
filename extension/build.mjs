// Script de build de l'extension : bundle les entrées TypeScript avec esbuild
// puis copie les ressources statiques (manifeste, HTML, CSS, icônes, règles DNR)
// dans dist/.
import * as esbuild from 'esbuild';
import { cp, rm, mkdir } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import path from 'node:path';

const watch = process.argv.includes('--watch');
const root = path.dirname(new URL(import.meta.url).pathname);
const outdir = path.join(root, 'dist');

// Le service worker (type: module) et les scripts d'UI (chargés en
// <script type="module">) sont bundlés en ESM.
const esmEntries = {
  'background/service-worker': 'src/background/service-worker.ts',
  'popup/popup': 'src/popup/popup.ts',
  'options/options': 'src/options/options.ts',
};

// Les content scripts sont injectés comme scripts classiques (pas de modules) :
// bundle IIFE.
const iifeEntries = {
  'content/content-script': 'src/content/content-script.ts',
  'content/injected': 'src/content/injected.ts',
};

// Fichiers statiques à copier tels quels : source → destination (relative à dist/)
const staticAssets = [
  ['public/manifest.json', 'manifest.json'],
  ['public/icons', 'icons'],
  ['public/rules', 'rules'],
  ['src/popup/popup.html', 'popup/popup.html'],
  ['src/popup/popup.css', 'popup/popup.css'],
  ['src/options/options.html', 'options/options.html'],
  ['src/options/options.css', 'options/options.css'],
  ['src/content/warning-banner.css', 'content/warning-banner.css'],
];

async function copyStatic() {
  for (const [src, dest] of staticAssets) {
    const from = path.join(root, src);
    if (!existsSync(from)) continue;
    await cp(from, path.join(outdir, dest), { recursive: true });
  }
}

const common = {
  outdir,
  bundle: true,
  target: 'chrome111',
  platform: 'browser',
  sourcemap: watch ? 'inline' : false,
  minify: !watch,
  logLevel: 'info',
};

const esmOptions = { ...common, entryPoints: esmEntries, format: 'esm' };
const iifeOptions = { ...common, entryPoints: iifeEntries, format: 'iife' };

const copyPlugin = {
  name: 'copy-static',
  setup(b) {
    b.onEnd(() => copyStatic());
  },
};

async function run() {
  await rm(outdir, { recursive: true, force: true });
  await mkdir(outdir, { recursive: true });

  if (watch) {
    const ctxEsm = await esbuild.context({ ...esmOptions, plugins: [copyPlugin] });
    const ctxIife = await esbuild.context(iifeOptions);
    await Promise.all([ctxEsm.watch(), ctxIife.watch()]);
    console.log('👀 Mode watch actif — en attente de changements…');
  } else {
    await Promise.all([esbuild.build(esmOptions), esbuild.build(iifeOptions)]);
    await copyStatic();
    console.log('✅ Build terminé → dist/');
  }
}

run().catch((err) => {
  console.error(err);
  process.exit(1);
});
