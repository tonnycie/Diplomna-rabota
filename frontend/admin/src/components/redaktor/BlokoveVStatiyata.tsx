import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import type { KeyboardEvent as ReactKeyboardEvent, ReactNode, Ref, RefObject } from 'react';
import type { Editor, JSONContent } from '@tiptap/core';
import { closeHistory } from '@tiptap/pm/history';
import { useEditorState } from '@tiptap/react';

import { vzemiFayl } from '../../api/media';
import { Ikona } from '../Ikona';
import { ProzorecZaFaylove } from '../ProzorecZaFaylove';
import { PopapZaVmakvane } from '../TarsachkaNaProdukti';
import { IzborNaKoloni, imeNaRazpredelenie, KutiyaButon, KutiyaVideo, RisunkaNaKolonite } from './ProzorciZaBlokove';
import { blokNaKursora, GALERIYA_NAY_MALKO, GALERIYA_NAY_MNOGO, noviKoloni } from './statiya';
import type { BlokoveStorage, Razpredelenie, SnimkaVGaleriyata } from './statiya';

/*
 * Работата с блоковете на статията (3.3): до текущия блок — „+“ и лентичка
 * (нагоре, надолу, копие, изтриване); редът с колони има своя, под себе си.
 * Блок е всяко пряко дете на документа или на колона. Всичко е бутон, до който
 * се стига с Tab; менюто „+“ се води със стрелки и се затваря с Esc.
 */

interface VidNaBlok {
  kod: string;
  ime: string;
  ikona: string;
}

const VIDOVE_BLOKOVE: VidNaBlok[] = [
  { kod: 'paragraf', ime: 'Параграф', ikona: 'M13 4v16M17 4v16M19 4H9.5a4.5 4.5 0 0 0 0 9H13' },
  { kod: 'zaglavie', ime: 'Заглавие', ikona: 'M6 4v16M18 4v16M6 12h12' },
  { kod: 'spisak', ime: 'Списък', ikona: 'M9 6h11M9 12h11M9 18h11M4.5 6h.01M4.5 12h.01M4.5 18h.01' },
  { kod: 'tsitat', ime: 'Цитат', ikona: 'M4.5 17.5c2.6-.8 4.5-3 4.5-6V7H4.5v5H9M14.5 17.5c2.6-.8 4.5-3 4.5-6V7h-4.5v5H19' },
  { kod: 'snimka', ime: 'Снимка', ikona: 'M4 5.5h16v13H4zM4 16l4.5-4.5 4 4L15 13l5 4.5M15.5 9.2h.01' },
  { kod: 'galeriya', ime: 'Галерия', ikona: 'M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM13 13h7v7h-7z' },
  { kod: 'koloni', ime: 'Колони', ikona: 'M4 4h16v16H4zM12 4v16' },
  { kod: 'video', ime: 'Видео', ikona: 'M4 6h16v12H4zM10 9.5v5l4-2.5z' },
  { kod: 'buton', ime: 'Бутон', ikona: 'M3 8.5h18v7H3zM8 12h8' },
  { kod: 'produkt', ime: 'Продукт', ikona: 'M5 8h14l-1 12H6zM9 8V6a3 3 0 0 1 6 0v2' },
  { kod: 'liniya', ime: 'Линия', ikona: 'M4 12h16' },
  { kod: 'poveche', ime: 'Прочети повече', ikona: 'M5 4v4h14V4M5 20v-4h14v4M3 12h3M9 12h2M13 12h2M18 12h3' },
];

const IKONA_PLUS = 'M12 5v14M5 12h14';
const IKONA_NAGORE = 'M12 19V5M6 11l6-6 6 6';
const IKONA_NADOLU = 'M12 5v14M6 13l6 6 6-6';
const IKONA_KOPIE = 'M8 8h11v11H8zM5 16V5h11';
const IKONA_IZTRIY = 'M5 7h14M10 11v6M14 11v6M6 7l1 13h10l1-13M9 7V4h6v3';

type Prozorets =
  | { vid: 'koloni' }
  | { vid: 'razpredelenie'; pos: number; sega: Razpredelenie }
  | { vid: 'video' }
  | { vid: 'buton'; pos: number | null; tekst: string; adres: string }
  | { vid: 'produkt' }
  | { vid: 'galeriya'; pos: number | null };

interface Sastoyanie {
  blok: { pos: number; nomer: number; broy: number } | null;
  red: { pos: number; nomer: number; broy: number; razpredelenie: Razpredelenie } | null;
}

