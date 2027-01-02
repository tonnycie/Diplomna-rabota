import { useEffect, useLayoutEffect, useMemo, useState } from 'react';
import type { ChainedCommands, Editor } from '@tiptap/core';
import { closeHistory } from '@tiptap/pm/history';
import type { EditorView } from '@tiptap/pm/view';
import { EditorContent, useEditor, useEditorState } from '@tiptap/react';

import '@shared/styles/tekst-html.css';
import { eDokument } from '../api/media';
import type { MediaListItem } from '../api/media';
import { OCHERTANIYA } from './EtiketVMenyuto';
import { Ikona } from './Ikona';
import { ProzorecZaFaylove } from './ProzorecZaFaylove';
import {
  broyDumi,
  ednakvi,
  patDoKursora,
  podravnyavaneNaIzbranoto,
  razcheti,
  spisakNaIzbranoto,
  vidNaIzbranoto,
  vTsitat,
} from './redaktor/dokument';
import { BlokoveVStatiyata } from './redaktor/BlokoveVStatiyata';
import {
  chistoPostavyane,
  chistoPostavyaneZaStatiya,
  naRedove,
  otRedaktora,
  vRedaktora,
} from './redaktor/html';
import { KutiyaVrazka } from './redaktor/KutiyaVrazka';
import { KutiyaZnatsi } from './redaktor/KutiyaZnatsi';
import { Palitra } from './redaktor/Palitra';
import { ProzorcheVrazka, useVrazkaPodMishkata } from './redaktor/ProzorcheVrazka';
import { RAZSHIRENIYA } from './redaktor/razshireniya';
import { RAZSHIRENIYA_STATIYA } from './redaktor/statiya';
import { kontejnerNaKursora } from './redaktor/tablitsa';
import '@shared/styles/statiya.css';
import './templates/FormPage.css';
import './VizualenRedaktor.css';
import './redaktor/Statiya.css';

interface ToolbarButton {
  key: string;
  label: string;
  path: string;
  /** Без нея бутонът отваря прозорец или целия екран. */
  command?: (chain: ChainedCommands) => ChainedCommands;
}

/* Всички бутони са на един ред. „Цвят на текста“ е отделен компонент и стои между
   двете части. */
const PREDI_CVETA: ToolbarButton[] = [
  {
    key: 'bold',
    label: 'Удебелен',
    path: 'M7 5h6a3.5 3.5 0 0 1 0 7H7zM7 12h7a3.5 3.5 0 0 1 0 7H7z',
    command: (chain) => chain.toggleBold(),
  },
  {
    key: 'italic',
    label: 'Наклонен',
    path: 'M10 5h8M6 19h8M14 5l-4 14',
    command: (chain) => chain.toggleItalic(),
  },
  {
    key: 'bulletList',
    label: 'Списък с точки',
    path: 'M9 6h11M9 12h11M9 18h11M4.5 6h.01M4.5 12h.01M4.5 18h.01',
    command: (chain) => chain.smeniSpisaka('bulletList'),
  },
  {
    key: 'orderedList',
    label: 'Номериран списък',
    path:
      'M10 6h10M10 12h10M10 18h10M4 4.5l1.5-.8v4.6M3.8 11.2c.6-1.2 2.7-.9 2.7.4 0 1-2.6 1.6-2.7 2.9h2.8'
      + 'M3.8 17h2.6l-1.5 1.5c1.9-.1 2 2.2.2 2.2-.6 0-1.1-.2-1.4-.6',
    command: (chain) => chain.smeniSpisaka('orderedList'),
  },
  {
    key: 'blockquote',
    label: 'Цитат',
    path: 'M4.5 17.5c2.6-.8 4.5-3 4.5-6V7H4.5v5H9M14.5 17.5c2.6-.8 4.5-3 4.5-6V7h-4.5v5H19',
    command: (chain) => chain.smeniTsitata(),
  },
  {
    key: 'left',
    label: 'Подравняване вляво',
    path: 'M4 6h16M4 10h10M4 14h16M4 18h10',
    command: (chain) => chain.smeniPodravnyavaneto('left'),
  },
  {
    key: 'center',
    label: 'Подравняване в средата',
    path: 'M4 6h16M7 10h10M4 14h16M7 18h10',
    command: (chain) => chain.smeniPodravnyavaneto('center'),
  },
  {
    key: 'right',
    label: 'Подравняване вдясно',
    path: 'M4 6h16M10 10h10M4 14h16M10 18h10',
    command: (chain) => chain.smeniPodravnyavaneto('right'),
  },
  {
    key: 'link',
    label: 'Връзка',
    path:
      'M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1'
      + 'M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1',
  },
  {
    key: 'more',
    label: 'Прочети повече',
    path: 'M5 4v4h14V4M5 20v-4h14v4M3 12h3M9 12h2M13 12h2M18 12h3',
    command: (chain) => chain.slozhiPoveche(),
  },
  {
    key: 'strike',
    label: 'Зачертан',
    path:
      'M4.5 12h15M16 7.6C15.4 5.9 14 5 12 5 9.6 5 8 6.2 8 8c0 .8.3 1.5.9 2'
      + 'M8 16c.5 1.9 2 3 4.2 3 2.3 0 3.8-1.2 3.8-3 0-.6-.1-1-.4-1.4',
    command: (chain) => chain.toggleStrike(),
  },
  {
    key: 'line',
    label: 'Хоризонтална линия',
    path: 'M4 12h16',
    command: (chain) => chain.slozhiLiniya(),
  },
];

