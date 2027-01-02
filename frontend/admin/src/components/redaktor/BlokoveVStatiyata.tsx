import { useEffect, useId, useLayoutEffect, useRef, useState } from 'react';
import type { DragEvent as ReactDragEvent, KeyboardEvent as ReactKeyboardEvent, Ref, RefObject } from 'react';
import type { Editor, JSONContent } from '@tiptap/core';
import { closeHistory } from '@tiptap/pm/history';
import { NodeSelection } from '@tiptap/pm/state';
import type { EditorView } from '@tiptap/pm/view';
import { useEditorState } from '@tiptap/react';

import { vzemiFayl } from '../../api/media';
import { Ikona } from '../Ikona';
import { ProzorecZaFaylove } from '../ProzorecZaFaylove';
import { PopapZaVmakvane } from '../TarsachkaNaProdukti';
import {
  IzborNaKoloni,
  imeNaRazpredelenie,
  KutiyaButon,
  KutiyaSnimka,
  KutiyaVideo,
  RisunkaNaKolonite,
} from './ProzorciZaBlokove';
import { blokNaKursora, GALERIYA_NAY_MALKO, GALERIYA_NAY_MNOGO, noviKoloni } from './statiya';
import { novaTablitsa, novoRazgavane, razmerNaTablitsata } from './tablitsa';
import type { BlokoveStorage, MyastoNaSnimka, Razpredelenie, ShirinaNaSnimka, SnimkaVGaleriyata } from './statiya';

/*
 * Работата с блоковете на статията (3.3): до текущия блок — „+“ и лентичка
 * (дръжка, нагоре, надолу, копие, изтриване); редът с колони има своя, под себе
 * си. Блок е всяко пряко дете на документа или на колона.
 *
 * Довършването (Етап 4): менюто „+“ има поле „Търси блок“ (combobox със
 * списък), „/“ в празен абзац го отваря до реда, Alt+F10 води фокуса в
 * лентичката и Esc го връща в текста; блокът се мести и с мишка — стрелките
 * остават (решение 5); при снимка — „Настройки на снимката“.
 */

interface VidNaBlok {
  kod: string;
  ime: string;
  ikona: string;
}

const IKONA_ZAGLAVIE = 'M6 4v16M18 4v16M6 12h12';

const VIDOVE_BLOKOVE: VidNaBlok[] = [
  { kod: 'paragraf', ime: 'Параграф', ikona: 'M13 4v16M17 4v16M19 4H9.5a4.5 4.5 0 0 0 0 9H13' },
  { kod: 'zaglavie2', ime: 'Заглавие 2', ikona: IKONA_ZAGLAVIE },
  { kod: 'zaglavie3', ime: 'Заглавие 3', ikona: IKONA_ZAGLAVIE },
  { kod: 'spisak', ime: 'Списък', ikona: 'M9 6h11M9 12h11M9 18h11M4.5 6h.01M4.5 12h.01M4.5 18h.01' },
  { kod: 'tsitat', ime: 'Цитат', ikona: 'M4.5 17.5c2.6-.8 4.5-3 4.5-6V7H4.5v5H9M14.5 17.5c2.6-.8 4.5-3 4.5-6V7h-4.5v5H19' },
  { kod: 'snimka', ime: 'Снимка', ikona: 'M4 5.5h16v13H4zM4 16l4.5-4.5 4 4L15 13l5 4.5M15.5 9.2h.01' },
  { kod: 'galeriya', ime: 'Галерия', ikona: 'M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM13 13h7v7h-7z' },
  { kod: 'koloni', ime: 'Колони', ikona: 'M4 4h16v16H4zM12 4v16' },
  { kod: 'video', ime: 'Видео', ikona: 'M4 6h16v12H4zM10 9.5v5l4-2.5z' },
  { kod: 'buton', ime: 'Бутон', ikona: 'M3 8.5h18v7H3zM8 12h8' },
  { kod: 'produkt', ime: 'Продукт', ikona: 'M5 8h14l-1 12H6zM9 8V6a3 3 0 0 1 6 0v2' },
  { kod: 'tablitsa', ime: 'Таблица', ikona: 'M4 5h16v14H4zM4 10h16M4 15h16M10 5v14' },
  { kod: 'vapros', ime: 'Въпрос с отговор', ikona: 'M9 9a3 3 0 1 1 4 2.8c-.7.3-1 .9-1 1.7V14M12 17h.01M4 4h16v16H4z' },
  { kod: 'liniya', ime: 'Линия', ikona: 'M4 12h16' },
  { kod: 'poveche', ime: 'Прочети повече', ikona: 'M5 4v4h14V4M5 20v-4h14v4M3 12h3M9 12h2M13 12h2M18 12h3' },
];

