import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';

import type { ProductLinkState } from '../adresNaProduktite';
import { cenoviObhvat, tarsiProdukti } from '../api/produkti';
import type { ProductListItem } from '../api/produkti';
import { useOtlozheno } from '../hooks/useOtlozheno';

// `forma__*` са от листа на шаблона `FormPage`, а екранът с таблица не го
// внася.
import './templates/FormPage.css';
import './TarsachkaNaProdukti.css';

const NAY_MALKO_ZNACI = 2;
const NAY_MNOGO_REZULTATI = 8;

interface TarsachkaNaProduktiProps {
  /** Подредбата на таблицата: първите осем тук са първите осем и там. */
  sort: string | null;
  desc: boolean;
  /** Адресът на списъка, в който „Отказ“ от продукта трябва да върне. */
  list: string;
  onLoadAll: (duma: string) => void;
}

/** Лупичката и попъпът за търсене на продукт (Р175). */
export function TarsachkaNaProdukti(props: TarsachkaNaProduktiProps) {
  const [otvoren, setOtvoren] = useState(false);
  const lupaRef = useRef<HTMLButtonElement>(null);

  return (
    <>
      <button
        ref={lupaRef}
        type="button"
        className="tars-prod__lupa"
        aria-label="Търсене на продукт"
        aria-haspopup="dialog"
        onClick={() => setOtvoren(true)}
      >
        <svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="none"
          stroke="currentColor" strokeWidth={1.8} strokeLinecap="round">
          <circle cx="11" cy="11" r="7" />
          <path d="M16.5 16.5L21 21" />
        </svg>
      </button>

      {/* Рисува се само докато е отворен: при всяко отваряне полето е празно,
          а затворен попъп не праща заявки. */}
      {otvoren && (
        <Popap
          {...props}
          onClose={() => {
            setOtvoren(false);

            // Браузърът връща фокуса на онова, което го е имало. Safari обаче
            // не дава фокус на бутон при клик, затова се казва изрично.
            lupaRef.current?.focus();
          }}
        />
      )}
    </>
  );
}

function Popap({
  sort,
  desc,
  list,
  onLoadAll,
  onClose,
}: TarsachkaNaProduktiProps & { onClose: () => void }) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const poleRef = useRef<HTMLInputElement>(null);
  const [tekst, setTekst] = useState('');

  const duma = tekst.trim();
  const otlozhena = useOtlozheno(duma);
  const stiga = duma.length >= NAY_MALKO_ZNACI;

  useEffect(() => {
    dialogRef.current?.showModal();
    poleRef.current?.focus();
  }, []);

  // Във всички продукти без кошчето, без филтрите на таблицата: забравен
  // филтър не бива да скрива съществуващ продукт (Р175).
  const nameren = useQuery({
    queryKey: ['produkti', 'tarsachka', otlozhena, sort, desc],
    queryFn: () =>
      tarsiProdukti({
        search: otlozhena,
        categoryId: '',
        includeSubcategories: false,
        brandId: '',
        tagId: '',
        kind: '',
        status: '',
        lowStock: '',
        sort,
        desc,
        page: 1,
        pageSize: NAY_MNOGO_REZULTATI,
      }),
    enabled: otlozhena.length >= NAY_MALKO_ZNACI,
  });

  // Отговорът е за написаното само когато изчакването е свършило. Дотогава
  // резултатите на предишната дума не стоят под новата.
  const zaTaziDuma = stiga && duma === otlozhena;
  const rezultat = zaTaziDuma ? nameren.data : undefined;

  let sastoyanie: string;

  if (!stiga) {
    sastoyanie = `Напиши поне ${NAY_MALKO_ZNACI} знака.`;
  } else if (rezultat) {
    sastoyanie =
      rezultat.total === 0 ? `Няма продукти по „${duma}“.` : `Намерени: ${rezultat.total}`;
  } else if (zaTaziDuma && nameren.isError) {
    sastoyanie = 'Търсенето не се зареди. Опитай пак.';
  } else {
    sastoyanie = 'Търси…';
  }

  return (
    <dialog
      ref={dialogRef}
      className="tars-prod"
      aria-label="Търсене на продукт"
      onClose={onClose}
    >
      <form
        className="tars-prod__forma"
        onSubmit={(event) => {
          event.preventDefault();

          // Написаното в момента, не изчаканото: Enter веднага след последната
          // буква иначе зарежда предишната дума. Когато бутонът долу е
          // неактивен, браузърът не изпраща формата и с Enter.
          onLoadAll(duma);
          dialogRef.current?.close();
        }}
      >
        <div className="tars-prod__gore">
          {/* `text`, не `search`: при `search` първият Esc само изпразва
              полето и попъпът остава отворен. */}
          <input
            ref={poleRef}
            className="forma__vhod"
            type="text"
            inputMode="search"
            autoComplete="off"
            spellCheck={false}
            value={tekst}
            placeholder="Въведи продукт"
            aria-label="Въведи продукт"
            onChange={(event) => setTekst(event.target.value)}
          />

          <button
            type="button"
            className="forma__but forma__but--tih"
            onClick={() => dialogRef.current?.close()}
          >
            Затвори
          </button>
        </div>

        {rezultat && rezultat.items.length > 0 && (
          <ul className="tars-prod__spisak">
            {rezultat.items.map((red) => (
              <li key={red.id}>
                <Red red={red} list={list} />
              </li>
            ))}
          </ul>
        )}

        <div className="tars-prod__dolu">
          <p className="tars-prod__sastoyanie" role="status">
            {sastoyanie}
          </p>

          <button type="submit" className="forma__but" disabled={!stiga || rezultat?.total === 0}>
            Зареди всички резултати
          </button>
        </div>
      </form>
    </dialog>
  );
}

/** Един намерен продукт. Целият ред е връзка. */
function Red({ red, list }: { red: ProductListItem; list: string }) {
  return (
    <Link
      to={`/produkti/${red.id}`}
      state={{ list } satisfies ProductLinkState}
      className="tars-prod__red"
    >
      {red.mainImageMediaAssetId ? (
        <img
          className="prod-plochka"
          src={`/media/${red.mainImageMediaAssetId}/thumb`}
          alt=""
          width={40}
          height={40}
        />
      ) : (
        <span className="prod-plochka prod-plochka--prazna" aria-hidden="true" />
      )}

      <span className="tars-prod__ime">
        {red.name}
        <span className="tars-prod__drebno">
          Код {red.firstSku ?? '—'}
          {red.skuCount > 1 && ` +${red.skuCount - 1}`} · {red.categoryName}
        </span>
      </span>

      <span className="tars-prod__chisla">
        {red.tracksStock ? (
          <span className={red.totalStock > 0 ? undefined : 'tars-prod__izcherpan'}>
            {red.totalStock > 0 ? `В наличност: ${red.totalStock}` : 'Изчерпан'}
          </span>
        ) : (
          // Без следене нулата не значи „изчерпан“ (Р207).
          <span>не се следи</span>
        )}
        <span className="tars-prod__cena">{cenoviObhvat(red)}</span>
      </span>
    </Link>
  );
}
