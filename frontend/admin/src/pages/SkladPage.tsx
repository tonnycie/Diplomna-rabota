import { useEffect, useRef, useState } from 'react';
import { useSearchParams } from 'react-router';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { evro } from '@shared/pari';

import { opishiGreshka } from '../api/greshki';
import { kogaTochno } from '../api/porachki';
import {
  IMENA_NA_DVIZHENIYA,
  PODSKAZKA_BEZ_DDS,
  TEKST_DOSTAVNA_CENA,
  dostavnaCenaOtPole,
  korigiray,
  otpishi,
  sasZnak,
  vzemiDvizheniya,
  vzemiSklada,
  zapishiDostavnaCena,
} from '../api/sklad';
import type { StockPage, StockRow } from '../api/sklad';
import { PoluchenaStoka } from '../components/PoluchenaStoka';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { obnoviProduktite } from '../hooks/useVrashtane';

import '../components/templates/FormPage.css';
import './TaksonomiyaForma.css';
import './Porachki.css';
import '../components/SkladProzorec.css';

const GOLEMINA = 50;

export function SkladPage() {
  const opashka = useQueryClient();

  // Адресът само отваря екрана: `q` попълва търсенето, а `dvizheniya` показва книгата на
  // един вариант. Оттам нататък екранът си е свой.
  const [adres] = useSearchParams();
  const [tarsene, setTarsene] = useState(() => adres.get('q') ?? '');
  const [igla, setIgla] = useState(() => tarsene.trim());
  const [chaka, setChaka] = useState(() => adres.get('dvizheniya'));
  const [filtar, setFiltar] = useState<'' | 'low' | 'out' | 'bez-cena'>('');
  const [stranica, setStranica] = useState(1);
  const [problem, setProblem] = useState<string | null>(null);
  const [dialog, setDialog] = useState<{
    red: StockRow;
    vid: 'korekciya' | 'otpisvane' | 'dostavka';
  } | null>(null);
  const [istoriya, setIstoriya] = useState<StockRow | null>(null);

  useEffect(() => {
    const chasovnik = window.setTimeout(() => {
      setIgla(tarsene.trim());
      setStranica(1);
    }, 300);

    return () => window.clearTimeout(chasovnik);
  }, [tarsene]);

  const { data, isPending, error, isPlaceholderData } = useQuery({
    queryKey: ['sklad', igla, filtar, stranica],
    queryFn: () =>
      vzemiSklada({
        q: igla || undefined,
        lowStock: filtar === 'low',
        outOfStock: filtar === 'out',
        withoutCost: filtar === 'bez-cena',
        page: stranica,
        pageSize: GOLEMINA,
      }),
    placeholderData: keepPreviousData,
  });

  // Веднъж, при първия прочетен списък. Вариант, който не е в него (в кошчето или при
  // изчерпаните продукти), просто не се отваря.
  if (chaka !== null && data && !isPlaceholderData) {
    setChaka(null);
    setIstoriya(data.items.find((red) => red.productVariantId === chaka) ?? null);
  }

  const columns: TableColumn<StockRow>[] = [
    {
      key: 'product',
      header: 'Продукт',
      render: (red) => (
        <div className="por-sp__produkt">
          <div>{red.productName}</div>
          {red.variantLabel !== null && <div className="por-sp__drebno">{red.variantLabel}</div>}
        </div>
      ),
    },
    {
      key: 'sku',
      header: 'Артикулен номер',
      render: (red) => red.sku ?? <span className="por-sp__drebno">няма</span>,
    },
    {
      key: 'stock',
      header: 'За продажба',
      align: 'right',
      render: (red) =>
        red.trackStock ? (
          <>
            <strong>{red.stock}</strong>
            {red.reserved !== null && red.reserved > 0 && (
              <div className="por-sp__drebno">+{red.reserved} запазени</div>
            )}
          </>
        ) : (
          <span className="por-sp__drebno">не се следи</span>
        ),
    },
    {
      key: 'threshold',
      header: 'Праг',
      align: 'right',
      render: (red) =>
        red.lowStockThreshold === null ? (
          // Казва се с думи, вместо да се показва нула, която изглежда като
          // праг. „Не се следи“ вече значи друго: че бройките не се броят (Р207).
          <span className="por-sp__drebno">без праг</span>
        ) : (
          red.lowStockThreshold
        ),
    },
    {
      // Направо в реда (Р327): продуктите са над 60, а диалог за всеки е мъчение.
      key: 'cost',
      header: 'Доставна цена',
      align: 'right',
      render: (red) => (
        <CenaVReda
          red={red}
          sledvasht={sledvashtiyat(data?.items ?? [], red.productVariantId)}
          zapazena={(sled) => {
            opashka.setQueryData<StockPage>(['sklad', igla, filtar, stranica], (predi) =>
              predi && {
                ...predi,
                items: predi.items.map((element) =>
                  element.productVariantId === sled.productVariantId
                    ? { ...element, costPrice: sled.costPrice }
                    : element),
              });
          }}
        />
      ),
    },
    {
      key: 'state',
      header: 'Състояние',
      render: (red) => <SkladZnak red={red} />,
    },
    {
      key: 'deystviya',
      header: '',
      align: 'right',
      render: (red) => (
        <div className="por-sp__deystviya">
          {/* Без следене сървърът отказва и трите. Движенията остават: те обясняват
              какво е било. */}
          <button
            type="button"
            className="forma__but forma__but--tih"
            disabled={!red.trackStock}
            onClick={() => setDialog({ red, vid: 'dostavka' })}
          >
            Получена стока
          </button>
          <button
            type="button"
            className="forma__but forma__but--tih"
            disabled={!red.trackStock}
            onClick={() => setDialog({ red, vid: 'korekciya' })}
          >
            Коригирай
          </button>
          <button
            type="button"
            className="forma__but forma__but--tih"
            disabled={!red.trackStock}
            onClick={() => setDialog({ red, vid: 'otpisvane' })}
          >
            Отпиши
          </button>
          <button
            type="button"
            className="forma__but forma__but--tih"
            onClick={() => setIstoriya(red)}
          >
            Движения
          </button>
        </div>
      ),
    },
  ];

  return (
    <>
      {problem && (
        <p className="por-deyst__problem" role="alert">
          {problem}
        </p>
      )}

      <DataTablePage
        title="Склад"
        description={`Бройките за продажба. Всяко число тук може да бъде обяснено с ред от книгата на движенията — затова корекцията иска причина. Доставната цена се пише направо в реда: Enter записва и минава на следващия, Esc отказва. ${PODSKAZKA_BEZ_DDS}`}
        filters={
          <select
            className="por-sp__filtar"
            aria-label="Кои продукти да се показват"
            value={filtar}
            onChange={(sabitie) => {
              setFiltar(sabitie.target.value as '' | 'low' | 'out' | 'bez-cena');
              setStranica(1);
            }}
          >
            <option value="">Всички продукти</option>
            <option value="low">Под прага</option>
            <option value="out">Изчерпани</option>
            <option value="bez-cena">Без доставна цена</option>
          </select>
        }
        search={tarsene}
        onSearchChange={setTarsene}
        searchPlaceholder="Продукт или артикулен номер…"
        columns={columns}
        rows={data?.items ?? []}
        rowId={(red) => red.productVariantId}
        sortKey={null}
        sortAsc={false}
        onSort={() => undefined}
        selectable={false}
        page={data?.page ?? stranica}
        pageSize={data?.pageSize ?? GOLEMINA}
        total={data?.total ?? 0}
        onPageChange={setStranica}
        emptyTitle={
          error ? 'Складът не се зареди' : isPending ? 'Зареждане…' : 'Няма такива продукти'
        }
        emptyHint={
          error
            ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
            : 'Промени търсенето или филтъра.'
        }
      />

      {dialog?.vid === 'dostavka' && (
        <PoluchenaStoka
          productId={dialog.red.productId}
          variantId={dialog.red.productVariantId}
          title={imeNaReda(dialog.red)}
          onShelf={dialog.red.onShelf ?? 0}
          onClose={() => setDialog(null)}
        />
      )}

      {dialog !== null && dialog.vid !== 'dostavka' && (
        <DvizhenieDialog
          red={dialog.red}
          vid={dialog.vid}
          onOtkaz={() => setDialog(null)}
          onGotovo={() => {
            setDialog(null);
            setProblem(null);
          }}
          onProblem={setProblem}
          // И при отказ: „наличността се промени“ значи, че редът на екрана е стар.
          onSettled={() => void obnoviProduktite(opashka, [dialog.red.productId])}
        />
      )}

      {istoriya !== null && (
        <IstoriyaDialog red={istoriya} onZatvori={() => setIstoriya(null)} />
      )}
    </>
  );
}