const IKONA_PLUS = 'M12 5v14M5 12h14';
const IKONA_NAGORE = 'M12 19V5M6 11l6-6 6 6';
const IKONA_NADOLU = 'M12 5v14M6 13l6 6 6-6';
const IKONA_KOPIE = 'M8 8h11v11H8zM5 16V5h11';
const IKONA_IZTRIY = 'M5 7h14M10 11v6M14 11v6M6 7l1 13h10l1-13M9 7V4h6v3';
const IKONA_DRAZHKA = 'M9 5h.01M15 5h.01M9 12h.01M15 12h.01M9 19h.01M15 19h.01';
const IKONA_NASTROYKI = 'M4 7h9M17 7h3M4 17h3M11 17h9M13 5v4M7 15v4';
const IKONA_RED_OTGORE = 'M4 13h16v7H4zM12 3v6M9 6h6';
const IKONA_RED_OTDOLU = 'M4 4h16v7H4zM12 15v6M9 18h6';
const IKONA_KOLONA_OTLYAVO = 'M13 4h7v16h-7zM3 12h6M6 9v6';
const IKONA_KOLONA_OTDYASNO = 'M4 4h7v16H4zM15 12h6M18 9v6';
const IKONA_BEZ_RED = 'M4 9h16v6H4zM9 5l6 0M9 19h6';
const IKONA_BEZ_KOLONA = 'M9 4h6v16H9zM5 9v6M19 9v6';
const IKONA_ZAGLAVEN_RED = 'M4 5h16v14H4zM4 10h16';

type Prozorets =
  | { vid: 'koloni' }
  | { vid: 'razpredelenie'; pos: number; sega: Razpredelenie }
  | { vid: 'video' }
  | { vid: 'buton'; pos: number | null; tekst: string; adres: string }
  | { vid: 'produkt' }
  | { vid: 'galeriya'; pos: number | null }
  | { vid: 'snimka'; pos: number; shirina: ShirinaNaSnimka; myasto: MyastoNaSnimka; alt: string };

/** Откъде е отворено менюто: от „+“ (до бутона) или от „/“ (до реда, със знака на `pos`). */
type Menyu = { otkade: 'plus' } | { otkade: 'slash'; pos: number };

interface Sastoyanie {
  blok: { pos: number; nomer: number; broy: number; vid: string } | null;
  red: { pos: number; nomer: number; broy: number; razpredelenie: Razpredelenie } | null;
  /** Курсорът е в таблица (5.2): за бутоните ѝ в лентичката. */
  tablitsa: { redove: number; koloni: number; zaglavenRed: boolean } | null;
}

function procheti(editor: Editor): Sastoyanie {
  const blok = blokNaKursora(editor.state);

  if (!blok) {
    return { blok: null, red: null, tablitsa: null };
  }

  const indeks = (pos: number) => {
    const $pos = editor.state.doc.resolve(pos);

    return { nomer: $pos.index(), broy: $pos.parent.childCount };
  };

  // Целият ред е избран: лентичката е само неговата.
  if (blok.vazel.type.name === 'koloni') {
    return {
      blok: null,
      red: { pos: blok.pos, ...indeks(blok.pos), razpredelenie: blok.vazel.attrs['razpredelenie'] as Razpredelenie },
      tablitsa: null,
    };
  }

  return {
    blok: { pos: blok.pos, ...indeks(blok.pos), vid: blok.vazel.type.name },
    tablitsa: blok.vazel.type.name === 'table' ? razmerNaTablitsata(editor.state) : null,
    red: blok.red
      ? {
          pos: blok.red.pos,
          ...indeks(blok.red.pos),
          razpredelenie: blok.red.vazel.attrs['razpredelenie'] as Razpredelenie,
        }
      : null,
  };
}

/**
 * Има ли редакторът жив изглед. `useEditor` на TipTap 3 унищожава първия си
 * редактор, ако монтирането закъснее с повече от 1 ms (преходът на React Router
 * го забавя), и после дава нов: до тогава `editor.view` хвърля грешка.
 */
function imaIzgled(editor: Editor): boolean {
  return !editor.isDestroyed && editor.isInitialized;
}

function ednakvoMyasto(a: Myasto | null, b: Myasto | null): boolean {
  return a === b || (a !== null && b !== null
    && a.top === b.top && a.left === b.left && a.right === b.right && a.bottom === b.bottom);
}

interface Myasto {
  top: number;
  left: number;
  right: number;
  bottom: number;
}

interface BlokoveVStatiyataProps {
  editor: Editor;
  editable: boolean;
  /** „Снимка“: прозорецът „Избери файл“ на редактора, който вмъква след текущия блок. */
  onSnimka: () => void;
}