const SLED_CVETA: ToolbarButton[] = [
  {
    key: 'clear',
    label: 'Изчистване на форматирането',
    path: 'M14.5 4.5l5 5-9.5 9.5H7l-3-3a1.4 1.4 0 0 1 0-2zM9 10l5.5 5.5',

    // Заглавието, списъкът и връзката са съдържание, не вид, и остават.
    command: (chain) =>
      chain
        .unsetBold()
        .unsetItalic()
        .unsetStrike()
        .unsetMark('textStyle')
        .unsetTextAlign()
        .nulirayOtstap(),
  },
  {
    key: 'characters',
    label: 'Специален знак',
    path: 'M5 19h4.5v-2.5a6 6 0 1 1 5 0V19H19',
  },
  {
    key: 'outdent',
    label: 'Намаляване на отстъпа',
    path: 'M4 5h16M11 10h9M11 14h9M4 19h16M7.5 9.5l-3 2.5 3 2.5',
    command: (chain) => chain.otstapNavan(),
  },
  {
    key: 'indent',
    label: 'Увеличаване на отстъпа',
    path: 'M4 5h16M11 10h9M11 14h9M4 19h16M4.5 9.5l3 2.5-3 2.5',
    command: (chain) => chain.otstapNavatre(),
  },
  {
    key: 'undo',
    label: 'Отмяна',
    path: 'M8 5L4 9l4 4M4 9h9.5a5.5 5.5 0 0 1 0 11H9',
    command: (chain) => chain.undo(),
  },
  {
    key: 'redo',
    label: 'Повторение',
    path: 'M16 5l4 4-4 4M20 9h-9.5a5.5 5.5 0 0 0 0 11H15',
    command: (chain) => chain.redo(),
  },
];

const CYAL_EKRAN: ToolbarButton = {
  key: 'fullscreen',
  label: 'На цял екран',
  path: 'M9 4H4v5M15 4h5v5M9 20H4v-5M15 20h5v-5',
};

const VIDOVE = ['Параграф', ...[1, 2, 3, 4, 5, 6].map((nivo) => `Заглавие ${nivo}`)];

/** В статията „Заглавие 1“ го няма: заглавие 1 е заглавието на самата статия. */
const VIDOVE_NA_STATIYATA = VIDOVE.map((ime, nivo) => ({ ime, nivo })).filter(({ nivo }) => nivo !== 1);

/**
 * Бутоните, които в клетка, във въпрос и в отговор на статията нямат смисъл
 * (довършване, 5.2): там те са неактивни. Извън статията — никои.
 */
function bezSmisal(editor: Editor, statiya: boolean): Record<string, boolean> {
  const kade = statiya ? kontejnerNaKursora(editor.state) : null;

  if (kade === 'kletka' || kade === 'vapros') {
    return { bulletList: true, orderedList: true, blockquote: true, stil: true, indent: true, outdent: true };
  }

  return kade === 'otgovor' ? { blockquote: true, stil: true } : {};
}

