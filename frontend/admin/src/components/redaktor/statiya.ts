import { Extension, Node } from '@tiptap/core';
import type { JSONContent } from '@tiptap/core';
import Document from '@tiptap/extension-document';
import { Fragment } from '@tiptap/pm/model';
import type { Node as Vazel } from '@tiptap/pm/model';
import { NodeSelection, Plugin, PluginKey, Selection, TextSelection } from '@tiptap/pm/state';
import type { EditorState, Transaction } from '@tiptap/pm/state';
import StarterKit from '@tiptap/starter-kit';
import { ReactNodeViewRenderer } from '@tiptap/react';

import { ButonIzgled, GaleriyaIzgled, ProduktIzgled, SnimkaIzgled, VideoIzgled } from './BlokoveIzgled';
import { nayBlizak } from './dokument';
import { dobarAdres } from './html';
import { PisaneSledBloka, Podskazka } from './pisane';
import { Kletka, Otgovor, Razgavane, RedNaTablitsa, Tablitsa, Vapros, ZaglavnaKletka } from './tablitsa';
import {
  Cvyat,
  dobarAdresNaSnimka,
  Liniya,
  NASTROYKI_NA_STARTER_KIT,
  NomeriranSpisak,
  Otstap,
  Podravnyavane,
  Poveche,
  SamoSCvyat,
  sledBloka,
  sledGornoto,
  Snimka,
  Vidove,
  Vrazka,
  Zachertan,
} from './razshireniya';
import { dobroVideo } from './videoAdres';

/*
 * Редакторът на статията (задача „Блог“, Етап 3): същият TipTap, надграден с
 * блокове. Редакторът на продукта е в `razshireniya.ts` и не се пипа.
 *
 * Трите групи: `block` са старите (абзац, заглавие, списъци, цитат, линия,
 * снимка), `blokove` са новите — в своя група, защото с `block` бутонът би
 * влязъл в цитат и в списък — а `gorno` (колоните и „Прочети повече“) стоят само
 * в документа. Колоната приема `block` и `blokove`.
 *
 * Изходът е точно договорът в 1.3: каквото се пише тук, `HtmlSanitizer.CleanBlog`
 * го пази буква по буква.
 */

export const RAZPREDELENIYA = ['50-50', '33-66', '66-33', '33-33-33', '25-50-25'] as const;

export type Razpredelenie = (typeof RAZPREDELENIYA)[number];

export const BROY_KOLONI: Record<Razpredelenie, 2 | 3> = {
  '50-50': 2,
  '33-66': 2,
  '66-33': 2,
  '33-33-33': 3,
  '25-50-25': 3,
};

export const GALERIYA_NAY_MALKO = 2;
export const GALERIYA_NAY_MNOGO = 12;

export interface SnimkaVGaleriyata {
  src: string;
  alt: string;
}

/** Каквото блоковете искат от страницата: прозорците са извън документа. */
export interface ZayavkaOtBlok {
  vid: 'snimki' | 'buton';
  pos: number;
}

export interface BlokoveStorage {
  /** Слага го слоят с блоковете (`BlokoveVStatiyata`). */
  poiskay: ((zayavka: ZayavkaOtBlok) => void) | null;
  /** Alt+F10 (4.1): фокусът в лентичката на блока; `false`, когато лентичка няма. */
  kamLentata: (() => boolean) | null;
  /** „/“ в празен абзац (4.1): менюто „+“ до реда; `pos` е мястото на знака. */
  naSlash: ((pos: number) => void) | null;
}

/** Размерът на снимката (4.3): празно е „Цяла“. */
export const SHIRINI_NA_SNIMKA = ['', '75', '50', '33'] as const;

/** Мястото на снимката (4.3): празно е „Вляво“. */
export const MESTA_NA_SNIMKA = ['', 'sreda', 'dyasno'] as const;

export type ShirinaNaSnimka = (typeof SHIRINI_NA_SNIMKA)[number];
export type MyastoNaSnimka = (typeof MESTA_NA_SNIMKA)[number];

/** Класовете на фигурата по договора (5.1): първо ширината, после мястото. */
export function klasoveNaSnimka(shirina: string, myasto: string): string {
  return ['snimka', shirina && `snimka--${shirina}`, myasto && `snimka--${myasto}`].filter(Boolean).join(' ');
}