export function BlokoveVStatiyata({ editor, editable, onSnimka }: BlokoveVStatiyataProps) {
  const sloy = useRef<HTMLDivElement>(null);
  const lenta = useRef<HTMLDivElement>(null);
  // Котвата на менюто е в състояние, не в ref: менюто се рисува по нея, а ref
  // не се чете по време на рисуване.
  const [plus, setPlus] = useState<HTMLButtonElement | null>(null);
  const [menyu, setMenyu] = useState<Menyu | null>(null);
  const [prozorets, setProzorets] = useState<Prozorets | null>(null);
  const [belezhka, setBelezhka] = useState('');
  const [myasta, setMyasta] = useState<{ blok: Myasto | null; red: Myasto | null; shirina: number }>({
    blok: null,
    red: null,
    shirina: 0,
  });
  const [shirinaNaLentata, setShirinaNaLentata] = useState(0);

  const sastoyanie = useEditorState({ editor, selector: ({ editor: sega }) => procheti(sega) });

  // Мястото на лентичките — от истинския DOM на блока, спрямо слоя. Преизчислява
  // се при всяка промяна, при смяна на размера и при превъртане на полето.
  useLayoutEffect(() => {
    if (editor.isDestroyed) {
      return;
    }

    let pole: HTMLElement | null = null;
    const nablyudatel = new ResizeObserver(izmeri);

    // Полето се закача, щом изгледът е готов: до събитието `create` го няма.
    function zakachi() {
      if (pole === null) {
        pole = editor.view.dom;
        nablyudatel.observe(pole);
        pole.addEventListener('scroll', izmeri);
      }
    }

    function izmeri() {
      const osnova = sloy.current?.getBoundingClientRect();

      if (!osnova || !imaIzgled(editor)) {
        return;
      }

      zakachi();

      const myastoNa = (pos: number | undefined): Myasto | null => {
        if (pos === undefined) {
          return null;
        }

        const dom = editor.view.nodeDOM(pos);

        if (!(dom instanceof HTMLElement)) {
          return null;
        }

        const r = dom.getBoundingClientRect();

        return {
          top: r.top - osnova.top,
          left: r.left - osnova.left,
          right: osnova.right - r.right,
          bottom: r.bottom - osnova.top,
        };
      };

      const novi = {
        blok: myastoNa(sastoyanie.blok?.pos),
        red: myastoNa(sastoyanie.red?.pos),
        shirina: Math.round(osnova.width),
      };

      // Всяка транзакция мери наново; рисува се само ако мястото е друго.
      setMyasta((predi) => (
        ednakvoMyasto(predi.blok, novi.blok) && ednakvoMyasto(predi.red, novi.red) && predi.shirina === novi.shirina
          ? predi
          : novi
      ));
    }

    // TipTap пуска `create` ПРЕДИ да вдигне `isInitialized` (1.4): мярката от
    // самото събитие не вижда изгледа и „+“ чакаше първия клик. Затова след него.
    let chakane: ReturnType<typeof setTimeout> | undefined;

    function sledSazdavane() {
      clearTimeout(chakane);
      chakane = setTimeout(izmeri, 0);
    }

    izmeri();
    editor.on('create', sledSazdavane);
    editor.on('transaction', izmeri);

    return () => {
      clearTimeout(chakane);
      nablyudatel.disconnect();
      pole?.removeEventListener('scroll', izmeri);
      editor.off('create', sledSazdavane);
      editor.off('transaction', izmeri);
    };
  }, [editor, sastoyanie]);

  // Широчината на лентичката: по нея тя остава в рамката и при тесен блок (4.4).
  useLayoutEffect(() => {
    const sega = lenta.current?.offsetWidth ?? 0;

    if (sega !== shirinaNaLentata) {
      setShirinaNaLentata(sega);
    }
  });

  // Блоковете в документа молят за прозорец оттук: галерията за още снимки,
  // бутонът за промяна; клавиатурата — за менюто („/“) и за лентичката (Alt+F10).
  useEffect(() => {
    const storage = (editor.storage as unknown as { blokove?: BlokoveStorage }).blokove;

    // Унищоженият редактор е без хранилище: новият идва със следващото рисуване.
    if (editor.isDestroyed || !storage) {
      return;
    }

    storage.poiskay = ({ vid, pos }) => {
      const vazel = editor.state.doc.nodeAt(pos);

      if (vid === 'snimki') {
        setProzorets({ vid: 'galeriya', pos });
      } else if (vazel) {
        setProzorets({
          vid: 'buton',
          pos,
          tekst: String(vazel.attrs['tekst'] ?? ''),
          adres: String(vazel.attrs['adres'] ?? ''),
        });
      }
    };

    storage.naSlash = (pos) => {
      setBelezhka('');
      setMenyu({ otkade: 'slash', pos });
    };

    storage.kamLentata = () => {
      const parvi = sloy.current?.querySelector<HTMLButtonElement>('.blokove__lenta button:not(:disabled)');

      parvi?.focus();

      return Boolean(parvi);
    };

    return () => {
      storage.poiskay = null;
      storage.naSlash = null;
      storage.kamLentata = null;
    };
  }, [editor]);

  /** Всяко действие е своя стъпка за „Отмяна“. */
  function komanda() {
    return editor
      .chain()
      .focus()
      .command(({ tr }) => Boolean(closeHistory(tr)));
  }

  function vmakni(sadarzhanie: JSONContent) {
    komanda().vmakniBlok(sadarzhanie).run();
  }

  function zatvori() {
    setProzorets(null);
    editor.commands.focus();
  }

  /** Написаното „/“ пада, когато от менюто е избран блок: празният абзац е мястото му. */
  function mahniSlash(pos: number) {
    komanda()
      .command(({ tr }) => {
        const $pos = tr.doc.resolve(Math.min(pos, tr.doc.content.size));

        if ($pos.parent.type.name === 'paragraph' && $pos.parent.textContent === '/'
          && tr.doc.textBetween(pos, Math.min(pos + 1, tr.doc.content.size)) === '/') {
          tr.delete(pos, pos + 1);
        }

        return true;
      })
      .run();
  }

  function zatvoriMenyuto(vrashtaKursora: boolean) {
    setMenyu(null);

    // „Esc затваря и връща курсора“ (4.1); клик навън оставя фокуса, където е отишъл.
    if (vrashtaKursora) {
      editor.commands.focus();
    }
  }

  function izberiVid(kod: string) {
    const otSlash = menyu?.otkade === 'slash' ? menyu.pos : null;

    setMenyu(null);
    setBelezhka('');

    if (otSlash !== null) {
      mahniSlash(otSlash);

      // Празният абзац вече е параграф: курсорът остава в него.
      if (kod === 'paragraf') {
        return;
      }
    }

    switch (kod) {
      case 'paragraf':
        vmakni({ type: 'paragraph' });
        break;
      case 'zaglavie2':
        vmakni({ type: 'heading', attrs: { level: 2 } });
        break;
      case 'zaglavie3':
        vmakni({ type: 'heading', attrs: { level: 3 } });
        break;
      case 'spisak':
        vmakni({ type: 'bulletList', content: [{ type: 'listItem', content: [{ type: 'paragraph' }] }] });
        break;
      case 'tsitat':
        vmakni({ type: 'blockquote', content: [{ type: 'paragraph' }] });
        break;
      case 'snimka':
        onSnimka();
        break;
      case 'galeriya':
        setProzorets({ vid: 'galeriya', pos: null });
        break;
      case 'koloni':
        setProzorets({ vid: 'koloni' });
        break;
      case 'video':
        setProzorets({ vid: 'video' });
        break;
      case 'buton':
        setProzorets({ vid: 'buton', pos: null, tekst: '', adres: '' });
        break;
      case 'produkt':
        setProzorets({ vid: 'produkt' });
        break;
      case 'tablitsa':
        vmakni(novaTablitsa());
        break;
      case 'vapros':
        vmakni(novoRazgavane());
        break;
      case 'liniya':
        komanda().slozhiLiniya().run();
        break;
      case 'poveche':
        komanda().slozhiPoveche().run();
        break;
    }
  }

  async function dobaviSnimki(ids: string[], pos: number | null) {
    setProzorets(null);

    const redove = await Promise.all(ids.map((id) => vzemiFayl(id).catch(() => null)));
    const novi: SnimkaVGaleriyata[] = redove
      .filter((red) => red !== null)
      .map((red) => ({ src: `/media/${red.id}/gallery`, alt: red.altText ?? '' }));

    if (pos === null) {
      if (novi.length < GALERIYA_NAY_MALKO) {
        setBelezhka(`Галерията е от ${GALERIYA_NAY_MALKO} до ${GALERIYA_NAY_MNOGO} снимки: избери поне две.`);
        editor.commands.focus();

        return;
      }

      vmakni({ type: 'galeriya', attrs: { snimki: novi.slice(0, GALERIYA_NAY_MNOGO) } });

      return;
    }

    const vazel = editor.state.doc.nodeAt(pos);

    if (vazel?.type.name !== 'galeriya') {
      return;
    }

    const stari = vazel.attrs['snimki'] as SnimkaVGaleriyata[];
    const vsichki = [...stari, ...novi.filter((nova) => !stari.some((stara) => stara.src === nova.src))];

    if (vsichki.length > GALERIYA_NAY_MNOGO) {
      setBelezhka(`В галерията влизат до ${GALERIYA_NAY_MNOGO} снимки: излишните не са добавени.`);
    }

    komanda()
      .command(({ tr }) => {
        tr.setNodeMarkup(pos, undefined, { ...vazel.attrs, snimki: vsichki.slice(0, GALERIYA_NAY_MNOGO) });

        return true;
      })
      .run();
  }

  /**
   * Местенето с мишка (4.2): блокът става избран, отрязъкът му отива в
   * `view.dragging` и пускането в полето го премества — с една стъпка за
   * „Отмяна“. Лентичката е извън полето: ProseMirror не чисти `dragging` сам.
   */
  function zapochniMestene(event: ReactDragEvent<HTMLElement>, pos: number) {
    const { view } = editor;
    const vazel = view.state.doc.nodeAt(pos);

    if (!vazel || !event.dataTransfer) {
      return;
    }

    // Изборът и отрязъкът — от самия възел, преди `dispatch`: при таблица
    // `tableEditing` заменя избора на цялата таблица с избор на клетките ѝ и
    // пускането би изпразнило клетките, а таблицата би останала (прегледът).
    const izbor = NodeSelection.create(view.state.doc, pos);
    const otrezak = izbor.content();
    const tr = view.state.tr.setSelection(izbor);

    closeHistory(tr);
    view.dispatch(tr);

    const { dom, text } = view.serializeForClipboard(otrezak);

    event.dataTransfer.clearData();
    event.dataTransfer.setData('text/html', dom.innerHTML);
    event.dataTransfer.setData('text/plain', text);
    event.dataTransfer.effectAllowed = 'move';

    const element = view.nodeDOM(pos);

    if (element instanceof HTMLElement) {
      event.dataTransfer.setDragImage(element, 0, 0);
    }

    // С `node` ProseMirror маха при пускането точно възела (`node.replace`), а не
    // текущия избор. Полето го има в `prosemirror-view`, но не и в типа.
    view.dragging = { slice: otrezak, move: true, node: izbor } as EditorView['dragging'];
  }

  function kraiNaMestene() {
    if (!editor.isDestroyed) {
      editor.view.dragging = null;
    }
  }

  function nastroykiNaSnimkata(pos: number) {
    const vazel = editor.state.doc.nodeAt(pos);

    if (vazel?.type.name === 'snimka') {
      setProzorets({
        vid: 'snimka',
        pos,
        shirina: String(vazel.attrs['shirina'] ?? '') as ShirinaNaSnimka,
        myasto: String(vazel.attrs['myasto'] ?? '') as MyastoNaSnimka,
        alt: String(vazel.attrs['alt'] ?? ''),
      });
    }
  }

  /** Esc в лентичката връща фокуса в текста (4.1), както в WordPress. */
  function klavishVLentata(event: ReactKeyboardEvent<HTMLDivElement>) {
    if (event.key === 'Escape') {
      event.preventDefault();
      event.stopPropagation();
      editor.commands.focus();
    }
  }

  const { blok, red, tablitsa } = sastoyanie;

  // Мястото се смята от десния край на блока; при тесен блок лентичката не
  // излиза вляво от рамката и „+“ остава под ръка (4.4).
  const dyasno = myasta.blok
    ? Math.max(4, Math.min(myasta.blok.right, myasta.shirina - shirinaNaLentata - 4))
    : 4;

  return (
    <div ref={sloy} className="blokove">
      {editable && blok && myasta.blok && (
        <div
          ref={lenta}
          className="blokove__lenta"
          role="toolbar"
          aria-label="Блок"
          style={{ top: Math.max(0, myasta.blok.top - 4), right: dyasno }}
          onKeyDown={klavishVLentata}
        >
          <Drazhka onDragStart={(event) => zapochniMestene(event, blok.pos)} onDragEnd={kraiNaMestene} />
          <Buton
            ref={setPlus}
            etiket="Добави блок"
            ikona={IKONA_PLUS}
            aria-haspopup="listbox"
            aria-expanded={menyu?.otkade === 'plus'}
            onClick={() => setMenyu((sega) => (sega ? null : { otkade: 'plus' }))}
          />
          <Buton
            etiket="Премести нагоре"
            ikona={IKONA_NAGORE}
            disabled={blok.nomer === 0}
            onClick={() => komanda().premestiBlok(blok.pos, -1).run()}
          />
          <Buton
            etiket="Премести надолу"
            ikona={IKONA_NADOLU}
            disabled={blok.nomer >= blok.broy - 1}
            onClick={() => komanda().premestiBlok(blok.pos, 1).run()}
          />
          <Buton etiket="Копие" ikona={IKONA_KOPIE} onClick={() => komanda().kopirayBlok(blok.pos).run()} />
          {tablitsa && (
            <>
              <span className="blokove__razdelitel" aria-hidden="true" />
              <Buton etiket="Ред отгоре" ikona={IKONA_RED_OTGORE} onClick={() => komanda().redOtgore().run()} />
              <Buton etiket="Ред отдолу" ikona={IKONA_RED_OTDOLU} onClick={() => komanda().redOtdolu().run()} />
              <Buton etiket="Колона отляво" ikona={IKONA_KOLONA_OTLYAVO} onClick={() => komanda().kolonaOtlyavo().run()} />
              <Buton etiket="Колона отдясно" ikona={IKONA_KOLONA_OTDYASNO} onClick={() => komanda().kolonaOtdyasno().run()} />
              <Buton
                etiket="Изтриване на ред"
                ikona={IKONA_BEZ_RED}
                disabled={tablitsa.redove <= 1}
                onClick={() => komanda().iztriyReda().run()}
              />
              <Buton
                etiket="Изтриване на колона"
                ikona={IKONA_BEZ_KOLONA}
                disabled={tablitsa.koloni <= 1}
                onClick={() => komanda().iztriyKolonata().run()}
              />
              <Buton
                etiket="Заглавен ред"
                ikona={IKONA_ZAGLAVEN_RED}
                aria-pressed={tablitsa.zaglavenRed}
                onClick={() => komanda().zaglavenRed().run()}
              />
              <span className="blokove__razdelitel" aria-hidden="true" />
            </>
          )}
          {blok.vid === 'snimka' && (
            <Buton etiket="Настройки на снимката" ikona={IKONA_NASTROYKI} onClick={() => nastroykiNaSnimkata(blok.pos)} />
          )}
          <Buton etiket="Изтриване" ikona={IKONA_IZTRIY} onClick={() => komanda().iztriyBlok(blok.pos).run()} />
        </div>
      )}

      {editable && red && myasta.red && (
        <div
          className="blokove__lenta blokove__lenta--red"
          role="toolbar"
          aria-label="Ред с колони"
          style={{ top: myasta.red.bottom + 4, left: Math.max(4, myasta.red.left) }}
          onKeyDown={klavishVLentata}
        >
          <Drazhka onDragStart={(event) => zapochniMestene(event, red.pos)} onDragEnd={kraiNaMestene} />
          <button
            type="button"
            className="blokove__but blokove__but--shirok"
            aria-label={`Разпределение: ${imeNaRazpredelenie(red.razpredelenie)}`}
            title="Смени разпределението"
            onMouseDown={(event) => event.preventDefault()}
            onClick={() => setProzorets({ vid: 'razpredelenie', pos: red.pos, sega: red.razpredelenie })}
          >
            <RisunkaNaKolonite razpredelenie={red.razpredelenie} />
          </button>
          <Buton
            etiket="Премести реда нагоре"
            ikona={IKONA_NAGORE}
            disabled={red.nomer === 0}
            onClick={() => komanda().premestiBlok(red.pos, -1).run()}
          />
          <Buton
            etiket="Премести реда надолу"
            ikona={IKONA_NADOLU}
            disabled={red.nomer >= red.broy - 1}
            onClick={() => komanda().premestiBlok(red.pos, 1).run()}
          />
          <Buton etiket="Копие на реда" ikona={IKONA_KOPIE} onClick={() => komanda().kopirayBlok(red.pos).run()} />
          <Buton etiket="Изтриване на реда" ikona={IKONA_IZTRIY} onClick={() => komanda().iztriyBlok(red.pos).run()} />
        </div>
      )}

      {menyu?.otkade === 'plus' && plus && (
        <MenyuNaBlokovete
          kotva={() => plus.getBoundingClientRect()}
          podravnyavane="dyasno"
          izklyuchi={plus}
          onIzbor={izberiVid}
          onClose={zatvoriMenyuto}
        />
      )}

      {menyu?.otkade === 'slash' && (
        <MenyuNaBlokovete
          kotva={() => editor.view.coordsAtPos(menyu.pos)}
          podravnyavane="lyavo"
          izklyuchi={null}
          onIzbor={izberiVid}
          onClose={zatvoriMenyuto}
        />
      )}

      <p className="blokove__belezhka" role="status">
        {belezhka}
      </p>

      {prozorets?.vid === 'koloni' && (
        <IzborNaKoloni
          onIzbor={(razpredelenie) => {
            setProzorets(null);
            vmakni(noviKoloni(razpredelenie));
          }}
          onClose={zatvori}
        />
      )}

      {prozorets?.vid === 'razpredelenie' && (
        <IzborNaKoloni
          sega={prozorets.sega}
          onIzbor={(razpredelenie) => {
            const { pos } = prozorets;

            setProzorets(null);
            komanda().smeniRazpredelenieto(pos, razpredelenie).run();
          }}
          onClose={zatvori}
        />
      )}

      {prozorets?.vid === 'video' && (
        <KutiyaVideo
          onSave={(video) => {
            setProzorets(null);
            vmakni({ type: 'video', attrs: { video, nadpis: '' } });
          }}
          onClose={zatvori}
        />
      )}

      {prozorets?.vid === 'buton' && (
        <KutiyaButon
          tekst={prozorets.tekst}
          adres={prozorets.adres}
          onSave={(tekst, adres) => {
            const { pos } = prozorets;

            setProzorets(null);

            if (pos === null) {
              vmakni({ type: 'buton', attrs: { tekst, adres } });

              return;
            }

            komanda()
              .command(({ tr }) => {
                const vazel = tr.doc.nodeAt(pos);

                if (vazel?.type.name === 'buton') {
                  tr.setNodeMarkup(pos, undefined, { ...vazel.attrs, tekst, adres });
                }

                return true;
              })
              .run();
          }}
          onClose={zatvori}
        />
      )}

      {prozorets?.vid === 'snimka' && (
        <KutiyaSnimka
          shirina={prozorets.shirina}
          myasto={prozorets.myasto}
          alt={prozorets.alt}
          onSave={(shirina, myasto, alt) => {
            const { pos } = prozorets;

            setProzorets(null);
            komanda()
              .command(({ tr }) => {
                const vazel = tr.doc.nodeAt(pos);

                if (vazel?.type.name === 'snimka') {
                  tr.setNodeMarkup(pos, undefined, { ...vazel.attrs, shirina, myasto, alt });
                  tr.setSelection(NodeSelection.create(tr.doc, pos));
                }

                return true;
              })
              .run();
          }}
          onClose={zatvori}
        />
      )}

      {prozorets?.vid === 'produkt' && (
        <PopapZaVmakvane
          onPick={(produkt) => {
            setProzorets(null);
            vmakni({ type: 'produkt', attrs: { id: produkt.id.toLowerCase() } });
          }}
          onClose={zatvori}
        />
      )}

      <ProzorecZaFaylove
        otvoren={prozorets?.vid === 'galeriya'}
        kontekst="galeriyaStatiya"
        onZatvori={zatvori}
        onDobavi={(ids) => void dobaviSnimki(ids, prozorets?.vid === 'galeriya' ? prozorets.pos : null)}
      />
    </div>
  );
}

