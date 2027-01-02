import { callOrReturn, getExtensionField, Node } from '@tiptap/core';
import type { JSONContent, ParentConfig } from '@tiptap/core';
import type { Node as Vazel } from '@tiptap/pm/model';
import { Plugin, PluginKey, Selection } from '@tiptap/pm/state';
import type { EditorState } from '@tiptap/pm/state';
import {
  addColumnAfter,
  addColumnBefore,
  addRowAfter,
  addRowBefore,
  deleteColumn,
  deleteRow,
  goToNextCell,
  isInTable,
  selectedRect,
  tableEditing,
  toggleHeader,
} from '@tiptap/pm/tables';

import { nayBlizak } from './dokument';

/*
 * Таблицата и „Въпрос с отговор“ на статията (довършване, Етап 5). Само в
 * статията: редакторът на продукта не ги зарежда (решение 4).
 *
 * Таблицата е проста (решение 6): без сливане на клетки, без ширини, без
 * цветове; в клетка — само абзаци. Редовете и колоните са командите на
 * `@tiptap/pm/tables` (пряката зависимост `@tiptap/pm`).
 */

declare module '@tiptap/core' {
  interface NodeConfig<Options, Storage> {
    /** Ролята за `@tiptap/pm/tables`: `table`, `row`, `cell`, `header_cell`. */
    tableRole?:
      | string
      | ((this: {
          name: string;
          options: Options;
          storage: Storage;
          parent: ParentConfig<NodeConfig<Options, Storage>>['tableRole'];
        }) => string);
  }

  interface Commands<ReturnType> {
    tablitsa: {
      redOtgore: () => ReturnType;
      redOtdolu: () => ReturnType;
      kolonaOtlyavo: () => ReturnType;
      kolonaOtdyasno: () => ReturnType;
      iztriyReda: () => ReturnType;
      iztriyKolonata: () => ReturnType;
      /** Заглавният ред е винаги първият: `toggleHeaderRow` обръща реда с курсора. */
      zaglavenRed: () => ReturnType;
    };
  }
}

/**
 * Атрибутите, които `@tiptap/pm/tables` иска от всяка клетка, и когато не се
 * ползват: със стойностите по подразбиране и без изход (сливане и ширини няма).
 */
const ATRIBUTI_NA_KLETKA = {
  colspan: { default: 1, parseHTML: () => 1, renderHTML: () => ({}) },
  rowspan: { default: 1, parseHTML: () => 1, renderHTML: () => ({}) },
  colwidth: { default: null, parseHTML: () => null, renderHTML: () => ({}) },
};

export const Tablitsa = Node.create({
  name: 'table',
  group: 'blokove',
  content: 'tableRow+',
  tableRole: 'table',
  isolating: true,

  parseHTML: () => [{ tag: 'table' }],
  renderHTML: () => ['table', { class: 'tablitsa' }, ['tbody', 0]],

  // Ролята влиза в схемата: по нея `@tiptap/pm/tables` познава възлите.
  extendNodeSchema(extension) {
    const context = { name: extension.name, options: extension.options, storage: extension.storage };

    return { tableRole: callOrReturn(getExtensionField(extension, 'tableRole', context)) };
  },

  addCommands: () => ({
    redOtgore: () => ({ state, dispatch }) => addRowBefore(state, dispatch),
    redOtdolu: () => ({ state, dispatch }) => addRowAfter(state, dispatch),
    kolonaOtlyavo: () => ({ state, dispatch }) => addColumnBefore(state, dispatch),
    kolonaOtdyasno: () => ({ state, dispatch }) => addColumnAfter(state, dispatch),

    // `deleteRow` и `deleteColumn` казват „може“ и при единствен ред или колона,
    // а не правят нищо: тогава командата е неуспешна.
    iztriyReda: () => ({ state, dispatch }) => (razmerNaTablitsata(state)?.redove ?? 0) > 1 && deleteRow(state, dispatch),
    iztriyKolonata: () => ({ state, dispatch }) =>
      (razmerNaTablitsata(state)?.koloni ?? 0) > 1 && deleteColumn(state, dispatch),
    zaglavenRed: () => ({ state, dispatch }) => isInTable(state) && toggleHeader('row')(state, dispatch),
  }),

  // Tab минава в следващата клетка, а от последната добавя ред; Shift+Tab връща.
  addKeyboardShortcuts() {
    return {
      Tab: () => {
        if (this.editor.commands.command(({ state, dispatch }) => goToNextCell(1)(state, dispatch))) {
          return true;
        }

        if (!isInTable(this.editor.state)) {
          return false;
        }

        return this.editor
          .chain()
          .redOtdolu()
          .command(({ state, dispatch }) => goToNextCell(1)(state, dispatch))
          .run();
      },
      // От първата клетка Shift+Tab излиза от полето: иначе клавиатурата остава в капан.
      'Shift-Tab': () => this.editor.commands.command(({ state, dispatch }) => goToNextCell(-1)(state, dispatch)),
    };
  },

  // Избраните с мишка клетки се виждат (`selectedCell`), Delete чисти текста им.
  addProseMirrorPlugins: () => [tableEditing({ allowTableNodeSelection: false })],
});