/**
 * Може ли „/“ да отвори менюто (4.1): празен абзац направо в статията или в
 * колона. В клетка, във въпрос и в отговор, в списък и в цитат — не: там „/“ е знак.
 */
export function mozheSlash({ selection }: EditorState): boolean {
  const { $from, empty } = selection;

  if (!empty || !(selection instanceof TextSelection) || $from.depth < 1) {
    return false;
  }

  const roditel = $from.node($from.depth - 1).type.name;

  return $from.parent.type.name === 'paragraph'
    && $from.parent.content.size === 0
    && ($from.depth === 1 || roditel === 'kolona');
}

declare module '@tiptap/core' {
  interface Commands<ReturnType> {
    blokove: {
      /** Нов блок след текущия; колоните и маркерът — след целия ред. */
      vmakniBlok: (sadarzhanie: JSONContent) => ReturnType;
      premestiBlok: (pos: number, posoka: -1 | 1) => ReturnType;
      kopirayBlok: (pos: number) => ReturnType;
      iztriyBlok: (pos: number) => ReturnType;
      smeniRazpredelenieto: (pos: number, razpredelenie: Razpredelenie) => ReturnType;
    };
  }
}

/** Класът на реда с колони, без загуба: три колони с клас за две се изравняват с броя. */
function razpredelenieOt(element: HTMLElement): Razpredelenie {
  const broy = [...element.children].filter((dete) => dete.classList.contains('kolona')).length;
  const poznato = RAZPREDELENIYA.find((ime) => element.classList.contains(`koloni--${ime}`));

  if (poznato && BROY_KOLONI[poznato] === broy) {
    return poznato;
  }

  return broy >= 3 ? '33-33-33' : '50-50';
}

const Kolona = Node.create({
  name: 'kolona',
  content: '(block | blokove)+',
  isolating: true,
  defining: true,

  parseHTML: () => [{ tag: 'div.kolona' }],
  renderHTML: () => ['div', { class: 'kolona' }, 0],
});

const Koloni = Node.create({
  name: 'koloni',
  group: 'gorno',
  content: 'kolona{2,3}',
  isolating: true,
  defining: true,

  addAttributes: () => ({
    razpredelenie: {
      default: '50-50',
      parseHTML: (element: HTMLElement) => razpredelenieOt(element),
      renderHTML: () => ({}),
    },
  }),

  parseHTML: () => [{ tag: 'div.koloni', priority: 60 }],
  renderHTML: ({ node }) => ['div', { class: `koloni koloni--${String(node.attrs['razpredelenie'])}` }, 0],
});

/**
 * Класовете на `figure.snimka` по договора (5.1): `snimka`, после ширината, после
 * мястото — в този ред. Всичко друго е `null`: такава фигура пада и на сървъра.
 */
function razberiKlasovete(element: HTMLElement): { shirina: ShirinaNaSnimka; myasto: MyastoNaSnimka } | null {
  if (element.tagName !== 'FIGURE') {
    return { shirina: '', myasto: '' };
  }

  const klas = (element.getAttribute('class') ?? '').split(/\s+/).filter(Boolean).join(' ');

  for (const shirina of SHIRINI_NA_SNIMKA) {
    for (const myasto of MESTA_NA_SNIMKA) {
      if (klasoveNaSnimka(shirina, myasto) === klas) {
        return { shirina, myasto };
      }
    }
  }

  return null;
}

/**
 * Снимката на статията: старата, с надпис по избор. С надпис е
 * `figure.snimka`, без него — `img`, както в описанието на продукта.
 */
