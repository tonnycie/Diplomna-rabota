import { useState } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { evro } from '@shared/pari';

import {
  MAKS_PRODUKTI,
  napishiAnalizite,
  prochetiAnalizite,
  zaSarvara,
} from '../adresNaAnalizite';
import type { AnaliziAdres, Podredba, Pokazatel } from '../adresNaAnalizite';
import { obobshtenieNaProduktite, tablicaNaProduktite } from '../api/analizi';
import type { ProductReportRow } from '../api/analizi';
import { predayNaBrauzara, svaliFayl } from '../api/client';
import { POLICIES, useAuth } from '../auth/AuthProvider';
import { GrafikaPoVreme } from '../components/GrafikaPoVreme';
import { PopapZaAnaliza } from '../components/TarsachkaNaProdukti';
import {
  ButonSravnenie,
  ChipoveNaIzbora,
  belezhkaZaTablicata,
  liniiSIzbor,
  useIzborZaSravnenie,
} from '../components/analizi/IzborZaSravnenie';
import { KartaNaSpravka } from '../components/analizi/KartaNaSpravka';
import { KletkaSPoveche, smeniRazgarnatite } from '../components/analizi/KletkaSPoveche';
import { broyS, chisloBg } from '../components/analizi/ButonIzteglyane';
import {
  GornaChastNaSpravka,
  LentaNaSpravka,
  TablicaNaSpravka,
  liniiNaPerioda,
  useSpravka,
} from '../components/analizi/SkeletNaSpravka';
import type { FormatZaIzteglyane } from '../components/analizi/izteglyaneIzbor';
import type { TableColumn } from '../components/templates/DataTablePage';
import { podrazbiranIzgled } from '../izgledNaTablica';
import { obhvatVTekst } from '../periodVTekst';

import '../components/templates/FormPage.css';
import './Produkti.css';
import './AnaliziProdukti.css';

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

const chislo = chisloBg;