function procheti(editor: Editor): Sastoyanie {
  const blok = blokNaKursora(editor.state);

  if (!blok) {
    return { blok: null, red: null };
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
    };
  }

  return {
    blok: { pos: blok.pos, ...indeks(blok.pos) },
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
  // Котвата на менюто е в състояние, не в ref: менюто се рисува по нея, а ref
  // не се чете по време на рисуване.
  const [plus, setPlus] = useState<HTMLButtonElement | null>(null);
  const [menyu, setMenyu] = useState(false);
  const [prozorets, setProzorets] = useState<Prozorets | null>(null);
  const [belezhka, setBelezhka] = useState('');
  const [myasta, setMyasta] = useState<{ blok: Myasto | null; red: Myasto | null }>({ blok: null, red: null });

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

      const novi = { blok: myastoNa(sastoyanie.blok?.pos), red: myastoNa(sastoyanie.red?.pos) };

      // Всяка транзакция мери наново; рисува се само ако мястото е друго.
      setMyasta((predi) => (ednakvoMyasto(predi.blok, novi.blok) && ednakvoMyasto(predi.red, novi.red) ? predi : novi));
    }

    izmeri();
    editor.on('create', izmeri);
    editor.on('transaction', izmeri);

    return () => {
      nablyudatel.disconnect();
      pole?.removeEventListener('scroll', izmeri);
      editor.off('create', izmeri);
      editor.off('transaction', izmeri);
    };
  }, [editor, sastoyanie]);

  // Блоковете в документа молят за прозорец оттук: галерията за още снимки,
  // бутонът за промяна.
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

    return () => {
      storage.poiskay = null;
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

  function izberiVid(kod: string) {
    setMenyu(false);
    setBelezhka('');

    switch (kod) {
      case 'paragraf':
        vmakni({ type: 'paragraph' });
        break;
      case 'zaglavie':
        vmakni({ type: 'heading', attrs: { level: 2 } });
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

  const { blok, red } = sastoyanie;

  return (
    <div ref={sloy} className="blokove">
      {editable && blok && myasta.blok && (
        <div
          className="blokove__lenta"
          role="toolbar"
          aria-label="Блок"
          style={{ top: Math.max(0, myasta.blok.top - 4), right: Math.max(4, myasta.blok.right) }}
        >
          <Buton
            ref={setPlus}
            etiket="Добави блок"
            ikona={IKONA_PLUS}
            aria-haspopup="menu"
            aria-expanded={menyu}
            onClick={() => setMenyu((sega) => !sega)}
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
          <Buton etiket="Изтриване" ikona={IKONA_IZTRIY} onClick={() => komanda().iztriyBlok(blok.pos).run()} />
        </div>
      )}

      {editable && red && myasta.red && (
        <div
          className="blokove__lenta blokove__lenta--red"
          role="toolbar"
          aria-label="Ред с колони"
          style={{ top: myasta.red.bottom + 4, left: Math.max(4, myasta.red.left) }}
        >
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

      {menyu && plus && (
        <MenyuNaBlokovete
          kotva={plus}
          onIzbor={izberiVid}
          onClose={() => {
            setMenyu(false);
            plus.focus();
          }}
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
  'aria-haspopup'?: 'menu';
  'aria-expanded'?: boolean;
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

interface MenyuProps {
  kotva: HTMLElement;
  onIzbor: (kod: string) => void;
  onClose: () => void;
}

/**
 * Менюто „+“: иконка и име на всеки блок. Над цялата страница (`popover`), за да не
 * го реже рамката на редактора; мястото се смята от бутона и не излиза от екрана.
 */
function MenyuNaBlokovete({ kotva, onIzbor, onClose }: MenyuProps) {
  const ref = useRef<HTMLDivElement>(null);

  useLayoutEffect(() => {
    const menyu = ref.current;

    if (!menyu) {
      return;
    }

    menyu.showPopover();

    const buton = kotva.getBoundingClientRect();
    const { width, height } = menyu.getBoundingClientRect();
    const v = (myasto: number, kray: number) => `${Math.max(6, Math.min(myasto, kray - 6))}px`;

    menyu.style.left = v(buton.right - width, window.innerWidth - width);
    menyu.style.top = v(buton.bottom + 6, window.innerHeight - height);
    menyu.querySelector<HTMLButtonElement>('[role="menuitem"]')?.focus();
  }, [kotva]);

  function klavish(event: ReactKeyboardEvent<HTMLDivElement>) {
    const tochki = [...(ref.current?.querySelectorAll<HTMLButtonElement>('[role="menuitem"]') ?? [])];
    const sega = tochki.indexOf(document.activeElement as HTMLButtonElement);

    const kam: Record<string, number> = {
      ArrowDown: (sega + 1) % tochki.length,
      ArrowUp: (sega - 1 + tochki.length) % tochki.length,
      Home: 0,
      End: tochki.length - 1,
    };

    if (event.key in kam) {
      event.preventDefault();
      tochki[kam[event.key]!]?.focus();
    } else if (event.key === 'Escape' || event.key === 'Tab') {
      event.preventDefault();
      onClose();
    }
  }

  return (
    <div
      ref={ref}
      className="blokove__menyu"
      popover="manual"
      role="menu"
      aria-label="Добави блок"
      onKeyDown={klavish}
    >
      {VIDOVE_BLOKOVE.map(({ kod, ime, ikona }) => (
        <ElementNaMenyuto key={kod} ikona={ikona} onClick={() => onIzbor(kod)}>
          {ime}
        </ElementNaMenyuto>
      ))}
      <Zatvarya onClose={onClose} menyu={ref} kotva={kotva} />
    </div>
  );
}

function ElementNaMenyuto({ ikona, onClick, children }: { ikona: string; onClick: () => void; children: ReactNode }) {
  return (
    <button type="button" role="menuitem" className="blokove__tochka" tabIndex={-1} onClick={onClick}>
      <Ikona path={ikona} size={18} />
      {children}
    </button>
  );
}

/** Клик извън менюто го затваря, както Esc. */
function Zatvarya({
  onClose,
  menyu,
  kotva,
}: {
  onClose: () => void;
  menyu: RefObject<HTMLDivElement | null>;
  kotva: HTMLElement;
}) {
  useEffect(() => {
    function izvan(event: PointerEvent) {
      const cel = event.target as Node;

      if (!menyu.current?.contains(cel) && !kotva.contains(cel)) {
        onClose();
      }
    }

    document.addEventListener('pointerdown', izvan, true);

    return () => document.removeEventListener('pointerdown', izvan, true);
  }, [onClose, menyu, kotva]);

  return null;
}
