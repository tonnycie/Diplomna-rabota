import { useEffect, useId, useMemo, useRef, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { evro } from '@shared/pari';

import {
  MAKS_PRODUKTI,
  napishiAnalizite,
  prochetiAnalizite,
  zaSarvara,
} from '../adresNaAnalizite';
import type { AnaliziAdres, Podredba, Pokazatel } from '../adresNaAnalizite';
import {
  obobshtenieNaProduktite,
  svaliAnalizaNaProduktite,
  tablicaNaProduktite,
} from '../api/analizi';
import type { ProductReportRow, ReportCard } from '../api/analizi';
import { ApiError } from '../api/client';
import { POLICIES, useAuth } from '../auth/AuthProvider';
import { GrafikaPoVreme } from '../components/GrafikaPoVreme';
import type { LiniyaNaGrafikata } from '../components/GrafikaPoVreme';
import { IzborNaPeriod } from '../components/IzborNaPeriod';
import { SadarzhanieNaIzgleda } from '../components/NastroykiNaIzgleda';
import { Pomosht } from '../components/Pomosht';
import { PopapZaAnaliza } from '../components/TarsachkaNaProdukti';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useIzgled } from '../hooks/useIzgled';
import { podrazbiranIzgled } from '../izgledNaTablica';
import { NADPISI_NA_PERIODITE, NADPISI_NA_SRAVNENIYATA, obhvatVTekst } from '../periodVTekst';

import '../components/templates/FormPage.css';
import './Produkti.css';
import './AnaliziProdukti.css';

/** Петте цвята за „Сравнение“, в реда на избора — токени, редът е проверен. */
function cvyatNa(index: number | undefined): string {
  return CVETOVE_NA_PRODUKTITE[index ?? 0] ?? 'var(--grafika-1)';
}

const CVETOVE_NA_PRODUKTITE = [
  'var(--grafika-1)',
  'var(--grafika-2)',
  'var(--grafika-3)',
  'var(--grafika-4)',
  'var(--grafika-5)',
];

const NADPISI_NA_POKAZATELITE: Record<Pokazatel, string> = {
  items: 'Разпродадени продукти',
  net: 'Чисти продажби',
  orders: 'Поръчки',
};

/** Колоните, които се скриват; заглавието на продукта не се скрива. */
const SKRIVAEMI_KOLONI = [
  { key: 'sku', header: 'Код', visible: true },
  { key: 'items', header: 'Разпродадени продукти', visible: true },
  { key: 'net', header: 'Чисти продажби', visible: true },
  { key: 'orders', header: 'Поръчки', visible: true },
  { key: 'categories', header: 'Категория', visible: true },
  { key: 'variations', header: 'Вариации', visible: true },
  { key: 'stock', header: 'Наличност', visible: true },
] as const;

const PODRAZBIRAN_IZGLED = podrazbiranIzgled(SKRIVAEMI_KOLONI, 25);

/** Колоната към полето за подредба на сървъра. */
const PODREDBA_NA_KOLONA: Record<string, Podredba> = {
  name: 'name',
  sku: 'sku',
  items: 'items',
  net: 'net',
  orders: 'orders',
  stock: 'stock',
};

const chislo = new Intl.NumberFormat('bg-BG');

function formatirai(pokazatel: Pokazatel, stoynost: number): string {
  return pokazatel === 'net' ? evro(stoynost) : chislo.format(stoynost);
}

/** „1 продукт“ / „8 продукта“ — правилното единствено число. */
function broyS(broy: number, edno: string, mnogo: string): string {
  return `${chislo.format(broy)} ${broy === 1 ? edno : mnogo}`;
}

function klyuchNaRed(red: ProductReportRow): string {
  return red.productId ?? `n:${red.name}:${red.sku ?? ''}`;
}

/**
 * „Анализи → Продукти“ (задача „Анализи“, Етапи 4–6): кой продукт колко се
 * продава и по-добре ли е от преди.
 *
 * Всички числа идват готови от сървъра. Изборът живее в адреса, за да
 * издържа опресняване, „Назад“ и изпращане на връзка.
 */