interface ButonProps {
  etiket: string;
  ikona: string;
  disabled?: boolean;
  onClick: () => void;
  ref?: Ref<HTMLButtonElement>;
  'aria-haspopup'?: 'listbox';
  'aria-expanded'?: boolean;
  'aria-pressed'?: boolean;
}

function Buton({ etiket, ikona, disabled, onClick, ref, ...aria }: ButonProps) {
  return (
    <button
      ref={ref}
      type="button"
      className="blokove__but"
      aria-label={etiket}
      title={etiket}
      disabled={disabled}
      // Курсорът остава в текста: иначе блокът, за който е лентичката, се губи.
      onMouseDown={(event) => event.preventDefault()}
      onClick={onClick}
      {...aria}
    >
      <Ikona path={ikona} size={16} />
    </button>
  );
}

/**
 * Дръжката „Хвани и премести“ (4.2). Без `preventDefault` при `mousedown`: с него
 * дърпането не тръгва. Извън реда на Tab и скрита за екранния четец — стрелките
 * вършат същото от клавиатура.
 */
function Drazhka({
  onDragStart,
  onDragEnd,
}: {
  onDragStart: (event: ReactDragEvent<HTMLElement>) => void;
  onDragEnd: () => void;
}) {
  return (
    <span
      className="blokove__but blokove__drazhka"
      draggable
      aria-hidden="true"
      title="Хвани и премести"
      onDragStart={onDragStart}
      onDragEnd={onDragEnd}
    >
      <Ikona path={IKONA_DRAZHKA} size={16} />
    </span>
  );
}