export const RedNaTablitsa = Node.create({
  name: 'tableRow',
  content: '(tableCell | tableHeader)*',
  tableRole: 'row',

  parseHTML: () => [{ tag: 'tr' }],
  renderHTML: () => ['tr', 0],
});

export const Kletka = Node.create({
  name: 'tableCell',
  content: 'paragraph+',
  tableRole: 'cell',
  isolating: true,

  addAttributes: () => ATRIBUTI_NA_KLETKA,
  parseHTML: () => [{ tag: 'td' }],
  renderHTML: () => ['td', 0],
});

export const ZaglavnaKletka = Node.create({
  name: 'tableHeader',
  content: 'paragraph+',
  tableRole: 'header_cell',
  isolating: true,

  addAttributes: () => ATRIBUTI_NA_KLETKA,
  parseHTML: () => [{ tag: 'th' }],
  renderHTML: () => ['th', 0],
});

/** Нова таблица 3×3 със заглавен ред; курсорът отива в първата клетка. */
export function novaTablitsa(): JSONContent {
  const kletka = (vid: 'tableHeader' | 'tableCell') => ({ type: vid, content: [{ type: 'paragraph' }] });
  const red = (vid: 'tableHeader' | 'tableCell') => ({ type: 'tableRow', content: [kletka(vid), kletka(vid), kletka(vid)] });

  return { type: 'table', content: [red('tableHeader'), red('tableCell'), red('tableCell')] };
}

/** Редовете и колоните на таблицата с курсора, или `null` извън таблица. */
export function razmerNaTablitsata(state: EditorState): { redove: number; koloni: number; zaglavenRed: boolean } | null {
  if (!isInTable(state)) {
    return null;
  }

  const { map, table } = selectedRect(state);
  const parviRed = table.firstChild;
  let zaglaven = parviRed !== null && parviRed.childCount > 0;

  parviRed?.forEach((kletka: Vazel) => {
    zaglaven &&= kletka.type.name === 'tableHeader';
  });

  return { redove: map.height, koloni: map.width, zaglavenRed: zaglaven };
}

// --- „Въпрос с отговор“ ----------------------------------------------------------

export const PODSKAZKA_ZA_VAPROSA = 'Напиши въпроса';

/**
 * `<details>` (решение 7): разгъва се и без JavaScript. В полето се рисува като
 * `div` (`addNodeView`) — истинският `details` се затваря при цъкане, а в
 * редактора отговорът е винаги отворен; записът остава по договора.
 */
export const Razgavane = Node.create({
  name: 'razgavane',
  group: 'blokove',
  content: 'vapros otgovor',
  isolating: true,
  defining: true,

  parseHTML: () => [{ tag: 'details', priority: 60 }],
  renderHTML: () => ['details', { class: 'razgavane' }, 0],

  addNodeView: () => () => {
    const dom = document.createElement('div');

    dom.className = 'razgavane';

    return { dom, contentDOM: dom };
  },
});

/**
 * Въпросът: един ред чист текст — без форматиране и без нов ред. Enter (и
 * Shift+Enter) минава в отговора.
 */