/** Какво показват лентата и редовете под полето за сегашния избор. */
function sastoyanieNa(editor: Editor, statiya: boolean) {
  const { state } = editor;
  const spisak = spisakNaIzbranoto(state);
  const podravnyavane = podravnyavaneNaIzbranoto(state);
  const mozhe = editor.can();
  const bez = bezSmisal(editor, statiya);

  return {
    vid: vidNaIzbranoto(state),
    cvyat: (editor.getAttributes('textStyle')['color'] as string | null | undefined) ?? null,
    pat: patDoKursora(state),
    dumi: broyDumi(state.doc),
    pressed: {
      bold: editor.isActive('bold'),
      italic: editor.isActive('italic'),
      strike: editor.isActive('strike'),
      bulletList: spisak === 'bulletList',
      orderedList: spisak === 'orderedList',
      blockquote: vTsitat(state),
      left: podravnyavane === 'left',
      center: podravnyavane === 'center',
      right: podravnyavane === 'right',
      link: editor.isActive('link'),
    } as Record<string, boolean>,
    idle: {
      ...bez,
      outdent: Boolean(bez['outdent']) || !mozhe.otstapNavan(),
      indent: Boolean(bez['indent']) || !mozhe.otstapNavatre(),
      undo: !mozhe.undo(),
      redo: !mozhe.redo(),
    } as Record<string, boolean>,
  };
}

/** Файл, пуснат върху полето, не прави нищо. Без това браузърът го отваря. */
function bezFaylove(_: EditorView, event: DragEvent): boolean {
  if (!event.dataTransfer?.types.includes('Files')) {
    return false;
  }

  event.preventDefault();
  event.dataTransfer.dropEffect = 'none';

  return true;
}

interface VizualenRedaktorProps {
  /** Името на полето за екранния четец: видимото е заглавието на секцията. */
  label: string;
  value: string;
  /**
   * Последното прието от сървъра. Само неговата смяна подменя текста отвън:
   * заради собствената си стойност редакторът би губил знаци при бързо писане.
   */
  saved: string;
  onChange: (html: string) => void;
  /** Полето започва от 320 px, вместо от 150. */
  tall?: boolean;
  /** Чете се при отварянето. */
  editable?: boolean;
  /**
   * `statiya` е редакторът на блога (задача „Блог“): същият, надграден с блокове.
   * Подразбирането е описанията на продукта — без нов бутон, възел и изход.
   */
  rezhim?: 'produkt' | 'statiya';
}

/**
 * Редакторът на двете описания (Р196). Каквото се вижда в него, това се записва и
 * това излиза в магазина: етикетите му са точно онези, които `HtmlSanitizer` пази.
 */
