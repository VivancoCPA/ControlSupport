// Verifica que todos los archivos de traducción de public/i18n tengan exactamente las mismas claves
// (GUIA_FRONTEND §4). Sale con código 1 e imprime cada clave faltante y el idioma al que le falta.
// Uso: npm run i18n:check
import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';

const carpetaI18n = join(import.meta.dirname, '..', 'public', 'i18n');

/** Convierte { a: { b: 'x' } } en ['a.b']. */
function aplanarClaves(objeto, prefijo = '') {
  return Object.entries(objeto).flatMap(([clave, valor]) => {
    const claveCompleta = prefijo ? `${prefijo}.${clave}` : clave;
    const esGrupo = typeof valor === 'object' && valor !== null && !Array.isArray(valor);
    return esGrupo ? aplanarClaves(valor, claveCompleta) : [claveCompleta];
  });
}

const archivos = readdirSync(carpetaI18n).filter((archivo) => archivo.endsWith('.json'));
const clavesPorIdioma = new Map(
  archivos.map((archivo) => {
    const contenido = JSON.parse(readFileSync(join(carpetaI18n, archivo), 'utf8'));
    return [archivo.replace('.json', ''), new Set(aplanarClaves(contenido))];
  }),
);

const todasLasClaves = new Set([...clavesPorIdioma.values()].flatMap((claves) => [...claves]));
const faltantes = [];
for (const [idioma, claves] of clavesPorIdioma) {
  for (const clave of todasLasClaves) {
    if (!claves.has(clave)) {
      faltantes.push(`  [${idioma}] falta la clave "${clave}"`);
    }
  }
}

if (faltantes.length > 0) {
  console.error(`Las traducciones no tienen las mismas claves (${faltantes.length}):`);
  console.error(faltantes.sort().join('\n'));
  process.exit(1);
}
console.log(
  `Traducciones completas: ${todasLasClaves.size} claves en ${[...clavesPorIdioma.keys()].join(', ')}.`,
);
