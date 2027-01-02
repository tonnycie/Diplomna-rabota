import { useEffect, useId, useRef, useState } from 'react';
import type { FormEvent, ReactNode, RefObject } from 'react';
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
        <PopapZaOtvaryane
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

function PopapZaOtvaryane({
  sort,
  desc,
  list,
  onLoadAll,
  onClose,
}: TarsachkaNaProduktiProps & { onClose: () => void }) {
  return (
    <Popap
      title="Търсене на продукт"
      sort={sort}
      desc={desc}
      onClose={onClose}
      renderRow={(red) => (
        <Link
          to={`/produkti/${red.id}`}
          state={{ list } satisfies ProductLinkState}
          className="tars-prod__red"
        >
          <Red red={red} />
        </Link>
      )}
      loadAll={onLoadAll}
    />
  );
}

interface TarsachkaZaIzborProps {
  /** Списъкът, в който влиза избраното: „Добави към „…““. */
  listName: string;
  /** `id` на надписа до полето: екранният четец чува и двете. */
  labelledBy: string;
  /** Закачените и онези, които не може да се закачат тук. */
  taken: readonly string[];
  /** Отказът на последния запис. Табът е под попъпа и там не би се видял. */
  problem: string | null;
  onPick: (produkt: ProductListItem) => void;
  /** Бутонът, който отваря попъпа. Там се връща фокусът. */
  ref: RefObject<HTMLButtonElement | null>;
}

/**
 * Същата търсачка като избор (Р215): клик върху ред добавя продукта, а попъпът остава
 * отворен за следващия. Отваря я бутон, който прилича на поле: истинско поле тук би
 * искало да се пише на две места.
 */
export function TarsachkaZaIzbor({
  listName,
  labelledBy,
  taken,
  problem,
  onPick,
  ref,
}: TarsachkaZaIzborProps) {
  const [otvoren, setOtvoren] = useState(false);
  const id = useId();

  return (
    <>
      <button
        ref={ref}
        type="button"
        id={id}
        className="forma__vhod tars-prod__pole"
        aria-haspopup="dialog"
        aria-labelledby={`${labelledBy} ${id}`}
        onClick={() => setOtvoren(true)}
      >
        Търсене на продукт…
      </button>

      {otvoren && (
        <PopapZaIzbor
          listName={listName}
          taken={taken}
          problem={problem}
          onPick={onPick}
          onClose={() => {
            setOtvoren(false);
            ref.current?.focus();
          }}
        />
      )}
    </>
  );
}

function PopapZaIzbor({
  listName,
  taken,
  problem,
  onPick,
  onClose,
}: Omit<TarsachkaZaIzborProps, 'labelledBy' | 'ref'> & { onClose: () => void }) {
  const [posledno, setPosledno] = useState<string | null>(null);

  return (
    <Popap
      title={`Добави към „${listName}“`}
      showTitle
      sort="name"
      desc={false}
      onClose={onClose}
      // Новата дума е ново търсене: редът долу пак говори за него.
      onSearch={() => setPosledno(null)}
      note={
        problem ? (
          <span className="forma__greshka">{problem}</span>
        ) : (
          posledno && `Добавено: „${posledno}“.`
        )
      }
      renderRow={(red) => {
        const zaet = taken.includes(red.id);

        return (
          // `aria-disabled`, не `disabled`: добавеният ред държи фокуса, а изключен бутон
          // го губи и следващият Tab започва от началото.
          <button
            type="button"
            className="tars-prod__red"
            aria-disabled={zaet || undefined}
            onClick={() => {
              if (!zaet) {
                setPosledno(red.name);
                onPick(red);
              }
            }}
          >
            <Red red={red} taken={zaet} />
          </button>
        );
      }}
    />
  );
}

interface PopapZaAnalizaProps {
  /** „Един продукт“: клик избира и затваря. „Сравнение“: клик добавя, попъпът остава. */
  mnogo: boolean;
  /** Вече избраните — при „Сравнение“ стоят с „Добавено“. */
  izbrani: readonly string[];
  /** Таванът при „Сравнение“; стигнат ли е, другите редове чакат. */
  maks: number;
  onPick: (produkt: ProductListItem) => void;
  /** „Зареди всички резултати“: анализът за всички съвпадения. */
  onLoadAll?: (duma: string) => void;
  onClose: () => void;
  /**
   * „Анализи → Вариации“ (задача „Анализи → четири справки“, 6.2): само
   * продуктите в група и своите заглавия. Без него — „Продукти“, както досега.
   */
  variacii?: boolean;
}

/**
 * Режимът на „Анализи“ (задача „Анализи“, Етап 6): същият попъп със снимки.
 * „Един продукт“ избира и затваря; „Сравнение“ трупа до `maks` продукта и
 * остава отворен, като избора в „Свързани продукти“ (Р215).
 */