interface MyastoNaKotvata {
  left: number;
  right: number;
  top: number;
  bottom: number;
}

interface MenyuProps {
  kotva: () => MyastoNaKotvata;
  /** До бутона „+“ менюто е подравнено вдясно; до реда с „/“ — вляво. */
  podravnyavane: 'lyavo' | 'dyasno';
  /** Кликът върху него не е „навън“: той сам отваря и затваря менюто. */
  izklyuchi: HTMLElement | null;
  onIzbor: (kod: string) => void;
  onClose: (vrashtaKursora: boolean) => void;
}

/** Търсенето в менюто: по името, без значение на главни и малки букви. */
function tarsiBlok(vidove: VidNaBlok[], tarsene: string): VidNaBlok[] {
  const duma = tarsene.trim().toLocaleLowerCase('bg');

  return duma ? vidove.filter(({ ime }) => ime.toLocaleLowerCase('bg').includes(duma)) : vidove;
}

/**
 * Менюто „+“ (4.1): поле „Търси блок“ (`combobox`) и списък (`listbox`) под него.
 * Фокусът стои в полето; стрелките местят избора (`aria-activedescendant`),
 * Enter слага блока, Esc затваря и връща курсора. Над цялата страница
 * (`popover`), за да не го реже рамката на редактора.
 */