/** Следващият ред — Enter минава на неговото поле. */
function sledvashtiyat(redove: readonly StockRow[], id: string): string | null {
  const poziciya = redove.findIndex((red) => red.productVariantId === id);

  return poziciya >= 0 && poziciya + 1 < redove.length ? redove[poziciya + 1]!.productVariantId : null;
}

/**
 * Доставната цена в реда (Р327): Enter записва и минава на следващия ред, Esc връща
 * записаното, грешката е до полето. Записва се веднага, като „Получена стока“.
 */
function CenaVReda({
  red,
  sledvasht,
  zapazena,
}: {
  red: StockRow;
  sledvasht: string | null;
  zapazena: (sled: { productVariantId: string; costPrice: number | null }) => void;
}) {
  const zapisano = red.costPrice === null ? '' : red.costPrice.toFixed(2).replace('.', ',');
  const [tekst, setTekst] = useState(zapisano);
  const [greshka, setGreshka] = useState<string | null>(null);

  useEffect(() => {
    setTekst(zapisano);
  }, [zapisano]);

  const zapis = useMutation({
    mutationFn: (nova: number | null) => zapishiDostavnaCena(red.productVariantId, nova),
    onSuccess: (sled) => {
      setGreshka(null);
      zapazena(sled);

      if (sledvasht !== null) {
        document.querySelector<HTMLInputElement>(`[data-dostavna-cena="${sledvasht}"]`)?.focus();
      }
    },
    onError: (problem) => setGreshka(opishiGreshka(problem)),
  });

  function zapazi() {
    const nova = dostavnaCenaOtPole(tekst);

    if (nova === undefined) {
      setGreshka(TEKST_DOSTAVNA_CENA);
      return;
    }

    if (tekst === zapisano) {
      // Без промяна — само към следващия, без заявка.
      document.querySelector<HTMLInputElement>(`[data-dostavna-cena="${sledvasht}"]`)?.focus();
      return;
    }

    zapis.mutate(nova);
  }

  return (
    <div className="sklad-cena">
      <input
        className="forma__vhod sklad-cena__pole"
        type="text"
        inputMode="decimal"
        data-dostavna-cena={red.productVariantId}
        aria-label={`Доставна цена на ${imeNaReda(red)} (€, без ДДС)`}
        aria-invalid={greshka ? true : undefined}
        placeholder="няма"
        value={tekst}
        disabled={zapis.isPending}
        onChange={(sabitie) => {
          setTekst(sabitie.target.value);
          setGreshka(null);
        }}
        onKeyDown={(sabitie) => {
          if (sabitie.key === 'Enter') {
            sabitie.preventDefault();
            zapazi();
          } else if (sabitie.key === 'Escape') {
            sabitie.preventDefault();
            setTekst(zapisano);
            setGreshka(null);
          }
        }}
      />
      {greshka && <p className="forma__greshka sklad-cena__greshka" role="alert">{greshka}</p>}
    </div>
  );
}

