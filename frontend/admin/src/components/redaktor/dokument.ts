import { DOMParser as KamDokument } from '@tiptap/pm/model';
import type { Node as Vazel, ResolvedPos, Schema } from '@tiptap/pm/model';
import { NodeSelection } from '@tiptap/pm/state';
import type { EditorState, Selection } from '@tiptap/pm/state';

import { vRedaktora } from './html';

/*
 * Въпросите към документа: същият ли е, колко думи има, къде е курсорът. Нищо тук
 * не го променя.
 */

/**
 * HTML като документ. `DOMParser`, а не `innerHTML`: там `<img onerror>` се изпълнява.
 * Интервалите се пазят: иначе „дума “ с интервал накрая се брои за друг документ и
 * курсорът скача.
 */
export function razcheti(html: string, schema: Schema, statiya = false): Vazel {
  const { body } = new DOMParser().parseFromString(vRedaktora(html, statiya), 'text/html');

  return KamDokument.fromSchema(schema).parse(body, { preserveWhitespace: true });
}

function bezPraznotoNakraya(dokument: Vazel): Vazel {
  let d = dokument;

  while (d.childCount > 1 && d.lastChild?.type.name === 'paragraph' && d.lastChild.childCount === 0) {
    d = d.copy(d.content.cut(0, d.content.size - d.lastChild.nodeSize));
  }

  return d;
}

/**
 * Същият ли е документът. Сравняват се документи, не низове: сървърът връща `<br />`,
 * `&quot;` и `rel`, тоест друг низ за същото съдържание.
 */
export function ednakvi(edin: Vazel, drug: Vazel): boolean {
  return bezPraznotoNakraya(edin).eq(bezPraznotoNakraya(drug));
}

/** Дума е всичко между интервали, в което има буква или цифра. */
export function broyDumi(dokument: Vazel): number {
  let broy = 0;

  dokument.descendants((vazel) => {
    if (!vazel.isTextblock) {
      return true;
    }

    const tekst = vazel.textBetween(0, vazel.content.size, ' ', ' ');

    broy += tekst.split(/\s+/u).filter((duma) => /[\p{L}\p{N}]/u.test(duma)).length;

    return false;
  });

  return broy;
}

const ETIKETI: Record<string, string> = {
  paragraph: 'P',
  bulletList: 'UL',
  orderedList: 'OL',
  listItem: 'LI',
  blockquote: 'BLOCKQUOTE',
  horizontalRule: 'HR',
  poveche: 'MORE',
  snimka: 'IMG',
  link: 'A',
  textStyle: 'SPAN',
  bold: 'STRONG',
  italic: 'EM',
  strike: 'DEL',

  // Блоковете на статията. В схемата на продукта ги няма и редовете не значат нищо.
  koloni: 'DIV',
  kolona: 'DIV',
  galeriya: 'DIV',
  produkt: 'DIV',
  video: 'FIGURE',
  buton: 'P',

  // Таблицата и „Въпрос с отговор“ (довършване, Етап 5).
  table: 'TABLE',
  tableRow: 'TR',
  tableCell: 'TD',
  tableHeader: 'TH',
  razgavane: 'DETAILS',
  vapros: 'SUMMARY',
  otgovor: 'DIV',
};

function etiketNa(vazel: Vazel): string {
  return vazel.type.name === 'heading'
    ? `H${vazel.attrs['level']}`
    : (ETIKETI[vazel.type.name] ?? vazel.type.name);
}

/** Етикетите около курсора, отвън навътре: „P » SPAN“. */
export function patDoKursora({ selection, storedMarks }: EditorState): string {
  if (selection instanceof NodeSelection) {
    return etiketNa(selection.node);
  }

  const { $from, empty } = selection;
  const pat: string[] = [];

  for (let d = 1; d <= $from.depth; d++) {
    pat.push(etiketNa($from.node(d)));
  }

  const markirovki = empty ? (storedMarks ?? $from.marks()) : ($from.nodeAfter?.marks ?? []);

  return [...pat, ...markirovki.map(({ type }) => ETIKETI[type.name] ?? type.name)].join(' » ');
}

/** Местата на избраните абзаци и заглавия, и когато само част от тях е избрана. */
export function izbraniRedove(dokument: Vazel, izbor: Selection): number[] {
  const redove: number[] = [];

  for (const { $from, $to } of izbor.ranges) {
    dokument.nodesBetween($from.pos, $to.pos, (vazel, poziciya) => {
      if (vazel.isTextblock) {
        redove.push(poziciya);
      }

      return !vazel.isTextblock;
    });
  }

  return redove;
}

/** На каква дълбочина е най-близкият от тези видове около мястото. Нула: няма такъв. */
export function nayBlizak($myasto: ResolvedPos, ...vidove: string[]): number {
  for (let d = $myasto.depth; d > 0; d--) {
    if (vidove.includes($myasto.node(d).type.name)) {
      return d;
    }
  }

  return 0;
}

/** Документът с избора си: и състоянието, и промяна, която още се строи. */
type SIzbor = Pick<EditorState, 'doc' | 'selection'>;

/**
 * Общото за всички избрани, или null, когато се различават. `isActive` на TipTap мери
 * колко от избора е покрито и при Ctrl+A през списък винаги казва „не“.
 */
function obshto<T>({ doc, selection }: SIzbor, kakvo: ($red: ResolvedPos) => T): T | null {
  const razlichni = new Set(izbraniRedove(doc, selection).map((red) => kakvo(doc.resolve(red))));
  const [parvo] = razlichni;

  return razlichni.size === 1 && parvo !== undefined ? parvo : null;
}

/** Нула за параграф, иначе нивото на заглавието. */
export function vidNaIzbranoto(state: SIzbor): number | null {
  return obshto(state, ({ nodeAfter }) => Number(nodeAfter?.attrs['level'] ?? 0));
}

/** „left“, „center“, „right“ или празно. */
export function podravnyavaneNaIzbranoto(state: SIzbor): string | null {
  return obshto(state, ({ nodeAfter }) => String(nodeAfter?.attrs['textAlign'] ?? ''));
}

/** Видът на най-близкия списък: вложеният в друг е само своя. */
export function spisakNaIzbranoto(state: SIzbor): string | null {
  return obshto(state, ($red) => {
    const d = nayBlizak($red, 'bulletList', 'orderedList');

    return d ? $red.node(d).type.name : '';
  });
}

export function vTsitat(state: SIzbor): boolean {
  return obshto(state, ($red) => nayBlizak($red, 'blockquote') > 0) === true;
}
