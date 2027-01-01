import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { evro } from '@shared/pari';

import { MAKS_IZBRANI } from '../adresNaIzbora';
import { napishiVariaciite, prochetiVariaciite, variaciiZaSarvara } from '../adresNaVariaciite';
import type { PodredbaNaVariaciite, PokazatelNaVariaciite, VariaciiAdres } from '../adresNaVariaciite';
import { obobshtenieNaVariaciite, tablicaNaVariaciite } from '../api/analizi';
import type { VariationReportRow } from '../api/analizi';
import { predayNaBrauzara, svaliFayl } from '../api/client';
import { tarsiProdukti } from '../api/produkti';
import { POLICIES, useAuth } from '../auth/AuthProvider';
import { GrafikaPoVreme } from '../components/GrafikaPoVreme';
import { PopapZaAnaliza } from '../components/TarsachkaNaProdukti';
import type { TableColumn } from '../components/templates/DataTablePage';
import {
  ButonSravnenie,
  ChipoveNaIzbora,
  belezhkaZaTablicata,
  liniiSIzbor,
  useIzborZaSravnenie,
} from '../components/analizi/IzborZaSravnenie';
import { KartaNaSpravka } from '../components/analizi/KartaNaSpravka';
import { broyS, chisloBg } from '../components/analizi/ButonIzteglyane';
import {
  GornaChastNaSpravka,
  LentaNaSpravka,
  TablicaNaSpravka,
  liniiNaPerioda,
  useSpravka,
} from '../components/analizi/SkeletNaSpravka';
import type { FormatZaIzteglyane } from '../components/analizi/izteglyaneIzbor';
import { podrazbiranIzgled } from '../izgledNaTablica';
import { obhvatVTekst } from '../periodVTekst';
import { statusNaVariaciya } from '../spravkiVTekst';

import '../components/templates/FormPage.css';
import './Produkti.css';
import './AnaliziProdukti.css';
import './AnaliziSpravki.css';

const NADPISI_NA_POKAZATELITE: Record<PokazatelNaVariaciite, string> = {
  items: 'Разпродадени продукти',
  net: 'Чисти продажби',
  orders: 'Поръчки',
};

/** Колоните, които се скриват; заглавието не се скрива. */
const SKRIVAEMI_KOLONI = [
  { key: 'sku', header: 'Код', visible: true },
  { key: 'items', header: 'Разпродадени продукти', visible: true },
  { key: 'net', header: 'Чисти продажби', visible: true },
  { key: 'orders', header: 'Поръчки', visible: true },
  { key: 'status', header: 'Статус', visible: true },
  { key: 'stock', header: 'Наличност', visible: true },
] as const;

const PODRAZBIRAN_IZGLED = podrazbiranIzgled(SKRIVAEMI_KOLONI, 25);

const PODREDBA_NA_KOLONA: Record<string, PodredbaNaVariaciite> = {
  name: 'name',
  sku: 'sku',
  items: 'items',
  net: 'net',
  orders: 'orders',
  stock: 'stock',
};

const chislo = chisloBg;

function formatirai(pokazatel: PokazatelNaVariaciite, stoynost: number): string {
  return pokazatel === 'net' ? evro(stoynost) : chislo.format(stoynost);
}

/**
 * „Анализи → Вариации“ (задача „Анализи → четири справки“, 6.2): продуктите,
 * свързани в групи (Р221) — кой цвят се продава най-добре. Сметката е тази
 * на „Продукти“; всички числа идват от сървъра.
 */
