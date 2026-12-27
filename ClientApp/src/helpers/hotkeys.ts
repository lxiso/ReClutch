// The rules for shortcuts that the interface applies while the user edits them, so that a conflict is
// shown at once. The backend checks the same rules (Classes/Capture/Hotkeys.cs) and is the one that
// refuses a save: this file is a copy of them for feedback, not a second source of truth.

export type ConflictSeverity = 'Info' | 'Warning' | 'Block';
export type ConflictKind = 'Duplicate' | 'Shadow' | 'Reserved' | 'GameReceivesKey';

export interface HotkeyConflict {
  kind: ConflictKind;
  severity: ConflictSeverity;
  actionId: string;
  otherActionId?: string | null;
  chord: string;
  note?: string;
  // the note in the language of the user: a key of the texts and what goes in it
  text?: { key: string; values?: Record<string, string> };
}

export interface HotkeyBinding {
  id: string;
  keys: string[];
  disabled?: boolean;
}

const MODIFIERS = new Set(['Control', 'Shift', 'Alt', 'Meta']);

export function normalizeKey(key: string): string {
  switch (key) {
    case 'LeftControl':
    case 'RightControl':
      return 'Control';
    case 'LeftShift':
    case 'RightShift':
      return 'Shift';
    case 'LeftAlt':
    case 'RightAlt':
      return 'Alt';
    case 'LeftMeta':
    case 'RightMeta':
      return 'Meta';
    default:
      return key;
  }
}

export function normalizeChord(keys: string[] | undefined | null): string[] {
  return Array.from(new Set((keys ?? []).map(normalizeKey).filter((k) => k.length > 0))).sort();
}

export function formatChord(keys: string[] | undefined | null): string {
  return normalizeChord(keys).join('+');
}

// a key as it is written on a keyboard. The recorder does not tell the left one of a pair from the right one
const KEY_NAMES: Record<string, string> = {
  Control: 'Ctrl',
  Meta: 'Win',
  Escape: 'Esc',
  Delete: 'Del',
  Insert: 'Ins',
  PageUp: 'PgUp',
  PageDown: 'PgDn',
  PrintScreen: 'PrtSc',
};

export function showKeys(keys: string[] | undefined | null): string {
  const names = (keys ?? []).map(normalizeKey).filter((k) => k.length > 0);
  return Array.from(new Set(names))
    .map((key) => KEY_NAMES[key] ?? key.replace(/^D(\d)$/, '$1'))
    .join(' + ');
}

export function isModifier(key: string): boolean {
  return MODIFIERS.has(normalizeKey(key));
}

// the chords that Windows or a known overlay already uses. The first two cannot be taken
const RESERVED: { chord: string; block: boolean; owner: string; key: string }[] = [
  { chord: 'Alt+F4', block: true, owner: 'Windows (close window)', key: 'CloseWindow' },
  { chord: 'Alt+Control+Delete', block: true, owner: 'Windows (secure attention)', key: 'Secure' },
  { chord: 'Control+Shift+Escape', block: false, owner: 'Windows (Task Manager)', key: 'TaskManager' },
  { chord: 'Meta+L', block: false, owner: 'Windows (lock)', key: 'Lock' },
  { chord: 'Meta+G', block: false, owner: 'Xbox Game Bar', key: 'Xbox' },
  { chord: 'Alt+Meta+R', block: false, owner: 'Xbox Game Bar (record)', key: 'XboxRecord' },
  { chord: 'Alt+Meta+PrintScreen', block: false, owner: 'Xbox Game Bar (screenshot)', key: 'XboxScreenshot' },
  { chord: 'PrintScreen', block: false, owner: 'Windows (screenshot)', key: 'WindowsScreenshot' },
  { chord: 'Alt+F9', block: false, owner: 'NVIDIA overlay (record, default)', key: 'NvidiaRecord' },
  { chord: 'Alt+F10', block: false, owner: 'NVIDIA overlay (instant replay save, default)', key: 'NvidiaReplay' },
  { chord: 'Alt+Z', block: false, owner: 'NVIDIA overlay', key: 'Nvidia' },
  { chord: 'Control+Shift+R', block: false, owner: 'AMD overlay (record, default)', key: 'AmdRecord' },
].map((r) => ({ ...r, chord: formatChord(r.chord.split('+')) }));

export function findConflicts(bindings: HotkeyBinding[]): HotkeyConflict[] {
  const active = bindings.filter((b) => !b.disabled && b.keys && b.keys.length > 0);
  const result: HotkeyConflict[] = [];
  for (let i = 0; i < active.length; i++) {
    const a = active[i];
    const na = normalizeChord(a.keys);
    const chordA = na.join('+');

    const reserved = RESERVED.find((r) => r.chord === chordA);
    if (reserved) {
      result.push({
        kind: 'Reserved',
        severity: reserved.block ? 'Block' : 'Warning',
        actionId: a.id,
        otherActionId: null,
        chord: chordA,
        note: reserved.owner,
        text: { key: `hotkeyOwner${reserved.key}` },
      });
    }
    if (a.keys.length === 1 && !isModifier(a.keys[0])) {
      result.push({
        kind: 'GameReceivesKey',
        severity: 'Info',
        actionId: a.id,
        otherActionId: null,
        chord: chordA,
        note: 'the game also receives this key',
        text: { key: 'hotkeyGameReceives' },
      });
    }

    for (let j = i + 1; j < active.length; j++) {
      const b = active[j];
      const nb = normalizeChord(b.keys);
      const chordB = nb.join('+');
      const aHasAllOfB = nb.every((k) => na.includes(k));
      const bHasAllOfA = na.every((k) => nb.includes(k));
      if (chordA === chordB) {
        result.push({ kind: 'Duplicate', severity: 'Block', actionId: a.id, otherActionId: b.id, chord: chordA, note: 'same chord', text: { key: 'hotkeySame' } });
      } else if (aHasAllOfB) {
        result.push({ kind: 'Shadow', severity: 'Warning', actionId: a.id, otherActionId: b.id, chord: chordA, note: `${chordA} wins over ${chordB}`, text: { key: 'hotkeyWins', values: { winner: chordA, loser: chordB } } });
      } else if (bHasAllOfA) {
        result.push({ kind: 'Shadow', severity: 'Warning', actionId: b.id, otherActionId: a.id, chord: chordB, note: `${chordB} wins over ${chordA}`, text: { key: 'hotkeyWins', values: { winner: chordB, loser: chordA } } });
      }
    }
  }
  return result;
}

export function hasBlocking(conflicts: HotkeyConflict[]): boolean {
  return conflicts.some((c) => c.severity === 'Block');
}

export function conflictsOf(conflicts: HotkeyConflict[], actionId: string): HotkeyConflict[] {
  return conflicts.filter((c) => c.actionId === actionId || c.otherActionId === actionId);
}

// the next unused id and a label for a new clip shortcut
export function newClipHotkey(existing: { id: string; seconds: number }[], seconds: number) {
  const base = seconds === 0 ? 'clip-full' : `clip-${seconds}`;
  let id = base;
  for (let n = 2; existing.some((c) => c.id === id); n++) id = `${base}-${n}`;
  return { id, label: seconds === 0 ? 'Full' : `${seconds} s`, seconds, keys: [] as string[], disabled: false };
}