export function VizualenRedaktor({
  label,
  value,
  saved,
  onChange,
  tall = false,
  editable = true,
  rezhim = 'produkt',
}: VizualenRedaktorProps) {
  const statiya = rezhim === 'statiya';
  /** Написаното в „Код“; `null`, докато е отворен визуалният. */
  const [kod, setKod] = useState<string | null>(null);
  const [tsyalEkran, setTsyalEkran] = useState(false);
  const [prozorets, setProzorets] = useState<'link' | 'characters' | null>(null);
  const [faylove, setFaylove] = useState(false);
  const vrazka = useVrazkaPodMishkata();

  // Веднъж, при отварянето: оттам нататък текстът е у TipTap, а нов обект при
  // всяко рисуване би го настройвал наново на всеки знак.
  const [nachalo] = useState(() => ({
    content: vRedaktora(value, statiya),
    parseOptions: { preserveWhitespace: true } as const,
    editable,
    editorProps: {
      attributes: {
        role: 'textbox',
        'aria-multiline': 'true',
        'aria-label': label,
        class: 'viz-redaktor__pole tekst-html',
      },
      transformPastedHTML: statiya ? chistoPostavyaneZaStatiya : chistoPostavyane,

      // Лентата е залепена отгоре: без това редът, в който се пише, остава под нея.
      scrollThreshold: { top: 56, right: 0, bottom: 0, left: 0 },
      scrollMargin: { top: 64, right: 5, bottom: 5, left: 5 },
      handleDOMEvents: { dragover: bezFaylove, drop: bezFaylove },
    },
  }));

  const editor = useEditor({
    ...nachalo,
    extensions: statiya ? RAZSHIRENIYA_STATIYA : RAZSHIRENIYA,
    shouldRerenderOnTransaction: false,

    // Върнатото към записаното е непипнато: низът от сървъра се различава, макар
    // че текстът е същият.
    onUpdate: ({ editor: { state } }) =>
      onChange(ednakvi(state.doc, zapisan) ? saved : otRedaktora(editor.getHTML())),
  });

  const zapisan = useMemo(() => razcheti(saved, editor.schema, statiya), [saved, editor, statiya]);
  const { vid, cvyat, pat, dumi, pressed, idle } = useEditorState({
    editor,
    selector: ({ editor: sega }) => sastoyanieNa(sega, statiya),
  });

  useLayoutEffect(() => {
    // Написаното, докато заявката е пътувала, остава.
    if (value !== saved) {
      return;
    }

    if (!ednakvi(editor.state.doc, zapisan)) {
      // Извън историята: „Отмяна“ иначе връща чужд текст.
      editor
        .chain()
        .setMeta('addToHistory', false)
        .setContent(zapisan, { emitUpdate: false })
        .run();
    }

    setKod((sega) => sega === null ? null : naRedove(saved));
  }, [saved]);

  useEffect(() => {
    if (!tsyalEkran) {
      return;
    }

    function izlez(event: KeyboardEvent) {
      // Отвореният прозорец е над всичко и Esc е първо за него. Прозорчето над връзка не
      // е такъв: то изчезва от всеки клавиш, а докато се редактира, само си взима Esc.
      if (
        event.key === 'Escape'
        && !document.querySelector('dialog[open], [popover="auto"]:popover-open')
      ) {
        setTsyalEkran(false);
      }
    }

    document.addEventListener('keydown', izlez);

    return () => document.removeEventListener('keydown', izlez);
  }, [tsyalEkran]);

  // Прозорецът изчезва от страницата заедно с избора на браузъра. Без това полето е с
  // фокус, но без курсор, и написаното веднага след затварянето се губи.
  const izvanTeksta = prozorets !== null || faylove || vrazka.redaktira;

  useEffect(() => {
    if (izvanTeksta) {
      return () => editor.view.focus();
    }
  }, [izvanTeksta, editor]);

  /**
   * „Вмъкни в текста“ от прозореца за файлове (Р227): снимка като възел с
   * адреса на галерийната версия и алт текста от библиотеката; документ като
   * връзка със заглавието или името на файла.
   */
  function vmakniFayl(red: MediaListItem) {
    setFaylove(false);

    if (!eDokument(red)) {
      komanda().vmakniSnimka(`/media/${red.id}/gallery`, red.altText ?? '').run();

      return;
    }

    komanda()
      .command(({ tr, state: { schema, selection, storedMarks } }) => {
        const vrazkaKamFayla = schema.mark('link', { href: `/media/${red.id}` });
        const markirovki = vrazkaKamFayla.addToSet(storedMarks ?? selection.$from.marks());

        tr.replaceSelectionWith(
          schema.text(red.title ?? red.originalFileName, markirovki),
          false,
        );

        return true;
      })
      .run();
  }

  /** Написаното в „Код“ минава през редактора: оттам не излиза нищо непознато. */
  function otKoda(tekst: string) {
    const novo = razcheti(tekst, editor.schema, statiya);

    setKod(tekst);

    if (!ednakvi(editor.state.doc, novo)) {
      editor.commands.setContent(novo);
    }
  }

  /** Всяко натискане е своя стъпка за „Отмяна“, колкото и бързо да е след предишното. */
  function komanda() {
    return editor
      .chain()
      .focus()
      .command(({ tr }) => Boolean(closeHistory(tr)));
  }

  function natisni({ key, command }: ToolbarButton) {
    if (command) {
      command(komanda()).run();
    } else if (key === 'fullscreen') {
      setTsyalEkran(!tsyalEkran);
    } else {
      setProzorets(key === 'link' ? 'link' : 'characters');
    }
  }

  function zapaziVrazka(href: string, tekst: string) {
    setProzorets(null);

    if (pressed['link'] || !editor.state.selection.empty) {
      // Цялата връзка, и когато курсорът е по средата ѝ.
      komanda().extendMarkRange('link').setLink({ href }).run();

      return;
    }

    komanda()
      .command(({ tr, state: { schema, selection, storedMarks } }) => {
        const vrazka = schema.mark('link', { href });
        const markirovki = vrazka.addToSet(storedMarks ?? selection.$from.marks());

        tr.replaceSelectionWith(schema.text(tekst, markirovki), false);

        return true;
      })
      .run();
  }

  /**
   * Смяната от прозорчето над връзката. Курсорът отива в края ѝ, а не остава, където е
   * бил: там може да е далеч и страницата би отскочила.
   */
  function smeniPosochenata(href: string | null) {
    const element = vrazka.posochena?.element;

    vrazka.skriy();

    // Междувременно текстът може да е дошъл наново от сървъра.
    if (!element?.isConnected) {
      return;
    }

    const chain = editor
      .chain()
      .command(({ tr }) => Boolean(closeHistory(tr)))
      .setTextSelection(editor.view.posAtDOM(element, 0))
      .extendMarkRange('link');

    (href === null ? chain.unsetLink() : chain.setLink({ href }))
      .command(({ tr, commands }) => commands.setTextSelection(tr.selection.to))
      .focus(null, { scrollIntoView: false })
      .run();
  }

  const butoni = (spisak: ToolbarButton[]) =>
    spisak.map((buton) => (
      <Buton
        key={buton.key}
        label={buton.label}
        path={buton.path}
        pressed={pressed[buton.key]}
        disabled={!editable || idle[buton.key]}
        onClick={() => natisni(buton)}
      />
    ));

  const klasove = [
    'viz-redaktor',
    tall && 'viz-redaktor--visok',
    statiya && 'viz-redaktor--statiya',
    tsyalEkran && 'viz-redaktor--tsyal',
  ];

  return (
    <div className={klasove.filter(Boolean).join(' ')}>
      <div className="viz-redaktor__gore">
        {/* Записът пази снимката (Р196) и я брои за ползвана (Р189): бутонът
            вече работи (Р227). */}
        <button
          type="button"
          className="viz-redaktor__fayl"
          inert={!editable}
          onClick={() => setFaylove(true)}
        >
          <Ikona path={OCHERTANIYA.camera} size={16} />
          Добавяне на файл
        </button>

        <div className="viz-redaktor__tabove">
          <Tab active={kod === null} onClick={() => setKod(null)}>
            Визуален редактор
          </Tab>
          <Tab active={kod !== null} onClick={() => setKod((sega) => sega ?? naRedove(value))}>
            Код
          </Tab>
        </div>
      </div>

      <div className="viz-redaktor__ramka">
        <div className="viz-redaktor__lenta">
          {kod === null && (
            <div
              className="viz-redaktor__red"
              // На тесен екран браузърът брои полускрития бутон за видим и Tab стига до
              // него, без редът да се превърти.
              onFocus={({ target }) =>
                target.scrollIntoView({ block: 'nearest', inline: 'nearest' })}
            >
              <select
                className="viz-redaktor__stil"
                aria-label="Стил на текста"
                disabled={!editable || idle['stil']}
                value={vid ?? ''}
                onChange={(event) => komanda().smeniVida(Number(event.target.value)).run()}
              >
                {/* Избрани са различни видове. Без този ред менюто показва
                    първия и същият не може да се избере за всички. */}
                <option value="" hidden />
                {statiya
                  ? VIDOVE_NA_STATIYATA.map(({ ime, nivo }) => (
                      <option key={ime} value={nivo}>
                        {ime}
                      </option>
                    ))
                  : VIDOVE.map((ime, nivo) => (
                      <option key={ime} value={nivo}>
                        {ime}
                      </option>
                    ))}
              </select>
              {butoni(PREDI_CVETA)}
              <Palitra
                color={cvyat}
                disabled={!editable}
                onPick={(tsvyat) =>
                  (tsvyat
                    ? komanda().setColor(tsvyat)
                    : komanda().unsetMark('textStyle')
                  ).run()}
              />
              {butoni(SLED_CVETA)}
            </div>
          )}

          <Buton
            label={CYAL_EKRAN.label}
            path={CYAL_EKRAN.path}
            edge
            pressed={tsyalEkran}
            disabled={!editable}
            onClick={() => natisni(CYAL_EKRAN)}
          />
        </div>

        <EditorContent
          editor={editor}
          hidden={kod !== null}
          onMouseOver={vrazka.nadTeksta}
          onMouseLeave={vrazka.izvan}
        />
        {/* Само в статията (3.3): „+“ и лентичките до текущия блок. */}
        {statiya && kod === null && (
          <BlokoveVStatiyata editor={editor} editable={editable} onSnimka={() => setFaylove(true)} />
        )}
        {vrazka.posochena && (
          <ProzorcheVrazka
            link={vrazka.posochena}
            editing={vrazka.redaktira}
            editable={editable}
            onEdit={vrazka.redaktiray}
            onChange={smeniPosochenata}
            onMouseEnter={vrazka.zadrazh}
            onMouseLeave={vrazka.izvan}
            onClose={vrazka.skriy}
          />
        )}

        {kod === null ? (
          <p className="viz-redaktor__pat">{pat}</p>
        ) : (
          <div>
            <textarea
              className="viz-redaktor__pole viz-redaktor__pole--kod"
              aria-label={`${label}, код`}
              spellCheck={false}
              readOnly={!editable}
              value={kod}
              onChange={(event) => otKoda(event.target.value)}
            />
          </div>
        )}

        <div className="viz-redaktor__dolu">
          <span>Брой думи: {dumi}</span>
        </div>
      </div>

      {prozorets === 'link' && (
        <KutiyaVrazka
          address={pressed['link'] ? String(editor.getAttributes('link')['href']) : null}
          askText={!pressed['link'] && editor.state.selection.empty}
          onSave={zapaziVrazka}
          onRemove={() => {
            setProzorets(null);
            komanda().extendMarkRange('link').unsetLink().run();
          }}
          onClose={() => setProzorets(null)}
        />
      )}

      {prozorets === 'characters' && (
        <KutiyaZnatsi
          onPick={(znak) => {
            setProzorets(null);
            komanda()
              .command(({ tr }) => Boolean(tr.insertText(znak)))
              .run();
          }}
          onClose={() => setProzorets(null)}
        />
      )}

      <ProzorecZaFaylove
        otvoren={faylove}
        kontekst="redaktor"
        onZatvori={() => setFaylove(false)}
        onVmakni={vmakniFayl}
      />
    </div>
  );
}