export function PopapZaAnaliza({ mnogo, izbrani, maks, onPick, onLoadAll, onClose, variacii = false }: PopapZaAnalizaProps) {
  const stignat = izbrani.length >= maks;
  const zaglavie = variacii
    ? mnogo ? `Сравнение: избери от 2 до ${maks} вариации` : 'Анализ на един модел'
    : mnogo ? `Сравнение: избери от 2 до ${maks} продукта` : 'Анализ на един продукт';

  return (
    <Popap
      title={zaglavie}
      showTitle
      sort="name"
      desc={false}
      samoSVariacii={variacii}
      onClose={onClose}
      note={mnogo && izbrani.length > 0 ? `Избрани: ${izbrani.length} от ${maks}.` : undefined}
      renderRow={(red) => {
        const zaet = izbrani.includes(red.id);
        const chaka = mnogo && !zaet && stignat;

        return (
          // `aria-disabled`, не `disabled`: фокусът остава на реда.
          <button
            type="button"
            className="tars-prod__red"
            aria-disabled={zaet || chaka || undefined}
            onClick={(sabitie) => {
              if (zaet || chaka) {
                return;
              }

              onPick(red);

              if (!mnogo) {
                sabitie.currentTarget.closest('dialog')?.close();
              }
            }}
          >
            <Red red={red} taken={mnogo && zaet} />
          </button>
        );
      }}
      loadAll={onLoadAll}
    />
  );
}

interface PopapZaVmakvaneProps {
  onPick: (produkt: ProductListItem) => void;
  onClose: () => void;
}

/**
 * Блокът „Продукт“ в статията (задача „Блог“, 3.2): търсене по име, клик избира
 * един продукт и затваря. Цената и видимостта после се четат от продукта.
 */
export function PopapZaVmakvane({ onPick, onClose }: PopapZaVmakvaneProps) {
  return (
    <Popap
      title="Вмъкни продукт"
      showTitle
      sort="name"
      desc={false}
      onClose={onClose}
      renderRow={(red) => (
        <button
          type="button"
          className="tars-prod__red"
          onClick={(sabitie) => {
            onPick(red);
            sabitie.currentTarget.closest('dialog')?.close();
          }}
        >
          <Red red={red} />
        </button>
      )}
    />
  );
}

interface PopapProps {
  title: string;
  /** Заглавието се и вижда: при избор трябва да се знае към кой от списъците. */
  showTitle?: boolean;
  sort: string | null;
  desc: boolean;
  onClose: () => void;
  onSearch?: () => void;
  /** Замества състоянието на търсенето, докато има какво да каже. */
  note?: ReactNode;
  renderRow: (red: ProductListItem) => ReactNode;
  /** „Зареди всички резултати“. Без него бутонът го няма и Enter не прави нищо. */
  loadAll?: (duma: string) => void;
  /** Само продуктите в група вариации (`hasVariations`). */
  samoSVariacii?: boolean;
}

/** Общото за двата режима: полето, търсенето и списъкът. */
function Popap({
  title,
  showTitle = false,
  sort,
  desc,
  onClose,
  onSearch,
  note,
  renderRow,
  loadAll,
  samoSVariacii = false,
}: PopapProps) {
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
    queryKey: samoSVariacii
      ? ['produkti', 'tarsachka', otlozhena, sort, desc, 'variacii']
      : ['produkti', 'tarsachka', otlozhena, sort, desc],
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
        hasVariations: samoSVariacii || undefined,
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

    // Другаде останалите ги дава бутонът долу; тук остава само по-точна дума.
    if (!loadAll && rezultat.total > rezultat.items.length) {
      sastoyanie += `. Показани са първите ${rezultat.items.length}, уточни търсенето.`;
    }
  } else if (zaTaziDuma && nameren.isError) {
    sastoyanie = 'Търсенето не се зареди. Опитай пак.';
  } else {
    sastoyanie = 'Търси…';
  }

  function izprati(event: FormEvent) {
    event.preventDefault();

    if (!loadAll) {
      return;
    }

    // Написаното в момента, не изчаканото: Enter веднага след последната
    // буква иначе зарежда предишната дума. Когато бутонът долу е
    // неактивен, браузърът не изпраща формата и с Enter.
    loadAll(duma);
    dialogRef.current?.close();
  }

  return (
    <dialog ref={dialogRef} className="tars-prod" aria-label={title} onClose={onClose}>
      <form className="tars-prod__forma" onSubmit={izprati}>
        {showTitle && <h2 className="tars-prod__zaglavie">{title}</h2>}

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
            onChange={(event) => {
              setTekst(event.target.value);
              onSearch?.();
            }}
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
              <li key={red.id}>{renderRow(red)}</li>
            ))}
          </ul>
        )}

        <div className="tars-prod__dolu">
          <p className="tars-prod__sastoyanie" role="status">
            {note || sastoyanie}
          </p>

          {loadAll && (
            <button
              type="submit"
              className="forma__but"
              disabled={!stiga || rezultat?.total === 0}
            >
              Зареди всички резултати
            </button>
          )}
        </div>
      </form>
    </dialog>
  );
}

/** Съдържанието на един намерен продукт. Дали целият ред е връзка или бутон, решава режимът. */
function Red({ red, taken = false }: { red: ProductListItem; taken?: boolean }) {
  return (
    <>
      {red.mainImageMediaAssetId ? (
        <img
          className="prod-plochka"
          src={`/media/${red.mainImageMediaAssetId}/thumb`}
          alt=""
          width={56}
          height={56}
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
        {taken ? (
          <span className="tars-prod__dobaveno">Добавено</span>
        ) : red.tracksStock ? (
          <span className={red.totalStock > 0 ? undefined : 'tars-prod__izcherpan'}>
            {red.totalStock > 0 ? `В наличност: ${red.totalStock}` : 'Изчерпан'}
          </span>
        ) : (
          // Без следене нулата не значи „изчерпан“ (Р207).
          <span>не се следи</span>
        )}
        <span className="tars-prod__cena">{cenoviObhvat(red)}</span>
      </span>
    </>
  );
}