const SnimkaSNadpis = Snimka.extend({
  addAttributes: () => ({
    src: {
      default: null,
      parseHTML: (element: HTMLElement) =>
        (element.tagName === 'FIGURE' ? element.querySelector('img') : element)?.getAttribute('src') ?? null,
    },
    alt: {
      default: '',
      parseHTML: (element: HTMLElement) =>
        (element.tagName === 'FIGURE' ? element.querySelector('img') : element)?.getAttribute('alt') ?? '',
    },
    nadpis: {
      default: '',
      parseHTML: (element: HTMLElement) =>
        element.tagName === 'FIGURE' ? element.querySelector('figcaption')?.textContent ?? '' : '',
      renderHTML: () => ({}),
    },
    // Размерът и мястото (4.3) — от класовете на фигурата; без тях е „Цяла, Вляво“.
    shirina: {
      default: '',
      parseHTML: (element: HTMLElement) => razberiKlasovete(element)?.shirina ?? '',
      renderHTML: () => ({}),
    },
    myasto: {
      default: '',
      parseHTML: (element: HTMLElement) => razberiKlasovete(element)?.myasto ?? '',
      renderHTML: () => ({}),
    },
  }),

  parseHTML: () => [
    {
      // Непозната комбинация от класове пада и на сървъра: там остава само снимката.
      tag: 'figure.snimka',
      priority: 60,
      getAttrs: (element) =>
        dobarAdresNaSnimka(element.querySelector('img')?.getAttribute('src') ?? null) && razberiKlasovete(element)
          ? null
          : false,
    },
    {
      tag: 'img[src]',
      getAttrs: (element) => (dobarAdresNaSnimka(element.getAttribute('src')) ? null : false),
    },
  ],

  renderHTML: ({ node }) => {
    const snimka = ['img', { src: node.attrs['src'], alt: node.attrs['alt'] }] as const;
    const nadpis = String(node.attrs['nadpis'] ?? '');
    const shirina = String(node.attrs['shirina'] ?? '');
    const myasto = String(node.attrs['myasto'] ?? '');

    // „Цяла, Вляво“ без надпис е само `img`, както досега.
    if (!nadpis && !shirina && !myasto) {
      return snimka;
    }

    const klas = { class: klasoveNaSnimka(shirina, myasto) };

    return nadpis ? ['figure', klas, snimka, ['figcaption', {}, nadpis]] : ['figure', klas, snimka];
  },

  // „Снимка“ от „+“ и „Добавяне на файл“ (1.3): през `vmakniBlok` — празният
  // абзац, от който е поискана, е нейното място, вместо да остане над нея.
  addCommands() {
    return {
      vmakniSnimka:
        (src, alt) =>
        ({ commands }) =>
          commands.vmakniBlok({ type: this.name, attrs: { src, alt } }),
    };
  },

  addNodeView: () => ReactNodeViewRenderer(SnimkaIzgled),
});

/** Линията на статията (1.3): като всеки блок — на мястото на празния абзац. */
const LiniyaVStatiyata = Liniya.extend({
  addCommands: () => ({
    slozhiLiniya:
      () =>
      ({ commands }) =>
        commands.vmakniBlok({ type: 'horizontalRule' }),
  }),
});

/**
 * „Прочети повече“ на статията (1.3): старите маркери падат, новият застава на
 * мястото на празния абзац горе, иначе след целия ред — както при колоните.
 * Правилото „най-много един маркер“ (Р197) остава.
 */
const PovecheVStatiyata = Poveche.extend({
  addCommands() {
    return {
      slozhiPoveche:
        () =>
        ({ chain }) =>
          chain()
            .command(({ tr }) => {
              const stari: number[] = [];

              tr.doc.forEach((vazel, poziciya) => {
                if (vazel.type === this.type) {
                  stari.push(poziciya);
                }
              });

              for (const star of stari.reverse()) {
                tr.delete(star, star + 1);
              }

              return true;
            })
            .vmakniBlok({ type: this.name })
            .run(),
    };
  },
});

const Video = Node.create({
  name: 'video',
  group: 'blokove',
  atom: true,

  addAttributes: () => ({
    video: {
      default: null,
      parseHTML: (element: HTMLElement) => element.getAttribute('data-video'),
      renderHTML: () => ({}),
    },
    nadpis: {
      default: '',
      parseHTML: (element: HTMLElement) => element.querySelector('figcaption')?.textContent ?? '',
      renderHTML: () => ({}),
    },
  }),

  parseHTML: () => [
    {
      tag: 'figure.video',
      priority: 60,
      getAttrs: (element) => (dobroVideo(element.getAttribute('data-video')) ? null : false),
    },
  ],

  renderHTML: ({ node }) => {
    const nadpis = String(node.attrs['nadpis'] ?? '');
    const atributi = { class: 'video', 'data-video': node.attrs['video'] };

    return nadpis ? ['figure', atributi, ['figcaption', {}, nadpis]] : ['figure', atributi];
  },

  addNodeView: () => ReactNodeViewRenderer(VideoIzgled),
});