export function AnaliziVariaciiPage() {
  const { hasPolicy } = useAuth();

  // Попъпът чете `GET /api/products`, който е под „служител“.
  const mozheProdukti = hasPolicy(POLICIES.staff);

  const spravka = useSpravka<VariaciiAdres>({
    procheti: prochetiVariaciite,
    napishi: napishiVariaciite,
    klyuch: 'analizi-variacii',
    podrazbiranIzgled: PODRAZBIRAN_IZGLED,
    podredbaNaKolona: (klyuch) => PODREDBA_NA_KOLONA[klyuch],
    podredbaSledSkrivane: (adres) => ({ podredba: adres.pokazatel }),
  });
  const { adres, izgled, smeni } = spravka;

  // --- Данните ---------------------------------------------------------------

  const zaObobshtenieto = variaciiZaSarvara(adres, { grupa: true });
  const zaTablicata = variaciiZaSarvara(adres, { podredba: true, stranica: adres.stranica, pageSize: izgled.pageSize });

  const obobshtenie = useQuery({
    queryKey: ['analizi', 'variacii', 'obobshtenie', zaObobshtenieto],
    queryFn: () => obobshtenieNaVariaciite(zaObobshtenieto),
    placeholderData: (predishni) => predishni,
  });

  const tablica = useQuery({
    queryKey: ['analizi', 'variacii', 'tablica', zaTablicata],
    queryFn: () => tablicaNaVariaciite(zaTablicata),
    placeholderData: (predishni) => predishni,
  });

  const danni = obobshtenie.data;
  const stranica = tablica.data;
  const imaFiltar = adres.izbrani.length > 0 || adres.model !== '' || adres.tarsene !== '';
  const prazno = stranica !== undefined && stranica.items.length === 0 && !imaFiltar;

  // Празно без филтър: има ли изобщо групи в магазина.
  const grupi = useQuery({
    queryKey: ['produkti', 'imaVariacii'],
    queryFn: () => tarsiProdukti({
      search: '', categoryId: '', includeSubcategories: false, brandId: '', tagId: '', kind: '', status: '',
      lowStock: '', sort: null, desc: false, page: 1, pageSize: 1, hasVariations: true,
    }),
    enabled: prazno && mozheProdukti,
  });
  const bezGrupi = prazno && grupi.data?.total === 0;

  // --- Имената и цветовете на избраните ------------------------------------

  const [imena, setImena] = useState<Record<string, string>>({});
  const izvestniImena: Record<string, string> = { ...imena };

  for (const seriya of danni?.series ?? []) {
    izvestniImena[seriya.key] ??= seriya.name;
  }

  for (const red of stranica?.items ?? []) {
    izvestniImena[red.productId] ??= red.name;
  }

  const { cvyatNa, otmetnati, setOtmetnati, zaSravnenie, sravnenieAktivno } =
    useIzborZaSravnenie(adres.izbrani, zaTablicata, MAKS_IZBRANI);

  // --- Изборът ------------------------------------------------------------------

  /** Две и повече — „Сравнение“; една — „Един модел“ за нейната група; нищо — всички. */
  function izberi(idta: string[]) {
    if (idta.length === 1) {
      smeni({ izbrani: [], model: idta[0], tarsene: '', stranica: 1 }, true);
    } else {
      smeni({ izbrani: idta, model: '', tarsene: '', stranica: 1 }, true);
    }
  }

  const [popap, setPopap] = useState<'edin' | 'mnogo' | null>(null);
  const [chernova, setChernova] = useState<string[]>([]);

  const pokazvane = adres.izbrani.length >= 2 ? 'sravnenie' : adres.model ? 'edin' : 'vsichki';
  const imeNaModela = danni?.model ?? (adres.model ? izvestniImena[adres.model] : undefined);

  // --- Изтеглянето ------------------------------------------------------------

  async function svali(format: FormatZaIzteglyane, kolonite: string[]) {
    predayNaBrauzara(await svaliFayl('/api/reports/variations/export', {
      preset: adres.period,
      from: adres.period === 'custom' ? adres.ot : null,
      to: adres.period === 'custom' ? adres.do : null,
      compare: adres.sravnenie,
      productIds: adres.izbrani,
      modelOf: adres.izbrani.length === 0 && adres.model ? adres.model : null,
      q: adres.izbrani.length === 0 && !adres.model && adres.tarsene ? adres.tarsene : null,
      sort: adres.podredba,
      desc: adres.posoka === 'desc',
      format,
      columns: kolonite,
    }));
  }

  // --- Колоните ------------------------------------------------------------------

  const vsichkiKoloni: TableColumn<VariationReportRow>[] = [
    {
      key: 'name',
      header: 'Заглавие на продукта',
      sortable: true,
      render: (red) => (
        <span className="anl-produkt">
          {red.imageMediaAssetId ? (
            <img className="prod-plochka" src={`/media/${red.imageMediaAssetId}/thumb`} alt="" width={40} height={40} />
          ) : (
            <span className="prod-plochka prod-plochka--prazna" aria-hidden="true" />
          )}
          <span className="anl-produkt__ime">
            <span>{red.name}</span>
            {red.siblings > 0 && <small className="anl-belezhka">модел с още {chislo.format(red.siblings)}</small>}
            {red.inTrash && <small className="anl-belezhka">в кошчето</small>}
          </span>
        </span>
      ),
    },
    { key: 'sku', header: 'Код', sortable: true, render: (red) => red.sku || '—' },
    { key: 'items', header: 'Разпродадени продукти', sortable: true, align: 'right', render: (red) => chislo.format(red.items) },
    { key: 'net', header: 'Чисти продажби', sortable: true, align: 'right', render: (red) => evro(red.net) },
    { key: 'orders', header: 'Поръчки', sortable: true, align: 'right', render: (red) => chislo.format(red.orders) },
    { key: 'status', header: 'Статус', render: (red) => statusNaVariaciya(red.stockState) },
    {
      key: 'stock',
      header: 'Наличност',
      sortable: true,
      align: 'right',
      render: (red) => (red.tracksStock ? chislo.format(red.stock) : 'Не се следи'),
    },
  ];

  const koloni = vsichkiKoloni.filter((kolona) => kolona.key === 'name' || izgled.columns[kolona.key] !== false);

  // --- Графиката --------------------------------------------------------------

  const linii = danni
    ? liniiSIzbor(
      danni.series,
      (seriya) => ({
        klyuch: seriya.key,
        ime: seriya.name,
        obshto: formatirai(adres.pokazatel, seriya[adres.pokazatel]),
        tochki: seriya.points,
      }),
      cvyatNa,
      () => liniiNaPerioda(
        adres,
        danni,
        formatirai(adres.pokazatel, danni.cards[adres.pokazatel].value),
        formatirai(adres.pokazatel, danni.cards[adres.pokazatel].previous),
      ),
    )
    : [];

  // --- Части ------------------------------------------------------------------------

  const statusBar = (
    <GornaChastNaSpravka
      spravka={spravka}
      otSarvara={danni}
      zayavka={obobshtenie}
      greshki={{
        nezaredeni: 'Картите и графиката не се заредиха.',
        neobnoveni: 'Картите и графиката не се обновиха.',
      }}
      filtri={mozheProdukti && (
        <div className="anl-pokazvane">
          <label className="anl-pokazvane__etiket" htmlFor="anl-pokazvane">Показване</label>
          <select
            id="anl-pokazvane"
            className="anl-pokazvane__izbor"
            value={pokazvane}
            onChange={(sabitie) => {
              const nov = sabitie.target.value;

              if (nov === 'vsichki') {
                izberi([]);
              } else if (nov === 'edin') {
                setPopap('edin');
              } else {
                setChernova(adres.izbrani);
                setPopap('mnogo');
              }
            }}
          >
            <option value="vsichki">Всички вариации</option>
            <option value="edin">Един модел</option>
            <option value="sravnenie">Сравнение</option>
          </select>

          {adres.model && (
            <ul className="anl-chipove" aria-label="Избран модел">
              <li className="anl-chip">
                <span>Модел: {imeNaModela ?? 'продукт'}</span>
                <button
                  type="button"
                  className="anl-chip__mahni"
                  aria-label={`Махни модела „${imeNaModela ?? 'продукт'}“`}
                  onClick={() => izberi([])}
                >
                  ✕
                </button>
              </li>
            </ul>
          )}

          {adres.izbrani.length > 0 && (
            <ChipoveNaIzbora
              etiket="Избрани вариации"
              izbrani={adres.izbrani}
              imeNa={(id) => izvestniImena[id]}
              rezervnoIme="Вариация"
              rezervnoImeVMahni="вариацията"
              cvyatNa={cvyatNa}
              onMahni={(id) => izberi(adres.izbrani.filter((drug) => drug !== id))}
            />
          )}
        </div>
      )}
      karti={(['items', 'net', 'orders'] as const).map((pokazatel) => (
        <KartaNaSpravka
          key={pokazatel}
          ime={NADPISI_NA_POKAZATELITE[pokazatel]}
          karta={danni?.cards[pokazatel]}
          izbrana={adres.pokazatel === pokazatel}
          formatirai={(stoynost) => formatirai(pokazatel, stoynost)}
          pomosht={pokazatel === 'net' ? 'Без ДДС и доставка, след отстъпките.' : undefined}
          bezSravnenie={danni?.comparison === null}
          onIzberi={() => smeni({ pokazatel, podredba: pokazatel, posoka: 'desc', stranica: 1 }, false)}
        />
      ))}
      grafika={danni ? (
        <GrafikaPoVreme
          zaglavie={NADPISI_NA_POKAZATELITE[adres.pokazatel]}
          linii={linii}
          stoynost={(tochka) => tochka[adres.pokazatel]}
          celi={adres.pokazatel !== 'net'}
          formatirai={(stoynost) => formatirai(adres.pokazatel, stoynost)}
          grupa={danni.group}
          razresheni={danni.allowedGroups}
          onGrupa={(grupa) => smeni({ grupa }, false)}
          vid={adres.vid}
          onVid={(vid) => smeni({ vid }, false)}
        />
      ) : null}
    />
  );

  const filtri = (
    <LentaNaSpravka
      spravka={spravka}
      ime="Вариации"
      izteglyaneNeaktivno={!stranica || !danni || obobshtenie.isPlaceholderData || tablica.isPlaceholderData}
      koloni={SKRIVAEMI_KOLONI}
    >
      <ButonSravnenie
        zaSravnenie={zaSravnenie}
        maks={MAKS_IZBRANI}
        aktivno={sravnenieAktivno}
        mnozhestveno="вариации"
        oshteEdno="Отметни поне още една вариация."
        onSravni={() => izberi(zaSravnenie)}
      />

      {mozheProdukti && (
        <button type="button" className="forma__vhod anl-tarsachka" aria-haspopup="dialog" onClick={() => setPopap('edin')}>
          <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none"
            stroke="currentColor" strokeWidth={1.8} strokeLinecap="round">
            <circle cx="11" cy="11" r="7" />
            <path d="M16.5 16.5L21 21" />
          </svg>
          <span>Търсене на вариация…</span>
        </button>
      )}
    </LentaNaSpravka>
  );

  const rezultati = (
    <>
      {adres.tarsene && (
        <p className="prod-rezultati">
          Резултати за „{adres.tarsene}“
          <button type="button" className="prod-tih-but" onClick={() => smeni({ tarsene: '', stranica: 1 }, true)}>
            Изчисти търсенето
          </button>
        </p>
      )}
      {belezhkaZaTablicata(tablica)}
    </>
  );

  const totals = stranica?.totals;

  return (
    <TablicaNaSpravka
      spravka={spravka}
      klas="anl-spravka"
      chaka={tablica.isFetching && stranica !== undefined}
      tablica={{
        title: 'Вариации',
        statusBar,
        filters: filtri,
        resultsNote: rezultati,
        columns: koloni,
        rows: stranica?.items ?? [],
        rowId: (red) => red.productId,
        rowLabel: (red) => red.name,
        selected: otmetnati,
        onSelectedChange: setOtmetnati,
        page: adres.stranica,
        total: stranica?.total ?? 0,
        emptyTitle:
          stranica === undefined
            ? tablica.isError ? 'Таблицата не се зареди' : 'Зареждане…'
            : bezGrupi
              ? 'Още няма продукти, свързани като вариации. Свързват се от страницата на продукта, таб „Вариации“.'
              : prazno ? 'Няма продажби на вариации за този период.' : 'Няма вариации по този избор.',
        emptyHint:
          stranica === undefined || bezGrupi
            ? ''
            : prazno ? 'Избери друг период или друго сравнение.' : 'Промени търсенето или избора на вариации.',
        summaryRow:
          totals && totals.variations > 0 ? (
            <span className="anl-sbor">
              <strong>{broyS(totals.variations, 'вариация', 'вариации')}</strong>
              {' · '}
              <strong>{broyS(totals.items, 'бройка', 'бройки')}</strong>
              {' · '}
              <strong>{evro(totals.net)}</strong> чисти продажби
              {' · '}
              <strong>{broyS(totals.orders, 'поръчка', 'поръчки')}</strong>
            </span>
          ) : undefined,
      }}
      izteglyane={stranica && danni ? {
        imeNaSpravkata: 'Вариации',
        klyuchNaSpravkata: 'analizi-variacii',
        periodTekst: obhvatVTekst(danni.period.from, danni.period.to),
        broyRedove: stranica.total,
        koloni: vsichkiKoloni.map((kolona) => ({ klyuch: kolona.key, ime: kolona.header, zadalzhitelna: kolona.key === 'name' })),
        vidimi: koloni.map((kolona) => kolona.key),
        onSvali: svali,
      } : null}
    >
      {popap === 'edin' && (
        <PopapZaAnaliza
          variacii
          mnogo={false}
          izbrani={adres.model ? [adres.model] : []}
          maks={1}
          onPick={(produkt) => {
            setImena((predi) => ({ ...predi, [produkt.id]: produkt.name }));
            izberi([produkt.id]);
          }}
          onLoadAll={(duma) => smeni({ izbrani: [], model: '', tarsene: duma, stranica: 1 }, true)}
          onClose={() => setPopap(null)}
        />
      )}

      {popap === 'mnogo' && (
        <PopapZaAnaliza
          variacii
          mnogo
          izbrani={chernova}
          maks={MAKS_IZBRANI}
          onPick={(produkt) => {
            setImena((predi) => ({ ...predi, [produkt.id]: produkt.name }));
            setChernova((predi) => [...predi, produkt.id]);
          }}
          onClose={() => {
            setPopap(null);

            // Изборът важи при затваряне: две и повече — „Сравнение“, една —
            // „Един модел“ за групата ѝ; без избор нищо не се сменя.
            if (chernova.length > 0 && chernova.join(',') !== adres.izbrani.join(',')) {
              izberi(chernova);
            }
          }}
        />
      )}
    </TablicaNaSpravka>
  );
}