function imeNaReda(red: StockRow): string {
  return red.variantLabel === null
    ? red.productName
    : `${red.productName} · ${red.variantLabel}`;
}

/**
 * Състоянието на наличността — три думи, не число.
 *
 * „12“ не казва нищо без прага до него; „на привършване“ казва всичко, което
 * търговецът търси, докато превърта списъка.
 */
function SkladZnak({ red }: { red: StockRow }) {
  if (red.izcherpan) {
    return (
      <span className="por-znak por-znak--spryana">
        <span className="por-znak__tochka" aria-hidden="true" />
        изчерпан
      </span>
    );
  }

  if (red.podPraga) {
    return (
      <span className="por-znak por-znak--nova">
        <span className="por-znak__tochka" aria-hidden="true" />
        на привършване
      </span>
    );
  }

  return (
    <span className="por-znak por-znak--gotova">
      <span className="por-znak__tochka" aria-hidden="true" />
      наличен
    </span>
  );
}

/**
 * Диалогът за ръчно движение.
 *
 * Корекцията иска ПРЕБРОЕНОТО на рафта (Р205): човек, който брои склада, знае
 * колко е преброил, не колко е разликата и не колко от него е обещано. Отписването
 * иска брой — то е друг въпрос: „стоката я няма“, не „сбъркали сме броенето“.
 *
 * И двете искат ПРИЧИНА. Причина, която не е задължителна, не се попълва — а
 * корекция без причина е загадка след месец.
 */
