import { Extension } from '@tiptap/core';
import type { Slice } from '@tiptap/pm/model';
import { NodeSelection, Plugin, PluginKey, TextSelection } from '@tiptap/pm/state';
import type { EditorState, Transaction } from '@tiptap/pm/state';
import { Decoration, DecorationSet } from '@tiptap/pm/view';
import type { EditorView } from '@tiptap/pm/view';

/*
 * Писането при избран блок и подсказката в празната статия (задача „Блог
 * публикации — довършване“, Етап 1). Само в статията: редакторът на продукта
 * не зарежда тези разширения.
 */

/** Текстът в празния първи абзац. Украса е: не влиза в документа, в изхода и в думите. */
export const PODSKAZKA = 'Пиши тук или натисни „/“ за блок';

/** Избран ли е цял блок (снимка, видео, галерия, бутон, продукт, линия, ред с колони). */
function izbranBlok({ selection }: EditorState): boolean {
  return selection instanceof NodeSelection && selection.node.isBlock;
}

/**
 * Празен абзац точно след избрания блок, с курсора в него. `null`, когато там
 * абзац не може да стои (избрана колона): тогава не се прави нищо — писането
 * никога не трие блок (решение 3).
 */
function abzatsSledBloka(state: EditorState): Transaction | null {
  const { selection, schema } = state;
  const abzats = schema.nodes['paragraph'];
  const { $to } = selection;

  if (!abzats || !$to.parent.canReplaceWith($to.index(), $to.index(), abzats)) {
    return null;
  }

  const tr = state.tr.insert(selection.to, abzats.create());

  return tr.setSelection(TextSelection.create(tr.doc, selection.to + 1));
}

/** Правилото на StarterKit за хоризонтална линия (`@tiptap/extension-horizontal-rule`). */
const PRAVILO_ZA_LINIYA = /^(?:---|—-|___\s|\*\*\*\s)$/;

/** Текстът пред курсора плюс написаното би станал линия там, където линия не може. */
function liniyaNeMozhe(state: EditorState, ot: number, tekst: string): boolean {
  const $ot = state.doc.resolve(ot);
  const vKontejner = [...Array($ot.depth + 1).keys()]
    .some((d) => ['tableCell', 'tableHeader', 'vapros', 'otgovor'].includes($ot.node(d).type.name));

  return vKontejner
    && PRAVILO_ZA_LINIYA.test($ot.parent.textBetween(0, $ot.parentOffset, undefined, '\ufffc') + tekst);
}

/** Написаното отива в нов абзац след избрания блок. */
function napishiSledBloka(view: EditorView, tekst: string) {
  const tr = abzatsSledBloka(view.state);

  if (tr) {
    view.dispatch((tekst ? tr.insertText(tekst) : tr).scrollIntoView());
  }
}

/**
 * Събитието е от самото поле, не от поле в блока („Надпис (по избор)“): онова
 * се пуска непроменено.
 */
function otPoleto(view: EditorView, event: Event): boolean {
  const cel = event.target;

  return cel === view.dom
    || (cel instanceof HTMLElement && view.dom.contains(cel) && cel.closest('input, textarea, select, button') === null);
}

/**
 * Писане, Enter и поставяне при избран блок (1.1, 1.2). Вграденото поведение
 * заменя избрания възел с написаното — видеото изчезва, а съседните абзаци се
 * сливат; Enter при първия блок на документа слага новия абзац над него.
 *
 * `handleTextInput` хваща клавишите, но вмъкнатият текст (телефон, емоджи,
 * диктовка) минава покрай него: затова и `beforeinput`.
 */
export const PisaneSledBloka = Extension.create({
  name: 'pisaneSledBloka',

  // Преди клавишните комбинации на TipTap: иначе Enter при избран блок стига
  // до `createParagraphNear` и абзацът е над първия блок.
  priority: 1000,

  addProseMirrorPlugins() {
    return [
      new Plugin({
        key: new PluginKey('pisaneSledBloka'),
        props: {
          handleTextInput: (view, ot, doKade, tekst) => {
            // „---“ в клетка, въпрос и отговор остава текст (5.2, капан 2): там
            // линия не може, а правилото за нея би изяло написаното.
            if (liniyaNeMozhe(view.state, ot, tekst)) {
              view.dispatch(view.state.tr.insertText(tekst, ot, doKade));

              return true;
            }

            if (!izbranBlok(view.state)) {
              return false;
            }

            napishiSledBloka(view, tekst);

            return true;
          },

          handleKeyDown: (view, event) => {
            if (
              event.key !== 'Enter'
              || event.ctrlKey || event.metaKey || event.altKey || event.isComposing
              || !izbranBlok(view.state)
              || !otPoleto(view, event)
            ) {
              return false;
            }

            napishiSledBloka(view, '');

            return true;
          },

          handlePaste: (view, _event, otrezak: Slice) => {
            if (!izbranBlok(view.state)) {
              return false;
            }

            const tr = abzatsSledBloka(view.state);

            if (tr) {
              view.dispatch(tr.replaceSelection(otrezak).scrollIntoView().setMeta('uiEvent', 'paste'));
            }

            return true;
          },

          handleDOMEvents: {
            beforeinput: (view, event) => {
              const vhod = event as InputEvent;

              if (!vhod.inputType.startsWith('insertText') || !izbranBlok(view.state) || !otPoleto(view, vhod)) {
                return false;
              }

              vhod.preventDefault();
              napishiSledBloka(view, vhod.data ?? '');

              return true;
            },
          },
        },
      }),
    ];
  },
});

/**
 * Подсказката в празната статия (1.4): украса на единствения празен абзац, с
 * текста в `data-podskazka`; стилът я рисува в `::before`.
 */
export const Podskazka = Extension.create({
  name: 'podskazka',

  addProseMirrorPlugins() {
    return [
      new Plugin({
        key: new PluginKey('podskazka'),
        props: {
          decorations: ({ doc }) => {
            const parvo = doc.firstChild;

            if (doc.childCount !== 1 || parvo?.type.name !== 'paragraph' || parvo.content.size > 0) {
              return null;
            }

            return DecorationSet.create(doc, [
              Decoration.node(0, parvo.nodeSize, { class: 'prazna-statiya', 'data-podskazka': PODSKAZKA }),
            ]);
          },
        },
      }),
    ];
  },
});