function MenyuNaBlokovete({ kotva, podravnyavane, izklyuchi, onIzbor, onClose }: MenyuProps) {
  const ref = useRef<HTMLDivElement>(null);
  const pole = useRef<HTMLInputElement>(null);
  const id = useId();
  const [tarsene, setTarsene] = useState('');
  const [aktiven, setAktiven] = useState(0);

  const namereni = tarsiBlok(VIDOVE_BLOKOVE, tarsene);
  const nomer = namereni.length === 0 ? -1 : Math.min(aktiven, namereni.length - 1);
  const idNa = (kod: string) => `${id}-${kod}`;

  useLayoutEffect(() => {
    const menyu = ref.current;

    if (!menyu) {
      return;
    }

    menyu.showPopover();

    const myasto = kotva();
    const { width, height } = menyu.getBoundingClientRect();
    const v = (koordinata: number, kray: number) => `${Math.max(6, Math.min(koordinata, kray - 6))}px`;

    menyu.style.left = v(podravnyavane === 'dyasno' ? myasto.right - width : myasto.left, window.innerWidth - width);
    menyu.style.top = v(myasto.bottom + 6, window.innerHeight - height);
    pole.current?.focus();
    // Мястото се смята веднъж, при отваряне: търсенето не мести менюто.
  }, []);

  useEffect(() => {
    if (nomer >= 0) {
      document.getElementById(idNa(namereni[nomer]!.kod))?.scrollIntoView({ block: 'nearest' });
    }
  });

  function klavish(event: ReactKeyboardEvent<HTMLInputElement>) {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();

      if (namereni.length > 0) {
        const s = event.key === 'ArrowDown' ? 1 : -1;

        setAktiven((nomer + s + namereni.length) % namereni.length);
      }
    } else if (event.key === 'Enter') {
      event.preventDefault();

      const izbran = namereni[nomer];

      if (izbran) {
        onIzbor(izbran.kod);
      }
    } else if (event.key === 'Escape' || event.key === 'Tab') {
      // Esc е за менюто, не за целия екран на редактора.
      event.preventDefault();
      event.stopPropagation();
      onClose(true);
    }
  }

  return (
    <div ref={ref} className="blokove__menyu" popover="manual">
      <input
        ref={pole}
        type="text"
        className="blokove__tarsene"
        role="combobox"
        aria-label="Търси блок"
        placeholder="Търси блок"
        aria-expanded="true"
        aria-controls={`${id}-spisak`}
        aria-autocomplete="list"
        aria-activedescendant={nomer >= 0 ? idNa(namereni[nomer]!.kod) : undefined}
        autoComplete="off"
        spellCheck={false}
        value={tarsene}
        onChange={(event) => {
          setTarsene(event.target.value);
          setAktiven(0);
        }}
        onKeyDown={klavish}
      />

      <ul id={`${id}-spisak`} className="blokove__spisak" role="listbox" aria-label="Блокове">
        {namereni.map(({ kod, ime, ikona }, i) => (
          <li
            key={kod}
            id={idNa(kod)}
            role="option"
            aria-selected={i === nomer}
            className={i === nomer ? 'blokove__tochka blokove__tochka--aktivna' : 'blokove__tochka'}
            // Фокусът остава в полето за търсене.
            onMouseDown={(event) => event.preventDefault()}
            onMouseEnter={() => setAktiven(i)}
            onClick={() => onIzbor(kod)}
          >
            <Ikona path={ikona} size={18} />
            {ime}
          </li>
        ))}
      </ul>

      {namereni.length === 0 && (
        <p className="blokove__nyama" role="status">
          Няма такъв блок
        </p>
      )}

      <Zatvarya onClose={() => onClose(false)} menyu={ref} izklyuchi={izklyuchi} />
    </div>
  );
}

/** Клик извън менюто го затваря, без да връща фокуса. */
function Zatvarya({
  onClose,
  menyu,
  izklyuchi,
}: {
  onClose: () => void;
  menyu: RefObject<HTMLDivElement | null>;
  izklyuchi: HTMLElement | null;
}) {
  useEffect(() => {
    function izvan(event: PointerEvent) {
      const cel = event.target as Node;

      if (!menyu.current?.contains(cel) && !izklyuchi?.contains(cel)) {
        onClose();
      }
    }

    document.addEventListener('pointerdown', izvan, true);

    return () => document.removeEventListener('pointerdown', izvan, true);
  }, [onClose, menyu, izklyuchi]);

  return null;
}