function formatirai(pokazatel: Pokazatel, stoynost: number): string {
  return pokazatel === 'net' ? evro(stoynost) : chislo.format(stoynost);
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
  const { hasPolicy } = useAuth();

  // Търсачката и „Показване“ четат `GET /api/products`, който е под
  // „служител“; връзката към категория води до екран под „каталог“.
  const mozheProdukti = hasPolicy(POLICIES.staff);
  const mozheKategorii = hasPolicy(POLICIES.catalog);

  /**
   * „Обновяване“ и смяната на продукт са нова стъпка в историята; показателят,
   * групирането, видът, подредбата и страницата заменят текущата, за да не
   * иска „Назад“ десет натискания.
   */
  const spravka = useSpravka<AnaliziAdres>({
    procheti: prochetiAnalizite,
    napishi: napishiAnalizite,
    klyuch: 'analizi-produkti',
    podrazbiranIzgled: PODRAZBIRAN_IZGLED,
    podredbaNaKolona: (klyuch) => PODREDBA_NA_KOLONA[klyuch],
    // Скрита подредена колона връща подредбата към показателя.
    podredbaSledSkrivane: (adres) => ({ podredba: adres.pokazatel }),
  });
  const { adres, izgled, smeni } = spravka;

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

  const izvestniImena: Record<string, string> = { ...imena };

  for (const seriya of danni?.productSeries ?? []) {
    izvestniImena[seriya.productId] ??= seriya.name;
  }

  for (const red of stranica?.items ?? []) {
    if (red.productId) {
      izvestniImena[red.productId] ??= red.name;
    }
  }

  // --- Цветовете и отметките в таблицата ------------------------------------------

  // Редът на изтрит продукт (`n:…`) се отмята, но не се сравнява.
  const { cvyatNa, otmetnati, setOtmetnati, zaSravnenie, sravnenieAktivno } =
    useIzborZaSravnenie(adres.produkti, zaTablicata, MAKS_PRODUKTI, (id) => !id.startsWith('n:'));

  // --- Попъпите -----------------------------------------------------------------

  const [popap, setPopap] = useState<'edin' | 'mnogo' | null>(null);
  const [chernova, setChernova] = useState<string[]>([]);

  function izberiProdukti(idta: string[]) {
    smeni({ produkti: idta, tarsene: '', stranica: 1 }, true);
  }

  // --- Изтеглянето ------------------------------------------------------------

  // Общият прозорец (задача „Анализи → Приходи“, Етап 6): файлът следва
  // избраните продукти, търсенето и подредбата и носи всички редове.
  async function svali(format: FormatZaIzteglyane, kolonite: string[]) {
    predayNaBrauzara(await svaliFayl('/api/reports/products/export', {
      preset: adres.period,
      from: adres.period === 'custom' ? adres.ot : null,
      to: adres.period === 'custom' ? adres.do : null,
      compare: adres.sravnenie,
      productIds: adres.produkti,
      q: adres.produkti.length === 0 && adres.tarsene ? adres.tarsene : null,
      sort: adres.podredba,
      desc: adres.posoka === 'desc',
      format,
      columns: kolonite,
    }));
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
          onRazgarni={() => setRazgarnati((predi) => smeniRazgarnatite(predi, klyuchNaRed(red)))}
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

  const linii = danni
    ? liniiSIzbor(
      danni.productSeries,
      (seriya) => ({
        klyuch: seriya.productId,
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

  // --- Състоянията ------------------------------------------------------------------

  const imaFiltar = adres.produkti.length > 0;
  const prazno = stranica !== undefined && stranica.items.length === 0 && !imaFiltar;
  const totals = stranica?.totals;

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
            <ChipoveNaIzbora
              etiket="Избрани продукти"
              izbrani={adres.produkti}
              imeNa={(id) => izvestniImena[id]}
              rezervnoIme="Продукт"
              rezervnoImeVMahni="продукта"
              cvyatNa={cvyatNa}
              onMahni={mahniProdukt}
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
          onIzberi={() =>
            // Картата сменя графиката И подредбата на таблицата.
            smeni({ pokazatel, podredba: pokazatel, posoka: 'desc', stranica: 1 }, false)}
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
      ime="Продукти"
      // Докато новият избор пътува (която и да е от двете заявки), на екрана
      // са старите данни: прозорецът би казал стария брой, а свалил новия.
      izteglyaneNeaktivno={!stranica || !danni || obobshtenie.isPlaceholderData || tablica.isPlaceholderData}
      koloni={SKRIVAEMI_KOLONI}
    >
      <ButonSravnenie
        zaSravnenie={zaSravnenie}
        maks={MAKS_PRODUKTI}
        aktivno={sravnenieAktivno}
        mnozhestveno="продукта"
        oshteEdno="Отметни поне още един продукт."
        onSravni={() => izberiProdukti(zaSravnenie)}
      />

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
    </LentaNaSpravka>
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
      {belezhkaZaTablicata(tablica)}
    </>
  );

  return (
    <TablicaNaSpravka
      spravka={spravka}
      chaka={tablica.isFetching && stranica !== undefined}
      tablica={{
        title: 'Продукти',
        statusBar,
        filters: filtri,
        resultsNote: rezultati,
        columns: koloni,
        rows: stranica?.items ?? [],
        rowId: klyuchNaRed,
        rowLabel: (red) => red.name,
        selected: otmetnati,
        onSelectedChange: setOtmetnati,
        page: adres.stranica,
        total: stranica?.total ?? 0,
        emptyTitle:
          stranica === undefined
            ? tablica.isError ? 'Таблицата не се зареди' : 'Зареждане…'
            : prazno ? 'Няма продажби за този период.' : 'Няма продукти по този избор.',
        emptyHint:
          stranica === undefined
            ? ''
            : prazno
              ? 'Избери друг период или друго сравнение.'
              : 'Промени търсенето или избора на продукти.',
        summaryRow:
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
          ) : undefined,
      }}
      izteglyane={stranica && danni ? {
        imeNaSpravkata: 'Продукти',
        klyuchNaSpravkata: 'analizi-produkti',
        periodTekst: obhvatVTekst(danni.period.from, danni.period.to),
        broyRedove: stranica.total,
        koloni: vsichkiKoloni.map((kolona) => ({
          klyuch: kolona.key,
          ime: kolona.header,
          zadalzhitelna: kolona.key === 'name',
        })),
        vidimi: koloni.map((kolona) => kolona.key),
        onSvali: svali,
      } : null}
    >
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
    </TablicaNaSpravka>
  );
}

// --- Части ------------------------------------------------------------------------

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

  return (
    <KletkaSPoveche
      elementi={red.categories}
      klas="anl-kategorii"
      razgarnata={razgarnata}
      onRazgarni={onRazgarni}
      pokazhi={(kategoriya) => (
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
      )}
    />
  );
}