/**
 * Бутонът е абзац с клас. Правилото за разбор е с приоритет над 50: иначе абзацът
 * го прочита пръв и бутонът се записва като обикновена връзка (капан 2).
 */
const Buton = Node.create({
  name: 'buton',
  group: 'blokove',
  atom: true,

  addAttributes: () => ({
    tekst: {
      default: '',
      parseHTML: (element: HTMLElement) => element.textContent ?? '',
      renderHTML: () => ({}),
    },
    adres: {
      default: '',
      parseHTML: (element: HTMLElement) => {
        const adres = element.querySelector('a')?.getAttribute('href') ?? '';

        return dobarAdres(adres) ? adres : '';
      },
      renderHTML: () => ({}),
    },
  }),

  parseHTML: () => [{ tag: 'p.buton', priority: 60 }],

  renderHTML: ({ node }) => {
    const adres = String(node.attrs['adres'] ?? '');

    return ['p', { class: 'buton' }, ['a', adres ? { href: adres } : {}, String(node.attrs['tekst'] ?? '')]];
  },

  addNodeView: () => ReactNodeViewRenderer(ButonIzgled),
});

const Galeriya = Node.create({
  name: 'galeriya',
  group: 'blokove',
  atom: true,

  addAttributes: () => ({
    snimki: {
      default: [] as SnimkaVGaleriyata[],
      parseHTML: (element: HTMLElement): SnimkaVGaleriyata[] =>
        [...element.querySelectorAll('img')]
          .filter((snimka) => dobarAdresNaSnimka(snimka.getAttribute('src')))
          .map((snimka) => ({ src: snimka.getAttribute('src') ?? '', alt: snimka.getAttribute('alt') ?? '' }))
          .slice(0, GALERIYA_NAY_MNOGO),
      renderHTML: () => ({}),
    },
  }),

  parseHTML: () => [{ tag: 'div.galeriya', priority: 60 }],

  renderHTML: ({ node }) => [
    'div',
    { class: 'galeriya' },
    ...(node.attrs['snimki'] as SnimkaVGaleriyata[]).map(({ src, alt }) => ['img', { src, alt }]),
  ],

  addNodeView: () => ReactNodeViewRenderer(GaleriyaIzgled),
});

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** Продукт от магазина (решение 7): в текста стои само ид-то. */
const Produkt = Node.create({
  name: 'produkt',
  group: 'blokove',
  atom: true,

  addAttributes: () => ({
    id: {
      default: null,
      parseHTML: (element: HTMLElement) => element.getAttribute('data-produkt')?.toLowerCase() ?? null,
      renderHTML: () => ({}),
    },
  }),

  parseHTML: () => [
    {
      tag: 'div.produkt-blok',
      priority: 60,
      getAttrs: (element) => (GUID.test(element.getAttribute('data-produkt') ?? '') ? null : false),
    },
  ],

  renderHTML: ({ node }) => ['div', { class: 'produkt-blok', 'data-produkt': node.attrs['id'] }],

  addNodeView: () => ReactNodeViewRenderer(ProduktIzgled),
});

/** Селекция вътре в блока, който току-що е на `pos`: атомът — цял, текстът — в началото. */
function izberi(tr: Transaction, pos: number) {
  const vazel = tr.doc.nodeAt(pos);

  if (!vazel) {
    return;
  }

  tr.setSelection(
    vazel.isAtom ? NodeSelection.create(tr.doc, pos) : Selection.near(tr.doc.resolve(pos + 1)),
  );
}

/** Блокът с курсора: прякото дете на документа или на колона. */
export interface BlokNaKursora {
  pos: number;
  vazel: Vazel;
  vKolona: boolean;
  /** Редът с колони около блока, ако е в колона. */
  red: { pos: number; vazel: Vazel } | null;
}

