// Gestion des règles declarativeNetRequest dynamiques : blocage à la volée des
// endpoints d'exfiltration confirmés et des domaines de la liste noire runtime.
//
// Rappel honnête : DNR ne peut PAS décider en fonction du *contenu* d'une
// requête. On détecte l'exfil via webRequest (observation du corps), puis on
// ajoute ici une règle qui bloque les requêtes FUTURES vers cet endpoint.
import { log } from '../lib/logger.js';

// Les ids dynamiques vivent dans un espace séparé des règles statiques.
const DYNAMIC_BASE = 10_000;
let nextId = DYNAMIC_BASE;

const blockedDomains = new Set<string>();

export async function blockDomain(domain: string): Promise<void> {
  if (!domain || blockedDomains.has(domain)) return;
  const id = nextId++;
  blockedDomains.add(domain);
  await chrome.declarativeNetRequest.updateDynamicRules({
    addRules: [
      {
        id,
        priority: 2,
        action: { type: 'block' as chrome.declarativeNetRequest.RuleActionType },
        condition: {
          urlFilter: `||${domain}`,
          resourceTypes: [
            'xmlhttprequest',
            'ping',
            'websocket',
            'sub_frame',
            'image',
          ] as chrome.declarativeNetRequest.ResourceType[],
        },
      },
    ],
  });
  log.warn('Domaine bloqué (DNR dynamique):', domain);
}

export async function clearDynamicRules(): Promise<void> {
  const rules = await chrome.declarativeNetRequest.getDynamicRules();
  if (rules.length === 0) return;
  await chrome.declarativeNetRequest.updateDynamicRules({
    removeRuleIds: rules.map((r) => r.id),
  });
  blockedDomains.clear();
  nextId = DYNAMIC_BASE;
}

export function isBlocked(domain: string): boolean {
  return blockedDomains.has(domain);
}
