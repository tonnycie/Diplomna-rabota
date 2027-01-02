import { Extension, Node, wrappingInputRule } from '@tiptap/core';
import Document from '@tiptap/extension-document';
import Link from '@tiptap/extension-link';
import OrderedList from '@tiptap/extension-ordered-list';
import StarterKit from '@tiptap/starter-kit';
import type { StarterKitOptions } from '@tiptap/starter-kit';
import Strike from '@tiptap/extension-strike';
import TextAlign from '@tiptap/extension-text-align';
import { Color, TextStyle } from '@tiptap/extension-text-style';
import { NodeRange } from '@tiptap/pm/model';
import type { Node as Vazel } from '@tiptap/pm/model';
import { Plugin } from '@tiptap/pm/state';
import type { EditorState, Transaction } from '@tiptap/pm/state';
import { liftTarget } from '@tiptap/pm/transform';

import { izbraniRedove, nayBlizak, podravnyavaneNaIzbranoto } from './dokument';
import { dobarAdres, kamHex } from './html';

/*
 * Какво може да има в текста и командите, които TipTap сам не дава. Добавеното тук
 * трябва да го има и в `HtmlSanitizer` на сървъра, иначе записът го маха (Р196).
 */

const STAPKA = 40;
const NAY_MNOGO_NIVA = 4;

export type Spisak = 'bulletList' | 'orderedList';

declare module '@tiptap/core' {
  interface Commands<ReturnType> {
    otstap: {
      otstapNavatre: () => ReturnType;
      otstapNavan: () => ReturnType;
      nulirayOtstap: () => ReturnType;
    };
    vidove: {
      /** Нула е параграф. */
      smeniVida: (nivo: number) => ReturnType;
      smeniSpisaka: (vid: Spisak) => ReturnType;
      smeniTsitata: () => ReturnType;
      /** Втори път същото го маха. */
      smeniPodravnyavaneto: (kam: string) => ReturnType;
    };
    poveche: { slozhiPoveche: () => ReturnType };
    liniya: { slozhiLiniya: () => ReturnType };
    snimka: {
      /** Снимка от библиотеката, на мястото на курсора (Р227). */
      vmakniSnimka: (src: string, alt: string) => ReturnType;
    };
  }
}

export const Cvyat = Color.extend({
  addGlobalAttributes() {
    return [
      {
        types: ['textStyle'],
        attributes: {
          color: {
            default: null,
            parseHTML: (element: HTMLElement) => kamHex(element.style.color),
            renderHTML: ({ color }: { color?: string | null }) =>
              color ? { style: `color: ${color}` } : {},
          },
        },
      },
    ];
  },
});

/** Без годен цвят `span` не влиза: сървърът го маха, а празният би останал в текста. */
export const SamoSCvyat = TextStyle.extend({
  parseHTML: () => [
    {
      tag: 'span',
      consuming: false,
      getAttrs: (element) => (kamHex(element.style.color) ? {} : false),
    },
  ],
});

function samoVSpisak({ doc, selection }: Transaction): boolean {
  const redove = izbraniRedove(doc, selection);

  return redove.length > 0 && redove.every((red) => nayBlizak(doc.resolve(red), 'listItem') > 0);
}

/**
 * Отстъпът на абзац и заглавие е 40 px на ниво. В списък бутоните влагат и вадят
 * точката, но останал отстъп се маха пръв: иначе няма с какво да се махне.
 */