export function blokNaKursora(state: EditorState): BlokNaKursora | null {
  const { selection } = state;
  const $ot = selection.$from;
  const kolona = nayBlizak($ot, 'kolona');

  if (kolona > 0) {
    const red = { pos: $ot.before(kolona - 1), vazel: $ot.node(kolona - 1) };

    if ($ot.depth > kolona) {
      return { pos: $ot.before(kolona + 1), vazel: $ot.node(kolona + 1), vKolona: true, red };
    }

    if (selection instanceof NodeSelection) {
      return { pos: selection.from, vazel: selection.node, vKolona: true, red };
    }

    return null;
  }

  if ($ot.depth >= 1) {
    return { pos: $ot.before(1), vazel: $ot.node(1), vKolona: false, red: null };
  }

  if (selection instanceof NodeSelection) {
    return { pos: selection.from, vazel: selection.node, vKolona: false, red: null };
  }

  return null;
}

/** Празен абзац — нищо не се губи, ако го замести новият блок. */
function prazenAbzats(vazel: Vazel): boolean {
  return vazel.type.name === 'paragraph' && vazel.content.size === 0;
}

const Blokove = Extension.create<Record<string, never>, BlokoveStorage>({
  name: 'blokove',

  addStorage: () => ({ poiskay: null, kamLentata: null, naSlash: null }),

  /**
   * „/“ и Alt+F10 (4.1). „/“ се хваща по знака, не по клавиша: на българската
   * подредба той е другаде. Знакът остава в текста — Esc затваря менюто и той е
   * написан; изборът на блок го маха.
   */
  addProseMirrorPlugins() {
    const storage = this.storage;

    return [
      new Plugin({
        key: new PluginKey('blokoveKlaviatura'),
        props: {
          handleTextInput: (view, ot, _do, tekst) => {
            if (tekst !== '/' || !storage.naSlash || !mozheSlash(view.state)) {
              return false;
            }

            view.dispatch(view.state.tr.insertText('/'));
            storage.naSlash(ot);

            return true;
          },

          handleKeyDown: (_view, event) =>
            event.altKey && event.key === 'F10' && !event.ctrlKey && !event.metaKey
              ? (storage.kamLentata?.() ?? false)
              : false,
        },
      }),
    ];
  },

  addCommands: () => ({
    vmakniBlok:
      (sadarzhanie) =>
      ({ state, tr, dispatch }) => {
        const vazel = state.schema.nodeFromJSON(sadarzhanie);
        const gorno = vazel.type.name === 'koloni' || vazel.type.name === 'poveche';
        const blok = blokNaKursora(state);

        // Празният абзац, от който е отворен „+“, е мястото на новия блок.
        if (blok && prazenAbzats(blok.vazel) && !prazenAbzats(vazel) && (!gorno || !blok.vKolona)) {
          if (dispatch) {
            tr.replaceWith(blok.pos, blok.pos + blok.vazel.nodeSize, vazel);
            izberi(tr, blok.pos);
            tr.scrollIntoView();
          }

          return true;
        }

        const kade = gorno ? sledGornoto(state) : sledBloka(state);

        if (dispatch) {
          tr.insert(kade, vazel);
          izberi(tr, kade);
          tr.scrollIntoView();
        }

        return true;
      },

    premestiBlok:
      (pos, posoka) =>
      ({ state, tr, dispatch }) => {
        const $pos = state.doc.resolve(pos);
        const roditel = $pos.parent;
        const nomer = $pos.index();
        const vazel = roditel.maybeChild(nomer);
        const drug = roditel.maybeChild(nomer + posoka);

        if (!vazel || !drug) {
          return false;
        }

        if (dispatch) {
          const otmestvane = Math.max(0, Math.min(state.selection.from - pos, vazel.nodeSize - 1));
          const nachalo = posoka < 0 ? pos - drug.nodeSize : pos;
          const kray = posoka < 0 ? pos + vazel.nodeSize : pos + vazel.nodeSize + drug.nodeSize;
          const novPos = posoka < 0 ? nachalo : pos + drug.nodeSize;

          tr.replaceWith(nachalo, kray, posoka < 0 ? [vazel, drug] : [drug, vazel]);

          if (state.selection instanceof NodeSelection || vazel.isAtom) {
            izberi(tr, novPos);
          } else {
            tr.setSelection(TextSelection.near(tr.doc.resolve(novPos + Math.max(1, otmestvane))));
          }

          tr.scrollIntoView();
        }

        return true;
      },

    kopirayBlok:
      (pos) =>
      ({ state, tr, dispatch }) => {
        const vazel = state.doc.nodeAt(pos);

        if (!vazel) {
          return false;
        }

        if (dispatch) {
          tr.insert(pos + vazel.nodeSize, vazel.copy(vazel.content));
          izberi(tr, pos + vazel.nodeSize);
          tr.scrollIntoView();
        }

        return true;
      },

    iztriyBlok:
      (pos) =>
      ({ state, tr, dispatch }) => {
        const vazel = state.doc.nodeAt(pos);
        const roditel = state.doc.resolve(pos).parent;

        if (!vazel) {
          return false;
        }

        if (dispatch) {
          // Документът и колоната не остават празни: на мястото на последния блок
          // застава празен абзац, в който да се пише.
          if (roditel.childCount === 1) {
            tr.replaceWith(pos, pos + vazel.nodeSize, state.schema.nodes['paragraph']!.create());
          } else {
            tr.delete(pos, pos + vazel.nodeSize);
          }

          tr.setSelection(Selection.near(tr.doc.resolve(Math.min(pos, tr.doc.content.size))));
          tr.scrollIntoView();
        }

        return true;
      },

    smeniRazpredelenieto:
      (pos, razpredelenie) =>
      ({ state, tr, dispatch }) => {
        const red = state.doc.nodeAt(pos);
        const { kolona, koloni, paragraph } = state.schema.nodes;

        if (!red || red.type !== koloni || !kolona || !paragraph) {
          return false;
        }

        if (dispatch) {
          const broy = BROY_KOLONI[razpredelenie];
          const stari: Vazel[] = [];

          red.forEach((dete) => stari.push(dete));

          // По-малко колони: излишните се долепват към последната, нищо не се губи.
          const novi = stari.slice(0, broy).map((dete, nomer) =>
            nomer === broy - 1 && stari.length > broy
              ? kolona.create(
                  null,
                  stari.slice(broy - 1).reduce<Fragment>((sbor, izlishna) => sbor.append(izlishna.content), Fragment.empty),
                )
              : dete);

          while (novi.length < broy) {
            novi.push(kolona.create(null, paragraph.create()));
          }

          tr.replaceWith(pos, pos + red.nodeSize, koloni.create({ razpredelenie }, novi));
          tr.setSelection(Selection.near(tr.doc.resolve(pos + 2)));
          tr.scrollIntoView();
        }

        return true;
      },
  }),
});