export function AnaliziProduktiPage() {
  const { hasPolicy, user } = useAuth();
  const [parametri] = useSearchParams();
  const navigiray = useNavigate();
  const kesh = useQueryClient();

  // Търсачката и „Показване“ четат `GET /api/products`, който е под
  // „служител“; връзката към категория води до екран под „каталог“.
  const mozheProdukti = hasPolicy(POLICIES.staff);
  const mozheKategorii = hasPolicy(POLICIES.catalog);

  const adres = useMemo(() => prochetiAnalizite(parametri), [parametri]);
  const [izgled, setIzgled] = useIzgled('analizi-produkti', user?.id, PODRAZBIRAN_IZGLED);

  /**
   * „Обновяване“ и смяната на продукт са нова стъпка в историята; показателят,
   * групирането, видът, подредбата и страницата заменят текущата, за да не
   * иска „Назад“ десет натискания.
   */
  function smeni(promeni: Partial<AnaliziAdres>, novaStapka: boolean) {
    navigiray(napishiAnalizite({ ...adres, ...promeni }), { replace: !novaStapka });
  }

  // --- Данните ---------------------------------------------------------------

  const zaObobshtenieto = zaSarvara(adres, { grupa: true });
  const zaTablicata = zaSarvara(adres, {
    podredba: true,
    stranica: adres.stranica,
    pageSize: izgled.pageSize,
  });

  // Ключът е заявката: закъснял отговор за стар избор отива в стария ключ и
  // не замества новия. Докато новите данни пътуват, старите стоят приглушени.
  const obobshtenie = useQuery({
    queryKey: ['analizi', 'produkti', 'obobshtenie', zaObobshtenieto],
    queryFn: () => obobshtenieNaProduktite(zaObobshtenieto),
    placeholderData: (predishni) => predishni,
  });

  const tablica = useQuery({
    queryKey: ['analizi', 'produkti', 'tablica', zaTablicata],
    queryFn: () => tablicaNaProduktite(zaTablicata),
    placeholderData: (predishni) => predishni,
  });

  const danni = obobshtenie.data;
  const stranica = tablica.data;

  // --- Имената и цветовете на избраните продукти ------------------------

  const [imena, setImena] = useState<Record<string, string>>({});
  const cvetove = useRef(new Map<string, number>());

  const izvestniImena: Record<string, string> = { ...imena };

  for (const seriya of danni?.productSeries ?? []) {
    izvestniImena[seriya.productId] ??= seriya.name;
  }

  for (const red of stranica?.items ?? []) {
    if (red.productId) {
      izvestniImena[red.productId] ??= red.name;
    }
  }

  // Махне ли се продукт, останалите пазят цвета си до презареждане: новият
  // взима първия цвят, който никой от избраните не ползва.
  for (const id of adres.produkti) {
    if (!cvetove.current.has(id)) {
      const zaeti = adres.produkti
        .map((drug) => cvetove.current.get(drug))
        .filter((index) => index !== undefined);
      const svoboden = CVETOVE_NA_PRODUKTITE.findIndex((_cvyat, index) => !zaeti.includes(index));

      cvetove.current.set(id, svoboden === -1 ? 0 : svoboden);
    }
  }

  // --- Отметките в таблицата ----------------------------------------------------

  const [otmetnati, setOtmetnati] = useState<string[]>([]);

  // Изборът е за точно този списък (механизмът от „Поръчки“, Р174): смени ли
  // се той по какъвто и да е път, отметките се чистят.
  const [predishnaTablica, setPredishnaTablica] = useState(zaTablicata);

  if (predishnaTablica !== zaTablicata) {
    setPredishnaTablica(zaTablicata);
    setOtmetnati([]);
  }

  const zaSravnenie = otmetnati.filter((id) => !id.startsWith('n:'));
  const sravnenieAktivno = zaSravnenie.length >= 2 && zaSravnenie.length <= MAKS_PRODUKTI;

  // --- Попъпите -----------------------------------------------------------------

  const [popap, setPopap] = useState<'edin' | 'mnogo' | null>(null);
  const [chernova, setChernova] = useState<string[]>([]);

  function izberiProdukti(idta: string[]) {
    smeni({ produkti: idta, tarsene: '', stranica: 1 }, true);
  }

  // --- Изтеглянето ------------------------------------------------------------

  const [svalya, setSvalya] = useState(false);
  const [greshkaPriSvalyane, setGreshkaPriSvalyane] = useState<string | null>(null);

  async function izteglyane() {
    setSvalya(true);
    setGreshkaPriSvalyane(null);

    try {
      await svaliAnalizaNaProduktite(zaSarvara(adres, { podredba: true }));
    } catch (greshka) {
      setGreshkaPriSvalyane(
        greshka instanceof ApiError ? greshka.message : 'Файлът не се изтегли. Опитай пак.',
      );
    } finally {
      setSvalya(false);
    }
  }

  // --- Колоните ------------------------------------------------------------------

  const [razgarnati, setRazgarnati] = useState<string[]>([]);

  const vsichkiKoloni: TableColumn<ProductReportRow>[] = [
    {
      key: 'name',
      header: 'Заглавие на продукта',
      sortable: true,
      render: (red) => (
        <span className="anl-produkt">
          {red.imageMediaAssetId ? (
            <img
              className="prod-plochka"
              src={`/media/${red.imageMediaAssetId}/thumb`}
              alt=""
              width={40}
              height={40}
            />
          ) : (
            <span className="prod-plochka prod-plochka--prazna" aria-hidden="true" />
          )}
          <span className="anl-produkt__ime">
            {red.exists && red.productId && mozheProdukti ? (
              <Link to={`/produkti/${red.productId}`}>{red.name}</Link>
            ) : (
              <span>{red.name}</span>
            )}
            {!red.exists && <small className="anl-belezhka">изтрит</small>}
            {red.inTrash && <small className="anl-belezhka">в кошчето</small>}
          </span>
        </span>
      ),
    },
    { key: 'sku', header: 'Код', sortable: true, render: (red) => red.sku || '—' },
    {
      key: 'items',
      header: 'Разпродадени продукти',
      sortable: true,
      align: 'right',
      render: (red) => chislo.format(red.items),
    },
    {
      key: 'net',
      header: 'Чисти продажби',
      sortable: true,
      align: 'right',
      render: (red) => evro(red.net),
    },
    {
      key: 'orders',
      header: 'Поръчки',
      sortable: true,
      align: 'right',
      render: (red) => chislo.format(red.orders),
    },
    {
      key: 'categories',
      header: 'Категория',
      render: (red) => (
        <KletkaKategorii
          red={red}
          mozheVrazka={mozheKategorii}
          razgarnata={razgarnati.includes(klyuchNaRed(red))}
          onRazgarni={() => setRazgarnati((predi) => (
            predi.includes(klyuchNaRed(red))
              ? predi.filter((klyuch) => klyuch !== klyuchNaRed(red))
              : [...predi, klyuchNaRed(red)]))}
        />
      ),
    },
    {
      key: 'variations',
      header: 'Вариации',
      align: 'right',
      render: (red) => (red.exists ? chislo.format(red.variations) : '—'),
    },
    {
      key: 'stock',
      header: 'Наличност',
      sortable: true,
      align: 'right',
      render: (red) => {
        if (!red.exists) {
          return '—';
        }

        if (!red.tracksStock) {
          return 'Не се следи';
        }

        return red.stock > 0 ? chislo.format(red.stock) : 'Изчерпан';
      },
    },
  ];

  const koloni = vsichkiKoloni.filter(
    (kolona) => kolona.key === 'name' || izgled.columns[kolona.key] !== false,
  );

  function smeniKolona(klyuch: string, vidima: boolean) {
    setIzgled({ ...izgled, columns: { ...izgled.columns, [klyuch]: vidima } });

    // Скрита подредена колона връща подредбата към показателя.
    if (!vidima && PODREDBA_NA_KOLONA[klyuch] === adres.podredba) {
      smeni({ podredba: adres.pokazatel, posoka: 'desc', stranica: 1 }, false);
    }
  }

  // --- Показване ------------------------------------------------------------------

  const pokazvane = adres.produkti.length === 0
    ? 'vsichki'
    : adres.produkti.length === 1
      ? 'edin'
      : 'sravnenie';

  function mahniProdukt(id: string) {
    // Махнат ли се до един — „Един продукт“; без нито един — „Всички продукти“.
    izberiProdukti(adres.produkti.filter((drug) => drug !== id));
  }

  // --- Графиката --------------------------------------------------------------

  const linii: LiniyaNaGrafikata[] = [];

  if (danni && danni.productSeries.length >= 2) {
    for (const seriya of danni.productSeries) {
      linii.push({
        klyuch: seriya.productId,
        ime: seriya.name,
        obshto: formatirai(adres.pokazatel, seriya[adres.pokazatel]),
        cvyat: cvyatNa(cvetove.current.get(seriya.productId)),
        tochki: seriya.points,
      });
    }
  } else if (danni) {
    const karta = danni.cards[adres.pokazatel];

    linii.push(
      {
        klyuch: 'period',
        ime: `${NADPISI_NA_PERIODITE[adres.period]} (${obhvatVTekst(danni.period.from, danni.period.to)})`,
        obshto: formatirai(adres.pokazatel, karta.value),
        cvyat: 'var(--grafika-tekusht)',
        tochki: danni.points,
      },
      {
        klyuch: 'sravnenie',
        ime: `${NADPISI_NA_SRAVNENIYATA[adres.sravnenie]} (${obhvatVTekst(danni.comparison.from, danni.comparison.to)})`,
        obshto: formatirai(adres.pokazatel, karta.previous),
        cvyat: 'var(--grafika-sravnenie)',
        tochki: danni.comparisonPoints,
      },
    );
  }

  // --- Състоянията ------------------------------------------------------------------

  const imaFiltar = adres.produkti.length > 0;
  const prazno = stranica !== undefined && stranica.items.length === 0 && !imaFiltar;
  const totals = stranica?.totals;

  const statusBar = (
    <div className="anl-gore">
      <div className="anl-filtri">
        <IzborNaPeriod
          izbran={{ period: adres.period, ot: adres.ot, do: adres.do, sravnenie: adres.sravnenie }}
          otSarvara={danni ? { today: danni.today, period: danni.period, comparison: danni.comparison } : null}
          onObnovi={(izbor) => {
            const nov = napishiAnalizite({
              ...adres,
              period: izbor.period as AnaliziAdres['period'],
              ot: izbor.ot,
              do: izbor.do,
              sravnenie: izbor.sravnenie,
              stranica: 1,
            });

            // С непроменен избор пак се чете наново: картите, графиката и
            // таблицата наведнъж.
            if (nov === napishiAnalizite(adres)) {
              void kesh.invalidateQueries({ queryKey: ['analizi', 'produkti'] });
            } else {
              navigiray(nov);
            }
          }}
        />

        {mozheProdukti && (
          <div className="anl-pokazvane">
            <label className="anl-pokazvane__etiket" htmlFor="anl-pokazvane">Показване</label>
            <select
              id="anl-pokazvane"
              className="anl-pokazvane__izbor"
              value={pokazvane}
              onChange={(sabitie) => {
                const nov = sabitie.target.value;

                if (nov === 'vsichki') {
                  izberiProdukti([]);
                } else if (nov === 'edin') {
                  setPopap('edin');
                } else {
                  setChernova(adres.produkti);
                  setPopap('mnogo');
                }
              }}
            >
              <option value="vsichki">Всички продукти</option>
              <option value="edin">Един продукт</option>
              <option value="sravnenie">Сравнение</option>
            </select>

            {adres.produkti.length > 0 && (
              <ul className="anl-chipove" aria-label="Избрани продукти">
                {adres.produkti.map((id) => (
                  <li key={id} className="anl-chip">
                    {adres.produkti.length >= 2 && (
                      <span
                        className="grafika__znak"
                        style={{ background: cvyatNa(cvetove.current.get(id)) }}
                        aria-hidden="true"
                      />
                    )}
                    <span>{izvestniImena[id] ?? 'Продукт'}</span>
                    <button
                      type="button"
                      className="anl-chip__mahni"
                      aria-label={`Махни „${izvestniImena[id] ?? 'продукта'}“`}
                      onClick={() => mahniProdukt(id)}
                    >
                      ✕
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}
      </div>

      {obobshtenie.isError && !danni ? (
        <Greshka
          tekst={greshkaVTekst(obobshtenie.error, 'Картите и графиката не се заредиха.')}
          onPak={() => void obobshtenie.refetch()}
          // Отказ за самия избор (бъдещ ден в изпратена връзка, над 400 дни):
          // без отговор полето за период няма „днес“ и не се отваря, затова
          // изходът е тук.
          onPodrazbirane={
            obobshtenie.error instanceof ApiError && obobshtenie.error.code?.startsWith('report.')
              ? () => navigiray(napishiAnalizite({ ...adres, period: 'month', ot: '', do: '', stranica: 1 }))
              : undefined
          }
        />
      ) : (
        <div className={obobshtenie.isFetching && danni ? 'anl-karti-i-grafika anl-prigusheno' : 'anl-karti-i-grafika'}>
          {obobshtenie.isError && (
            <Greshka
              tekst={greshkaVTekst(obobshtenie.error, 'Картите и графиката не се обновиха.')}
              onPak={() => void obobshtenie.refetch()}
            />
          )}

          <div className="anl-karti">
            {(['items', 'net', 'orders'] as const).map((pokazatel) => (
              <Karta
                key={pokazatel}
                pokazatel={pokazatel}
                karta={danni?.cards[pokazatel]}
                izbrana={adres.pokazatel === pokazatel}
                onIzberi={() =>
                  // Картата сменя графиката И подредбата на таблицата.
                  smeni({ pokazatel, podredba: pokazatel, posoka: 'desc', stranica: 1 }, false)}
              />
            ))}
          </div>

          {danni ? (
            <GrafikaPoVreme
              zaglavie={NADPISI_NA_POKAZATELITE[adres.pokazatel]}
              pokazatel={adres.pokazatel}
              linii={linii}
              formatirai={(stoynost) => formatirai(adres.pokazatel, stoynost)}
              grupa={danni.group}
              razresheni={danni.allowedGroups}
              onGrupa={(grupa) => smeni({ grupa }, false)}
              vid={adres.vid}
              onVid={(vid) => smeni({ vid }, false)}
            />
          ) : (
            <div className="anl-grafika-chaka" aria-busy="true" />
          )}
        </div>
      )}
    </div>
  );

  const filtri = (
    <div className="anl-lenta">
      <span className="anl-lenta__ime">Продукти</span>

      <span className="anl-sravni">
        <button
          type="button"
          className="forma__but"
          disabled={!sravnenieAktivno}
          aria-describedby={!sravnenieAktivno ? 'anl-sravni-zashto' : undefined}
          onClick={() => izberiProdukti(zaSravnenie)}
        >
          Сравнение
        </button>
        <small id="anl-sravni-zashto" className="anl-sravni__zashto">
          {zaSravnenie.length > MAKS_PRODUKTI
            ? `Сравняват се до ${MAKS_PRODUKTI} продукта — отметнати са ${zaSravnenie.length}.`
            : zaSravnenie.length === 1
              ? 'Отметни поне още един продукт.'
              : ''}
        </small>
      </span>

      {mozheProdukti && (
        <button
          type="button"
          className="forma__vhod anl-tarsachka"
          aria-haspopup="dialog"
          onClick={() => setPopap('edin')}
        >
          <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none"
            stroke="currentColor" strokeWidth={1.8} strokeLinecap="round">
            <circle cx="11" cy="11" r="7" />
            <path d="M16.5 16.5L21 21" />
          </svg>
          <span>Търсене на продукт…</span>
        </button>
      )}

      <button
        type="button"
        className="forma__but anl-izteglyane"
        disabled={svalya}
        aria-busy={svalya || undefined}
        onClick={() => void izteglyane()}
      >
        <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none"
          stroke="currentColor" strokeWidth={1.8} strokeLinecap="round" strokeLinejoin="round">
          <path d="M12 4v11" />
          <path d="M7 10l5 5 5-5" />
          <path d="M5 20h14" />
        </svg>
        {svalya ? 'Изтегля се…' : 'Изтегляне'}
      </button>

      <MenyuTriTochki
        columns={SKRIVAEMI_KOLONI}
        view={izgled}
        onColumnToggle={smeniKolona}
        onPageSizeChange={(pageSize) => {
          setIzgled({ ...izgled, pageSize });
          smeni({ stranica: 1 }, false);
        }}
      />
    </div>
  );

  const rezultati = (
    <>
      {adres.tarsene && (
        <p className="prod-rezultati">
          Резултати за „{adres.tarsene}“
          <button
            type="button"
            className="prod-tih-but"
            onClick={() => smeni({ tarsene: '', stranica: 1 }, true)}
          >
            Изчисти търсенето
          </button>
        </p>
      )}
      {greshkaPriSvalyane && (
        <p className="forma__greshka" role="alert">{greshkaPriSvalyane}</p>
      )}
      {/* Отказ за самия избор вече е казан горе, с изхода към подразбирането. */}
      {tablica.isError && !(tablica.error instanceof ApiError && tablica.error.code?.startsWith('report.')) && (
        <Greshka
          tekst={greshkaVTekst(tablica.error, 'Таблицата не се зареди.')}
          onPak={() => void tablica.refetch()}
        />
      )}
    </>
  );

  return (
    <div className={tablica.isFetching && stranica ? 'anl anl--tablica-chaka' : 'anl'}>
      <DataTablePage
        title="Продукти"
        statusBar={statusBar}
        filters={filtri}
        resultsNote={rezultati}
        columns={koloni}
        rows={stranica?.items ?? []}
        rowId={klyuchNaRed}
        rowLabel={(red) => red.name}
        sortKey={adres.podredba}
        sortAsc={adres.posoka === 'asc'}
        onSort={(klyuch) => {
          const pole = PODREDBA_NA_KOLONA[klyuch];

          if (!pole) {
            return;
          }

          // Подредена от заглавието таблица не сменя графиката.
          smeni(
            {
              podredba: pole,
              posoka: pole === adres.podredba && adres.posoka === 'desc' ? 'asc' : 'desc',
              stranica: 1,
            },
            false,
          );
        }}
        selected={otmetnati}
        onSelectedChange={setOtmetnati}
        page={adres.stranica}
        pageSize={izgled.pageSize}
        total={stranica?.total ?? 0}
        onPageChange={(nova) => smeni({ stranica: nova }, false)}
        emptyTitle={
          stranica === undefined
            ? tablica.isError ? 'Таблицата не се зареди' : 'Зареждане…'
            : prazno ? 'Няма продажби за този период.' : 'Няма продукти по този избор.'
        }
        emptyHint={
          stranica === undefined
            ? ''
            : prazno
              ? 'Избери друг период или друго сравнение.'
              : 'Промени търсенето или избора на продукти.'
        }
        highlightKey={adres.podredba}
        summaryRow={
          totals && totals.products > 0 ? (
            <span className="anl-sbor">
              <strong>{broyS(totals.products, 'продукт', 'продукта')}</strong>
              {' · '}
              <strong>{broyS(totals.items, 'бройка', 'бройки')}</strong>
              {' · '}
              <strong>{evro(totals.net)}</strong> чисти продажби
              {' · '}
              <strong>{broyS(totals.orders, 'поръчка', 'поръчки')}</strong>
            </span>
          ) : undefined
        }
      />

      {popap === 'edin' && (
        <PopapZaAnaliza
          mnogo={false}
          izbrani={adres.produkti}
          maks={1}
          onPick={(produkt) => {
            setImena((predi) => ({ ...predi, [produkt.id]: produkt.name }));
            izberiProdukti([produkt.id]);
          }}
          onLoadAll={(duma) => smeni({ produkti: [], tarsene: duma, stranica: 1 }, true)}
          onClose={() => setPopap(null)}
        />
      )}

      {popap === 'mnogo' && (
        <PopapZaAnaliza
          mnogo
          izbrani={chernova}
          maks={MAKS_PRODUKTI}
          onPick={(produkt) => {
            setImena((predi) => ({ ...predi, [produkt.id]: produkt.name }));
            setChernova((predi) => [...predi, produkt.id]);
          }}
          onClose={() => {
            setPopap(null);

            // Изборът важи при затваряне: два и повече — „Сравнение“, един —
            // „Един продукт“; без избор нищо не се сменя.
            if (chernova.length > 0 && chernova.join(',') !== adres.produkti.join(',')) {
              izberiProdukti(chernova);
            }
          }}
        />
      )}
    </div>
  );
}

// --- Части ------------------------------------------------------------------------

function greshkaVTekst(greshka: unknown, podrazbirane: string): string {
  return greshka instanceof ApiError ? greshka.message : podrazbirane;
}

function Greshka({
  tekst,
  onPak,
  onPodrazbirane,
}: {
  tekst: string;
  onPak: () => void;
  onPodrazbirane?: () => void;
}) {
  return (
    <div className="anl-greshka" role="alert">
      <span>{tekst}</span>
      {onPodrazbirane ? (
        <button type="button" className="forma__but" onClick={onPodrazbirane}>
          Покажи „Този месец“
        </button>
      ) : (
        <button type="button" className="forma__but" onClick={onPak}>
          Опитай пак
        </button>
      )}
    </div>
  );
}

/** Значката до числото: зелена нагоре, червена надолу, неутрална при 0%, „ново“ и тире. */
function Znachka({ karta, pokazatel }: { karta: ReportCard; pokazatel: Pokazatel }) {
  let klas = 'anl-znachka';
  let tekst: string;

  if (karta.trend === 'up') {
    klas += ' anl-znachka--nagore';
    tekst = `▲ ${karta.percent}%`;
  } else if (karta.trend === 'down') {
    klas += ' anl-znachka--nadolu';
    tekst = `▼ ${Math.abs(karta.percent ?? 0)}%`;
  } else if (karta.trend === 'flat') {
    tekst = '0%';
  } else if (karta.trend === 'new') {
    tekst = 'ново';
  } else {
    tekst = '—';
  }

  // Значката се вижда, а екранният четец чува описанието на картата
  // („нагоре с 12%; преди: …“): „▲“ иначе се чете като име на знак.
  return (
    <span className={klas} aria-hidden="true">
      {tekst}
      <span className="anl-znachka__predi" role="tooltip">
        Преди: {formatirai(pokazatel, karta.previous)}
      </span>
    </span>
  );
}

function Karta({
  pokazatel,
  karta,
  izbrana,
  onIzberi,
}: {
  pokazatel: Pokazatel;
  karta: ReportCard | undefined;
  izbrana: boolean;
  onIzberi: () => void;
}) {
  const id = useId();
  const promyana = karta === undefined
    ? ''
    : karta.trend === 'up'
      ? `нагоре с ${karta.percent}%`
      : karta.trend === 'down'
        ? `надолу с ${Math.abs(karta.percent ?? 0)}%`
        : karta.trend === 'flat'
          ? 'без промяна'
          : karta.trend === 'new'
            ? 'ново'
            : 'няма движение';

  return (
    <div className={izbrana ? 'anl-karta anl-karta--izbrana' : 'anl-karta'}>
      <button
        type="button"
        className="anl-karta__but"
        aria-pressed={izbrana}
        aria-describedby={karta ? `${id}-predi` : undefined}
        onClick={onIzberi}
      >
        <span className="anl-karta__ime">{NADPISI_NA_POKAZATELITE[pokazatel]}</span>
        <span className="anl-karta__red">
          <span className="anl-karta__chislo">
            {karta ? formatirai(pokazatel, karta.value) : '…'}
          </span>
          {karta && <Znachka karta={karta} pokazatel={pokazatel} />}
        </span>
      </button>

      {karta && (
        <span id={`${id}-predi`} className="vizualno-skrito">
          {promyana}; преди: {formatirai(pokazatel, karta.previous)}
        </span>
      )}

      {/* Подсказката сама е бутон, затова стои ДО картата: бутон в бутон е
          невалиден HTML. */}
      {pokazatel === 'net' && (
        <span className="anl-karta__pomosht">
          <Pomosht label="Чисти продажби" text="Без ДДС и доставка, след отстъпките." />
        </span>
      )}
    </div>
  );
}

/**
 * Категориите на реда: „ПИСАЛКИ › Lamy“, последното име е връзка; другите
 * категории са зад „+2 повече“, който ги разгъва на място.
 */
function KletkaKategorii({
  red,
  mozheVrazka,
  razgarnata,
  onRazgarni,
}: {
  red: ProductReportRow;
  mozheVrazka: boolean;
  razgarnata: boolean;
  onRazgarni: () => void;
}) {
  if (red.categories.length === 0) {
    return <span className="anl-kategorii">—</span>;
  }

  const pokazani = razgarnata ? red.categories : red.categories.slice(0, 1);
  const oshte = red.categories.length - 1;

  return (
    <div className="anl-kategorii">
      {pokazani.map((kategoriya) => (
        <span key={kategoriya.id} className="anl-kategorii__pat">
          {kategoriya.path.slice(0, -1).map((ime, index) => (
            <span key={`${ime}-${index}`}>{ime} › </span>
          ))}
          {mozheVrazka ? (
            <Link to={`/kategorii/${kategoriya.id}`}>{kategoriya.path[kategoriya.path.length - 1]}</Link>
          ) : (
            <span>{kategoriya.path[kategoriya.path.length - 1]}</span>
          )}
        </span>
      ))}

      {oshte > 0 && (
        <button
          type="button"
          className="anl-oshte"
          aria-expanded={razgarnata}
          onClick={onRazgarni}
        >
          {razgarnata ? 'По-малко' : `+${oshte} повече`}
        </button>
      )}
    </div>
  );
}

/** Трите точки: видимите колони и „Редове на страница“ — съдържанието е общо с „Настройки на изгледа“. */
function MenyuTriTochki(props: {
  columns: readonly { key: string; header: string }[];
  view: Parameters<typeof SadarzhanieNaIzgleda>[0]['view'];
  onColumnToggle: (key: string, visible: boolean) => void;
  onPageSizeChange: (pageSize: number) => void;
}) {
  const [otvoreno, setOtvoreno] = useState(false);
  const obvivkaRef = useRef<HTMLDivElement>(null);
  const butonRef = useRef<HTMLButtonElement>(null);
  const id = useId();

  useEffect(() => {
    if (!otvoreno) {
      return undefined;
    }

    function priNatiskane(sabitie: PointerEvent) {
      if (!obvivkaRef.current?.contains(sabitie.target as Node)) {
        setOtvoreno(false);
      }
    }

    document.addEventListener('pointerdown', priNatiskane);

    return () => document.removeEventListener('pointerdown', priNatiskane);
  }, [otvoreno]);

  return (
    <div
      className="anl-tochki"
      ref={obvivkaRef}
      onKeyDown={(sabitie) => {
        if (sabitie.key === 'Escape' && otvoreno) {
          setOtvoreno(false);
          butonRef.current?.focus();
        }
      }}
    >
      <button
        ref={butonRef}
        type="button"
        className="anl-tochki__but"
        aria-label="Колони и редове на страница"
        aria-expanded={otvoreno}
        aria-controls={id}
        onClick={() => setOtvoreno((bilo) => !bilo)}
      >
        <svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="currentColor">
          <circle cx="12" cy="5" r="2" />
          <circle cx="12" cy="12" r="2" />
          <circle cx="12" cy="19" r="2" />
        </svg>
      </button>

      {otvoreno && (
        <div className="anl-tochki__panel izgled__panel" id={id}>
          <SadarzhanieNaIzgleda {...props} pageSizeLabel="Редове на страница" />
        </div>
      )}
    </div>
  );
}