export const Otstap = Extension.create({
  name: 'otstap',

  addGlobalAttributes() {
    return [
      {
        types: ['paragraph', 'heading'],
        attributes: {
          otstap: {
            default: 0,
            parseHTML: (element: HTMLElement) => {
              const nivo = parseInt(element.style.paddingLeft, 10) / STAPKA;

              return Number.isInteger(nivo) && nivo >= 1 && nivo <= NAY_MNOGO_NIVA ? nivo : 0;
            },
            renderHTML: ({ otstap }: { otstap?: number }) =>
              otstap ? { style: `padding-left: ${otstap * STAPKA}px` } : {},
          },
        },
      },
    ];
  },

  addCommands() {
    /** Казва дали е имало какво да се премести: от това бутонът знае, че е неактивен. */
    function premesti(tr: Transaction, s: number, dispatch: unknown): boolean {
      let ima = false;

      for (const red of izbraniRedove(tr.doc, tr.selection)) {
        const sega = Number(tr.doc.nodeAt(red)?.attrs['otstap'] ?? 0);
        const novo = Math.max(0, Math.min(NAY_MNOGO_NIVA, sega + s));

        if (novo !== sega) {
          ima = true;

          if (dispatch) {
            tr.setNodeAttribute(red, 'otstap', novo);
          }
        }
      }

      return ima;
    }

    return {
      otstapNavatre:
        () =>
        ({ tr, dispatch, commands }) =>
          samoVSpisak(tr) ? commands.sinkListItem('listItem') : premesti(tr, 1, dispatch),
      otstapNavan:
        () =>
        ({ tr, dispatch, commands }) =>
          premesti(tr, -1, dispatch) || (samoVSpisak(tr) && commands.liftListItem('listItem')),
      nulirayOtstap:
        () =>
        ({ tr, dispatch }) =>
          premesti(tr, -NAY_MNOGO_NIVA, dispatch),
    };
  },
});

/** Местата се сменят с всяка стъпка: старото място, видяно от сегашния документ. */
function sledStapkite(tr: Transaction) {
  const ot = tr.steps.length;

  return (poziciya: number) => tr.mapping.slice(ot).map(poziciya);
}

/**
 * Редовете излизат от всички списъци около тях, а цитатът остава. Излиза и онова, което
 * е след реда в същата точка: без първия си абзац тя не може да съществува.
 */
function izvadiOtSpisatsi(tr: Transaction, redove: number[]) {
  const sega = sledStapkite(tr);

  for (const red of redove) {
    for (;;) {
      const $red = tr.doc.resolve(sega(red));
      const d = nayBlizak($red, 'listItem');
      const obhvat = d ? new NodeRange($red, tr.doc.resolve($red.end(d)), d) : null;
      const kade = obhvat && liftTarget(obhvat);

      if (!obhvat || kade === null) {
        break;
      }

      tr.lift(obhvat, kade);
    }
  }
}

/** Допрените блокове от един вид, които изборът засяга, стават един. */
function slepiDoprenite(tr: Transaction, vid: string) {
  const { from, to } = tr.selection;
  const granitsi: number[] = [];

  tr.doc.descendants((vazel, poziciya, roditel, nomer) => {
    const predi = nomer > 0 ? roditel?.child(nomer - 1) : null;

    if (
      vazel.type.name === vid && predi?.type.name === vid
      && poziciya - predi.nodeSize <= to && poziciya + vazel.nodeSize >= from
    ) {
      granitsi.push(poziciya);
    }

    return !vazel.isTextblock;
  });

  for (const granitsa of granitsi.reverse()) {
    tr.join(granitsa);
  }
}

/**
 * Вградените команди гледат само началото на избора. При избор през абзац и списък те
 * подминават списъка или го влагат в първата точка, а от цитат вадят и самия цитат.
 */