/** Празен ред с колони: всяка с празен абзац, курсорът — в първата. */
export function noviKoloni(razpredelenie: Razpredelenie): JSONContent {
  return {
    type: 'koloni',
    attrs: { razpredelenie },
    content: Array.from({ length: BROY_KOLONI[razpredelenie] }, () => ({
      type: 'kolona',
      content: [{ type: 'paragraph' }],
    })),
  };
}

/** Редакторът на статията. Заглавията са от 2 до 6: заглавие 1 е заглавието на статията. */
export const RAZSHIRENIYA_STATIYA = [
  StarterKit.configure({ ...NASTROYKI_NA_STARTER_KIT, heading: { levels: [2, 3, 4, 5, 6] } }),
  Document.extend({ content: '(block | blokove | gorno)+' }),
  Zachertan,
  NomeriranSpisak,
  Vrazka,
  Podravnyavane,
  SamoSCvyat,
  Cvyat,
  Otstap,
  Vidove,
  PovecheVStatiyata,
  LiniyaVStatiyata,
  SnimkaSNadpis,
  Kolona,
  Koloni,
  Video,
  Buton,
  Galeriya,
  Produkt,
  Tablitsa,
  RedNaTablitsa,
  Kletka,
  ZaglavnaKletka,
  Razgavane,
  Vapros,
  Otgovor,
  Blokove,
  PisaneSledBloka,
  Podskazka,
];