function DvizhenieDialog({
  red,
  vid,
  onOtkaz,
  onGotovo,
  onProblem,
  onSettled,
}: {
  red: StockRow;
  vid: 'korekciya' | 'otpisvane';
  onOtkaz: () => void;
  onGotovo: () => void;
  onProblem: (tekst: string) => void;
  onSettled: () => void;
}) {
  // Числото от отварянето на диалога: списъкът отзад се опреснява сам, докато човекът
  // брои.
  const [naRafta] = useState(red.onShelf);
  const [chislo, setChislo] = useState(vid === 'korekciya' ? (naRafta ?? 0) : 1);
  const [prichina, setPrichina] = useState('');

  const zapis = useMutation({
    mutationFn: () =>
      vid === 'korekciya'
        ? korigiray(red.productVariantId, chislo, prichina.trim(), naRafta)
        : otpishi(red.productVariantId, chislo, prichina.trim()),
    onSuccess: onGotovo,
    onError: (greshka) => {
      onProblem(opishiGreshka(greshka));
      onOtkaz();
    },
    onSettled,
  });

  const dialogRef = useRef<HTMLDialogElement>(null);

  // `<dialog>` + `showModal()` дава капан за фокуса, затъмнен фон и затваряне
  // с Esc наготово — същото като при купоните. Обикновен `div` изглежда като
  // диалог само докато някой не натисне Tab.
  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  const imeto = imeNaReda(red);

  return (
    <dialog
      className="taks-forma__dialog sklad-proz"
      ref={dialogRef}
      onClose={onOtkaz}
      aria-label={imeto}
    >
      <div>
        <h2 className="forma__zaglavie">
          {vid === 'korekciya' ? 'Корекция на наличността' : 'Отписване'}
        </h2>

        <p className="forma__opisanie">
          {imeto}.{' '}
          {vid === 'korekciya'
            ? raftat(naRafta, red.reserved)
            : `За продажба: ${red.stock} бр.`}
        </p>

        <div className="sklad-proz__poleta">
          <label className="forma__pole">
            <span className="forma__etiket">
              {vid === 'korekciya' ? 'Преброена наличност' : 'Колко бройки се отписват'}
            </span>
            <input
              type="number"
              className="forma__vhod"
              min={vid === 'korekciya' ? 0 : 1}
              value={chislo}
              onChange={(sabitie) => setChislo(Number(sabitie.target.value))}
            />
          </label>

          <label className="forma__pole">
            <span className="forma__etiket">Причина</span>
            <input
              type="text"
              className="forma__vhod"
              value={prichina}
              placeholder={
                vid === 'korekciya' ? 'Преброено в склада' : 'Повредена опаковка'
              }
              onChange={(sabitie) => setPrichina(sabitie.target.value)}
            />
            <span className="forma__podskazka">
              Причината влиза в книгата завинаги — пиши я така, както ще я четеш
              след година.
            </span>
          </label>
        </div>

        <div className="por-deyst">
          <button
            type="button"
            className="forma__but"
            disabled={zapis.isPending || prichina.trim() === ''}
            onClick={() => zapis.mutate()}
          >
            Запиши
          </button>

          <button type="button" className="forma__but forma__but--tih" onClick={onOtkaz}>
            Откажи
          </button>
        </div>
      </div>
    </dialog>
  );
}