export const Vidove = Extension.create({
  name: 'vidove',

  addCommands: () => ({
    smeniVida:
      (nivo) =>
      ({ tr, dispatch, state: { schema } }) => {
        const redove = izbraniRedove(tr.doc, tr.selection);
        const vid = schema.nodes[nivo > 0 ? 'heading' : 'paragraph'];

        if (redove.length === 0 || !vid) {
          return false;
        }

        if (dispatch) {
          // В точката заглавие не може да е първо, затова редът излиза от списъка.
          if (nivo > 0) {
            izvadiOtSpisatsi(tr, redove);
          }

          tr.setBlockType(tr.selection.from, tr.selection.to, vid, ({ attrs }) => {
            const { level: _, ...ostanaloto } = attrs;

            return nivo > 0 ? { ...ostanaloto, level: nivo } : ostanaloto;
          });
        }

        return true;
      },

    smeniSpisaka:
      (vid) =>
      ({ tr, dispatch, state: { schema } }) => {
        const redove = izbraniRedove(tr.doc, tr.selection);
        const { [vid]: spisak, listItem, paragraph } = schema.nodes;
        const spisakOkolo = (red: number) => {
          const $red = tr.doc.resolve(red);
          const d = nayBlizak($red, 'bulletList', 'orderedList');

          return d ? { vazel: $red.node(d), nachalo: $red.before(d) } : null;
        };

        if (redove.length === 0 || !spisak || !listItem || !paragraph) {
          return false;
        }

        // Списък може само там, където схемата го пуска: в клетка на таблица и във
        // въпроса на статията не може и иначе командата хвърля. При продукта
        // такива места няма и нищо не се сменя.
        const mozhe = redove.every((red) => {
          if (spisakOkolo(red)) {
            return true;
          }

          const $red = tr.doc.resolve(red);

          return $red.parent.canReplaceWith($red.index(), $red.index() + 1, spisak);
        });

        if (!mozhe) {
          return false;
        }

        if (!dispatch) {
          return true;
        }

        if (redove.every((red) => spisakOkolo(red)?.vazel.type === spisak)) {
          izvadiOtSpisatsi(tr, redove);

          return true;
        }

        const sega = sledStapkite(tr);

        for (const star of redove) {
          const red = sega(star);
          const okolo = spisakOkolo(red);
          const vazel = tr.doc.nodeAt(red);

          if (okolo) {
            tr.setNodeMarkup(okolo.nachalo, spisak);
          } else if (vazel) {
            // Отстъпът се нулира: в списък бутоните за него местят точката.
            tr.setNodeMarkup(red, paragraph, { ...vazel.attrs, otstap: 0 });
            tr.wrap(obhvatNa(tr.doc, red, red + vazel.nodeSize), [{ type: spisak }, { type: listItem }]);
          }
        }

        slepiDoprenite(tr, vid);

        return true;
      },

    smeniTsitata:
      () =>
      ({ tr, dispatch, state: { schema } }) => {
        const redove = izbraniRedove(tr.doc, tr.selection);
        const parvi = redove.at(0);
        const posleden = redove.at(-1);
        const { blockquote } = schema.nodes;

        if (parvi === undefined || posleden === undefined || !blockquote) {
          return false;
        }

        if (!dispatch) {
          return true;
        }

        // Блоковете в цитата, които държат избраното: при избрана точка това е
        // целият ѝ списък.
        const vTsitata = redove.map((red) => {
          const $red = tr.doc.resolve(red);
          const d = nayBlizak($red, 'blockquote');

          return d ? $red.before(d + 1) : null;
        });

        if (vTsitata.every((blok) => blok !== null)) {
          const sega = sledStapkite(tr);

          for (const star of new Set(vTsitata)) {
            const blok = sega(star);
            const obhvat = obhvatNa(tr.doc, blok, blok + (tr.doc.nodeAt(blok)?.nodeSize ?? 0));
            const kade = liftTarget(obhvat);

            if (kade !== null) {
              tr.lift(obhvat, kade);
            }
          }

          return true;
        }

        // Колоната на статията е като документа: цитатът се прави вътре в нея.
        // В схемата на продукта колона няма и условието е същото.
        const obhvat = tr.doc
          .resolve(parvi + 1)
          .blockRange(tr.doc.resolve(posleden + 1), ({ type }) =>
            type === schema.topNodeType || type === blockquote || type.name === 'kolona');

        for (const [ot, dokade] of obhvat ? bezTsitati(obhvat).reverse() : []) {
          tr.wrap(obhvatNa(tr.doc, ot, dokade), [{ type: blockquote }]);
        }

        slepiDoprenite(tr, 'blockquote');

        return true;
      },

    smeniPodravnyavaneto:
      (kam) =>
      ({ tr, dispatch }) => {
        const novo = podravnyavaneNaIzbranoto(tr) === kam ? null : kam;
        const redove = izbraniRedove(tr.doc, tr.selection);

        if (dispatch) {
          redove.forEach((red) => tr.setNodeAttribute(red, 'textAlign', novo));
        }

        return redove.length > 0;
      },
  }),
});