export const Vapros = Node.create({
  name: 'vapros',
  content: 'text*',
  marks: '',
  defining: true,

  parseHTML: () => [{ tag: 'summary' }],
  renderHTML: () => ['summary', 0],

  addNodeView: () => ({ node }) => {
    const dom = document.createElement('div');
    const podskazka = (vazel: Vazel) => {
      if (vazel.content.size === 0) {
        dom.setAttribute('data-podskazka', PODSKAZKA_ZA_VAPROSA);
      } else {
        dom.removeAttribute('data-podskazka');
      }
    };

    dom.className = 'razgavane__vapros';
    podskazka(node);

    return {
      dom,
      contentDOM: dom,
      update: (nov) => {
        if (nov.type.name !== 'vapros') {
          return false;
        }

        podskazka(nov);

        return true;
      },
    };
  },

  addKeyboardShortcuts() {
    const vOtgovora = () => {
      const { $from } = this.editor.state.selection;
      const d = nayBlizak($from, 'vapros');

      if (d === 0) {
        return false;
      }

      // Началото на отговора: след въпроса, в първия му абзац или точка.
      const sledVaprosa = $from.after(d);

      return this.editor.commands.command(({ tr }) => {
        tr.setSelection(Selection.near(tr.doc.resolve(sledVaprosa + 1)));

        return true;
      });
    };

    return { Enter: vOtgovora, 'Shift-Enter': vOtgovora };
  },
});

/**
 * Отговорът: абзаци и списъци, с форматиране и връзки. Без заглавие — то би
 * пратило „Съдържание на статията“ към затворен отговор.
 */
export const Otgovor = Node.create({
  name: 'otgovor',
  content: '(paragraph | bulletList | orderedList)+',
  defining: true,

  parseHTML: () => [{ tag: 'div.razgavane__tyalo', priority: 60 }],
  renderHTML: () => ['div', { class: 'razgavane__tyalo' }, 0],

  /**
   * Точката на списък приема и други блокове (`paragraph block*`): през „## “,
   * поставяне или „Код“ в отговора би влязло заглавие или цитат (прегледът).
   * Заглавието става абзац със същото подравняване, цитатът пада, текстът му остава.
   */
  addProseMirrorPlugins() {
    return [
      new Plugin({
        key: new PluginKey('samoAbzatsiVOtgovora'),
        appendTransaction: (transaktsii, _predi, { doc, schema, tr }) => {
          const abzats = schema.nodes['paragraph'];

          if (!abzats || !transaktsii.some(({ docChanged }) => docChanged)) {
            return null;
          }

          const zaglaviya: { pos: number; vazel: Vazel }[] = [];
          const tsitati: { pos: number; vazel: Vazel }[] = [];

          doc.descendants((vazel, pos) => {
            if (vazel.type.name !== 'otgovor') {
              return true;
            }

            vazel.descendants((vatre, otmestvane) => {
              const myasto = pos + 1 + otmestvane;

              if (vatre.type.name === 'heading') {
                zaglaviya.push({ pos: myasto, vazel: vatre });
              } else if (vatre.type.name === 'blockquote') {
                tsitati.push({ pos: myasto, vazel: vatre });

                return false;
              }

              return true;
            });

            return false;
          });

          for (const { pos, vazel } of zaglaviya) {
            const { level: _, ...ostanaloto } = vazel.attrs;

            tr.setNodeMarkup(pos, abzats, ostanaloto);
          }

          // Отзад напред: по-ранните места не се местят.
          for (const { pos, vazel } of tsitati.reverse()) {
            tr.replaceWith(tr.mapping.map(pos), tr.mapping.map(pos + vazel.nodeSize), vazel.content);
          }

          return tr.docChanged ? tr : null;
        },
      }),
    ];
  },
});

/** Нов „Въпрос с отговор“: курсорът е във въпроса. */
export function novoRazgavane(): JSONContent {
  return {
    type: 'razgavane',
    content: [{ type: 'vapros' }, { type: 'otgovor', content: [{ type: 'paragraph' }] }],
  };
}

/**
 * Къде е курсорът — за бутоните на лентата горе (капан 2): в клетка и във
 * въпрос списъци, цитат, заглавие и отстъп нямат смисъл; в отговор — цитат и
 * заглавие.
 */
export function kontejnerNaKursora(state: EditorState): 'kletka' | 'vapros' | 'otgovor' | null {
  const { $from } = state.selection;

  if (nayBlizak($from, 'vapros') > 0) {
    return 'vapros';
  }

  if (nayBlizak($from, 'tableCell', 'tableHeader') > 0) {
    return 'kletka';
  }

  return nayBlizak($from, 'otgovor') > 0 ? 'otgovor' : null;
}