/** Какво трябва да намери човекът на рафта, преди да започне да брои. */
function raftat(onShelf: number | null, reserved: number | null): string {
  const chakat = reserved
    ? `, от тях ${reserved} ${reserved === 1 ? 'чака' : 'чакат'} изпращане`
    : '';

  return `На рафта трябва да има ${onShelf}${chakat}.`;
}

/** Историята на ЕДИН вариант — книгата, прочетена отзад напред. */
function IstoriyaDialog({ red, onZatvori }: { red: StockRow; onZatvori: () => void }) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  const { data, isPending, error } = useQuery({
    queryKey: ['dvizheniya', red.productVariantId],
    queryFn: () => vzemiDvizheniya(red.productVariantId),
  });

  const imeto = imeNaReda(red);

  return (
    <dialog
      className="taks-forma__dialog sklad-proz"
      ref={dialogRef}
      onClose={onZatvori}
      aria-label={`Движения — ${imeto}`}
    >
      <div>
        <h2 className="forma__zaglavie">Движения</h2>
        <p className="forma__opisanie">{imeto}</p>

        {isPending && <p className="por-sp__drebno">Зареждане…</p>}

        {error && (
          <p className="por-deyst__problem" role="alert">
            {opishiGreshka(error)}
          </p>
        )}

        {data !== undefined && data.length === 0 && (
          <p className="por-sp__drebno">Няма движения по този продукт.</p>
        )}

        {data !== undefined && data.length > 0 && (
          <table className="por-det__redove">
            <thead>
              <tr>
                <th>Какво</th>
                <th>Защо</th>
                <th className="por-det__dyasno">Промяна</th>
                <th className="por-det__dyasno">За продажба</th>
              </tr>
            </thead>
            <tbody>
              {data.map((dvizhenie) => (
                <tr key={dvizhenie.id}>
                  <td>
                    <div>{IMENA_NA_DVIZHENIYA[dvizhenie.kind] ?? dvizhenie.kind}</div>
                    <div className="por-sp__drebno">{kogaTochno(dvizhenie.createdAt)}</div>
                  </td>
                  <td>
                    {dvizhenie.orderNumber !== null && <div>{dvizhenie.orderNumber}</div>}
                    {(dvizhenie.supplierName !== null || dvizhenie.unitCost !== null) && (
                      <div>
                        {[
                          dvizhenie.supplierName,
                          dvizhenie.unitCost === null ? null : `${evro(dvizhenie.unitCost)} за брой`,
                        ]
                          .filter(Boolean)
                          .join(' · ')}
                      </div>
                    )}
                    {dvizhenie.reason !== null && (
                      <div className="por-sp__drebno">{dvizhenie.reason}</div>
                    )}
                    {dvizhenie.userEmail !== null && (
                      <div className="por-sp__drebno">{dvizhenie.userEmail}</div>
                    )}
                  </td>
                  <td className="por-det__dyasno">
                    {sasZnak(dvizhenie.quantity)}
                  </td>
                  <td className="por-det__dyasno">{dvizhenie.stockAfter}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}

        <div className="por-deyst">
          <button type="button" className="forma__but forma__but--tih" onClick={onZatvori}>
            Затвори
          </button>
        </div>
      </div>
    </dialog>
  );
}