/** Цели съседни блокове, от началото на първия до края на последния. */
function obhvatNa(dokument: Vazel, ot: number, dokade: number): NodeRange {
  const $ot = dokument.resolve(ot);

  return new NodeRange($ot, dokument.resolve(dokade), $ot.depth);
}

/** Частите, които могат да влязат в цитат: без готовите цитати и без маркера. */
function bezTsitati({ parent, start, startIndex, endIndex }: NodeRange): [number, number][] {
  const chasti: [number, number][] = [];
  let poziciya = start;

  for (let i = startIndex; i < endIndex; i++) {
    const { type, nodeSize } = parent.child(i);
    const posledna = chasti.at(-1);

    if (type.isInGroup('block') && type.name !== 'blockquote') {
      if (posledna?.[1] === poziciya) {
        posledna[1] += nodeSize;
      } else {
        chasti.push([poziciya, poziciya + nodeSize]);
      }
    }

    poziciya += nodeSize;
  }

  return chasti;
}

/** Краят на най-външния блок с курсора: между два блока, никога вътре в списък или цитат. */
export function sledGornoto({ selection: { $to, to } }: EditorState): number {
  return $to.depth === 0 ? to : $to.after(1);
}

/**
 * Краят на блока с курсора, в който се вмъква нов: най-външният, а в колона на
 * статията — блокът в колоната. Снимка и линия, вмъкнати в колона, остават в
 * нея. В схемата на продукта колона няма и това е `sledGornoto`.
 */
export function sledBloka(state: EditorState): number {
  const { $to } = state.selection;
  const kolona = nayBlizak($to, 'kolona');

  if (kolona === 0) {
    return sledGornoto(state);
  }

  return $to.depth > kolona ? $to.after(kolona + 1) : state.selection.to;
}

/** Маркерът е само на най-горното ниво (`gorno` не е `block`) и е най-много един (Р197). */
export const Poveche = Node.create({
  name: 'poveche',
  group: 'gorno',
  atom: true,

  parseHTML: () => [{ tag: 'div[data-poveche]' }],
  renderHTML: () => ['div', { 'data-poveche': '' }],

  addCommands() {
    return {
      slozhiPoveche:
        () =>
        ({ state, tr, dispatch }) => {
          if (!dispatch) {
            return true;
          }

          // От колона маркерът отива след целия ред: той е само горе.
          const novo = sledGornoto(state);
          const stari: number[] = [];

          state.doc.forEach((vazel, poziciya) => {
            if (vazel.type === this.type) {
              stari.push(poziciya);
            }
          });

          tr.insert(novo, this.type.create());

          for (const star of stari.reverse()) {
            const tam = tr.mapping.map(star, star < novo ? -1 : 1);

            tr.delete(tam, tam + 1);
          }

          return true;
        },
    };
  },

  /** Поставен или написан в „Код“ втори маркер отпада: сървърът пази само първия. */
  addProseMirrorPlugins() {
    return [
      new Plugin({
        appendTransaction: (transaktsii, _predi, { doc, tr }) => {
          if (!transaktsii.some(({ docChanged }) => docChanged)) {
            return null;
          }

          const markeri: number[] = [];

          doc.forEach((vazel, poziciya) => {
            if (vazel.type === this.type) {
              markeri.push(poziciya);
            }
          });

          for (const izlishen of markeri.slice(1).reverse()) {
            tr.delete(izlishen, izlishen + 1);
          }

          return markeri.length > 1 ? tr : null;
        },
      }),
    ];
  },
});

/** Адресите, които пуска проверката за снимка на сървъра: наш път или сайт. */
export function dobarAdresNaSnimka(adres: string | null): boolean {
  return /^(https?:\/\/|\/)/i.test(adres ?? '');
}