interface TabProps {
  active: boolean;
  onClick: () => void;
  children: string;
}

function Tab({ active, onClick, children }: TabProps) {
  return (
    <button
      type="button"
      aria-pressed={active}
      className={active ? 'viz-redaktor__tab viz-redaktor__tab--akt' : 'viz-redaktor__tab'}
      onClick={onClick}
    >
      {children}
    </button>
  );
}

interface ButonProps {
  label: string;
  path: string;
  /** Само за бутон, който остава натиснат. */
  pressed?: boolean;
  disabled?: boolean;
  /** Най-вдясно на реда. */
  edge?: boolean;
  onClick: () => void;
}

function Buton({ label, path, pressed, disabled, edge, onClick }: ButonProps) {
  const klasove = [
    'viz-redaktor__but',
    pressed && 'viz-redaktor__but--akt',
    edge && 'viz-redaktor__but--kray',
  ];

  return (
    <button
      type="button"
      className={klasove.filter(Boolean).join(' ')}
      aria-label={label}
      title={label}
      aria-pressed={pressed}
      disabled={disabled}
      // Фокусът остава в текста: иначе изборът изгасва при всеки бутон.
      onMouseDown={(event) => event.preventDefault()}
      onClick={onClick}
    >
      <Ikona path={path} />
    </button>
  );
}
