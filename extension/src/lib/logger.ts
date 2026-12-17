// Logger minimal préfixé, désactivable globalement.

const PREFIX = '[TGP]';
let enabled = true;

export function setLogging(on: boolean): void {
  enabled = on;
}

export const log = {
  debug(...args: unknown[]): void {
    if (enabled) console.debug(PREFIX, ...args);
  },
  info(...args: unknown[]): void {
    if (enabled) console.info(PREFIX, ...args);
  },
  warn(...args: unknown[]): void {
    if (enabled) console.warn(PREFIX, ...args);
  },
  error(...args: unknown[]): void {
    console.error(PREFIX, ...args);
  },
};