/**
 * Снимка в текста (Р227): свой малък възел, без нов пакет. Схемата е точно
 * каквото `HtmlSanitizer` пази — `src` и `alt`, нищо друго; лош адрес не
 * влиза, както не би излязъл от записа. Вмъква се като блок след текущия,
 * като линията: снимка насред изречение не е изгледът на магазина.
 */
export const Snimka = Node.create({
  name: 'snimka',
  group: 'block',
  atom: true,

  addAttributes: () => ({
    src: {
      default: null,
      parseHTML: (element: HTMLElement) => element.getAttribute('src'),
    },
    alt: {
      default: '',
      parseHTML: (element: HTMLElement) => element.getAttribute('alt') ?? '',
    },
  }),

  parseHTML: () => [
    {
      tag: 'img[src]',
      getAttrs: (element) => (dobarAdresNaSnimka(element.getAttribute('src')) ? null : false),
    },
  ],

  renderHTML: ({ HTMLAttributes }) => ['img', HTMLAttributes],

  addCommands() {
    return {
      vmakniSnimka:
        (src, alt) =>
        ({ state, commands }) =>
          commands.insertContentAt(sledBloka(state), {
            type: this.name,
            attrs: { src, alt },
          }),
    };
  },
});

/** Вградената команда за линия изтрива избрания текст и реже абзаца под курсора. */
export const Liniya = Extension.create({
  name: 'liniya',

  addCommands: () => ({
    slozhiLiniya:
      () =>
      ({ state, commands }) =>
        commands.insertContentAt(sledBloka(state), { type: 'horizontalRule' }),
  }),
});

/**
 * Настройките на StarterKit за описанията. Статията ги взима същите и сменя само
 * нивата на заглавията (`statiya.ts`): едно място, за да не се разминат.
 */
export const NASTROYKI_NA_STARTER_KIT: Partial<StarterKitOptions> = {
  document: false,
  strike: false,
  orderedList: false,
  link: false,
  code: false,
  codeBlock: false,
  underline: false,

  // Празният абзац накрая е нужен само след линия и маркера, за да има къде да се пише.
  // След списък Ctrl+A го хваща и прави от него празна точка.
  trailingNode: { notAfter: ['heading', 'bulletList', 'orderedList', 'blockquote'] },
};

export const Zachertan = Strike.extend({ renderHTML: ({ HTMLAttributes }) => ['del', HTMLAttributes, 0] });

// Без `start` и `type`: сървърът ги маха. Затова и списък се започва само с „1. “:
// от „2019. “ в началото на реда годината би изчезнала.
export const NomeriranSpisak = OrderedList.extend({
  addAttributes: () => ({}),
  addInputRules() {
    return [wrappingInputRule({ find: /^1\.\s$/, type: this.type })];
  },
  addProseMirrorPlugins: () => [],
});

// Само `href`: `rel` слага сървърът, а с `target` записаното би било друг документ.
export const Vrazka = Link.extend({
  addAttributes: () => ({
    href: { default: null, parseHTML: (element: HTMLElement) => element.getAttribute('href') },
  }),
}).configure({
  openOnClick: false,
  autolink: false,
  linkOnPaste: false,
  HTMLAttributes: { target: null, rel: null, class: null },
  isAllowedUri: (adres) => dobarAdres(adres),
});

export const Podravnyavane = TextAlign.configure({
  types: ['heading', 'paragraph'],
  alignments: ['left', 'center', 'right'],
});

/** Редакторът на двете описания на продукта (Р196). Статията има свой списък. */
export const RAZSHIRENIYA = [
  StarterKit.configure(NASTROYKI_NA_STARTER_KIT),
  Document.extend({ content: '(block | gorno)+' }),
  Zachertan,
  NomeriranSpisak,
  Vrazka,
  Podravnyavane,
  SamoSCvyat,
  Cvyat,
  Otstap,
  Vidove,
  Poveche,
  Liniya,
  Snimka,
];
