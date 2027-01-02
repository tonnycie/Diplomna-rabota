import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { evro } from '@shared/pari';

import {
  napishiPorachkite,
  porachkiZaSarvara,
  prochetiPorachkite,
} from '../adresNaPorachkite';
import type { PodredbaNaPorachkite, PokazatelNaPorachkite, Pokazvane, PorachkiAdres } from '../adresNaPorachkite';
import { obobshtenieNaPorachkite, tablicaNaPorachkite } from '../api/analizi';
import type { OrderReportPoint, OrderReportRow } from '../api/analizi';
import { predayNaBrauzara, svaliFayl } from '../api/client';
import { GrafikaPoVreme } from '../components/GrafikaPoVreme';
import { Pomosht } from '../components/Pomosht';
import type { TableColumn } from '../components/templates/DataTablePage';
import { belezhkaZaTablicata } from '../components/analizi/IzborZaSravnenie';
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
import { podrazbiranIzgled } from '../izgledNaTablica';
import { denZaPole, obhvatVTekst } from '../periodVTekst';
import { edinZnak, produktSBroyki, tipNaKlienta } from '../spravkiVTekst';

import '../components/templates/FormPage.css';
import './Produkti.css';
import './AnaliziProdukti.css';
import './AnaliziSpravki.css';

/** Четирите карти: името, подсказката и по коя колона подрежда цъкането. */
const KARTITE: { pokazatel: PokazatelNaPorachkite; ime: string; pomosht: string; podredba: PodredbaNaPorachkite }[] = [
  { pokazatel: 'orders', ime: 'Поръчки', pomosht: 'Без отказаните и върнатите.', podredba: 'date' },
  { pokazatel: 'net', ime: 'Чисти продажби', pomosht: 'Без ДДС и доставка, след отстъпките.', podredba: 'net' },
  {
    pokazatel: 'averageNet',
    ime: 'Средна стойност на поръчка',
    pomosht: 'Чистите продажби, разделени на броя поръчки. Без ДДС и доставка.',
    podredba: 'net',
  },
  {
    pokazatel: 'averageItems',
    ime: 'Средно бройки на поръчка',
    pomosht: 'Разпродадените бройки, разделени на броя поръчки.',
    podredba: 'items',
  },
];

const IME_NA_POKAZATELYA = Object.fromEntries(KARTITE.map((karta) => [karta.pokazatel, karta.ime])) as Record<
  PokazatelNaPorachkite,
  string
>;

const POKAZVANIYA: { kod: Pokazvane; ime: string }[] = [
  { kod: 'all', ime: 'Всички поръчки' },
  { kod: 'coupon', ime: 'С код за отстъпка' },
  { kod: 'new', ime: 'Нови клиенти' },
  { kod: 'returning', ime: 'Връщащи се клиенти' },
  { kod: 'regular', ime: 'Редовни клиенти' },
];

/** Колоните, които се скриват; „Дата“ не се скрива. */
const SKRIVAEMI_KOLONI = [
  { key: 'number', header: 'Поръчка', visible: true },
  { key: 'customerType', header: 'Тип на клиента', visible: true },
  { key: 'products', header: 'Продукти', visible: true },
  { key: 'items', header: 'Разпродадени продукти', visible: true },
  { key: 'coupon', header: 'Код за отстъпка', visible: true },
  { key: 'net', header: 'Чисти продажби', visible: true },
] as const;

const PODRAZBIRAN_IZGLED = podrazbiranIzgled(SKRIVAEMI_KOLONI, 25);

const PODREDBA_NA_KOLONA: Record<string, PodredbaNaPorachkite> = {
  date: 'date',
  items: 'items',
  net: 'net',
};

const chislo = chisloBg;

/** Бройките на средната — с един знак и на картата, и в прозорчето на графиката. */
function formatirai(pokazatel: PokazatelNaPorachkite, stoynost: number): string {
  if (pokazatel === 'orders') {
    return chislo.format(stoynost);
  }

  return pokazatel === 'averageItems' ? edinZnak.format(stoynost) : evro(stoynost);
}

/**
 * „Анализи → Поръчки“ (задача „Анализи → четири справки“, 6.1) по образеца на
 * WooCommerce → Analytics → Orders, без колоната „Разпределение“.
 *
 * Всички числа идват готови от сървъра: картите, точките, редовете и сборът.
 * Името, имейлът и телефонът на клиента ги няма и в отговора (решение 9).
 */
export function AnaliziPorachkiPage() {
  const spravka = useSpravka<PorachkiAdres>({
    procheti: prochetiPorachkite,
    napishi: napishiPorachkite,
    klyuch: 'analizi-porachki',
    podrazbiranIzgled: PODRAZBIRAN_IZGLED,
    podredbaNaKolona: (klyuch) => PODREDBA_NA_KOLONA[klyuch],
    // Скрита подредена колона връща подредбата по „Дата“.
    podredbaSledSkrivane: () => ({ podredba: 'date' }),
  });
  const { adres, izgled, smeni } = spravka;

  // --- Данните ---------------------------------------------------------------

  const zaObobshtenieto = porachkiZaSarvara(adres, { grupa: true });
  const zaTablicata = porachkiZaSarvara(adres, { podredba: true, stranica: adres.stranica, pageSize: izgled.pageSize });

  // Ключът е заявката: закъснял отговор за стар избор не замества новия.
  const obobshtenie = useQuery({
    queryKey: ['analizi', 'porachki', 'obobshtenie', zaObobshtenieto],
    queryFn: () => obobshtenieNaPorachkite(zaObobshtenieto),
    placeholderData: (predishni) => predishni,
  });

  const tablica = useQuery({
    queryKey: ['analizi', 'porachki', 'tablica', zaTablicata],
    queryFn: () => tablicaNaPorachkite(zaTablicata),
    placeholderData: (predishni) => predishni,
  });

  const danni = obobshtenie.data;
  const stranica = tablica.data;

  // --- Изтеглянето ------------------------------------------------------------

  async function svali(format: FormatZaIzteglyane, kolonite: string[]) {
    predayNaBrauzara(await svaliFayl('/api/reports/orders/export', {
      preset: adres.period,
      from: adres.period === 'custom' ? adres.ot : null,
      to: adres.period === 'custom' ? adres.do : null,
      compare: adres.sravnenie,
      show: adres.pokazvane === 'all' ? null : adres.pokazvane,
      sort: adres.podredba,
      desc: adres.posoka === 'desc',
      format,
      columns: kolonite,
    }));
  }

  // --- Колоните ------------------------------------------------------------------

  const [razgarnati, setRazgarnati] = useState<string[]>([]);

  const vsichkiKoloni: TableColumn<OrderReportRow>[] = [
    { key: 'date', header: 'Дата', sortable: true, render: (red) => denZaPole(red.date) },
    { key: 'number', header: 'Поръчка', render: (red) => red.number },
    {
      key: 'customerType',
      header: 'Тип на клиента',
      render: (red) => tipNaKlienta(red.customerType),
      headerExtra: (
        <Pomosht
          label="Тип на клиента"
          text="Какъв е бил клиентът, когато е поръчал: нов — първа поръчка, връщащ се — от втора до четвърта, редовен — от пета нататък."
        />
      ),
    },
    {
      key: 'products',
      header: 'Продукти',
      render: (red) => (
        // Първият продукт, „Писалка × 3“ при повече от една бройка, и „+2 повече“.
        <KletkaSPoveche
          elementi={red.products}
          klas="anl-produkti-na-porachka"
          razgarnata={razgarnati.includes(red.orderId)}
          onRazgarni={() => setRazgarnati((predi) => smeniRazgarnatite(predi, red.orderId))}
          pokazhi={(produkt, index) => (
            <span key={`${produkt.name}-${index}`}>{produktSBroyki(produkt.name, produkt.quantity)}</span>
          )}
        />
      ),
    },
    { key: 'items', header: 'Разпродадени продукти', sortable: true, align: 'right', render: (red) => chislo.format(red.items) },
    { key: 'coupon', header: 'Код за отстъпка', render: (red) => red.couponCode ?? '—' },
    { key: 'net', header: 'Чисти продажби', sortable: true, align: 'right', render: (red) => evro(red.net) },
  ];

  const koloni = vsichkiKoloni.filter((kolona) => kolona.key === 'date' || izgled.columns[kolona.key] !== false);

  // --- Графиката --------------------------------------------------------------

  const linii = danni
    ? liniiNaPerioda<OrderReportPoint>(
      adres,
      danni,
      formatirai(adres.pokazatel, danni.cards[adres.pokazatel].value),
      formatirai(adres.pokazatel, danni.cards[adres.pokazatel].previous),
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
      filtri={(
        <div className="anl-pokazvane">
          <label className="anl-pokazvane__etiket" htmlFor="anl-pokazvane">Показване</label>
          <select
            id="anl-pokazvane"
            className="anl-pokazvane__izbor"
            value={adres.pokazvane}
            onChange={(sabitie) => smeni({ pokazvane: sabitie.target.value as Pokazvane, stranica: 1 }, true)}
          >
            {POKAZVANIYA.map((pokazvane) => (
              <option key={pokazvane.kod} value={pokazvane.kod}>{pokazvane.ime}</option>
            ))}
          </select>
        </div>
      )}
      klasNaKartite="anl-karti--chetiri"
      karti={KARTITE.map((karta) => (
        <KartaNaSpravka
          key={karta.pokazatel}
          ime={karta.ime}
          karta={danni?.cards[karta.pokazatel]}
          izbrana={adres.pokazatel === karta.pokazatel}
          formatirai={(stoynost) => formatirai(karta.pokazatel, stoynost)}
          pomosht={karta.pomosht}
          bezSravnenie={danni?.comparison === null}
          onIzberi={() =>
            // Картата сменя графиката И подредбата на таблицата.
            smeni({ pokazatel: karta.pokazatel, podredba: karta.podredba, posoka: 'desc', stranica: 1 }, false)}
        />
      ))}
      grafika={danni ? (
        <GrafikaPoVreme
          zaglavie={IME_NA_POKAZATELYA[adres.pokazatel]}
          linii={linii}
          stoynost={(tochka) => tochka[adres.pokazatel]}
          // Поръчките са цели; парите и средните — не.
          celi={adres.pokazatel === 'orders'}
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
      ime="Поръчки"
      izteglyaneNeaktivno={!stranica || !danni || obobshtenie.isPlaceholderData || tablica.isPlaceholderData}
      koloni={SKRIVAEMI_KOLONI}
    >
      <span className="anl-lenta__razdel" />
    </LentaNaSpravka>
  );

  const imaFiltar = adres.pokazvane !== 'all';
  const totals = stranica?.totals;

  return (
    <TablicaNaSpravka
      spravka={spravka}
      klas="anl-spravka"
      chaka={tablica.isFetching && stranica !== undefined}
      tablica={{
        title: 'Поръчки',
        statusBar,
        filters: filtri,
        resultsNote: belezhkaZaTablicata(tablica),
        columns: koloni,
        rows: stranica?.items ?? [],
        rowId: (red) => red.orderId,
        selectable: false,
        page: adres.stranica,
        total: stranica?.total ?? 0,
        emptyTitle:
          stranica === undefined
            ? tablica.isError ? 'Таблицата не се зареди' : 'Зареждане…'
            : imaFiltar ? 'Няма поръчки по този избор.' : 'Няма поръчки за този период.',
        emptyHint:
          stranica === undefined
            ? ''
            : imaFiltar ? 'Избери друго „Показване“ или друг период.' : 'Избери друг период или друго сравнение.',
        summaryRow:
          totals && totals.orders > 0 ? (
            <span className="anl-sbor">
              <strong>{broyS(totals.orders, 'поръчка', 'поръчки')}</strong>
              {' · '}
              <strong>{broyS(totals.customers, 'клиент', 'клиенти')}</strong>
              {' · '}
              <strong>{broyS(totals.products, 'продукт', 'продукта')}</strong>
              {' · '}
              <strong>{broyS(totals.items, 'бройка', 'бройки')}</strong>
              {' · '}
              <strong>{broyS(totals.coupons, 'код', 'кода')}</strong>
              {' · '}
              <strong>{evro(totals.net)}</strong> чисти продажби
            </span>
          ) : undefined,
      }}
      izteglyane={stranica && danni ? {
        imeNaSpravkata: 'Поръчки',
        klyuchNaSpravkata: 'analizi-porachki',
        periodTekst: obhvatVTekst(danni.period.from, danni.period.to),
        broyRedove: stranica.total,
        koloni: vsichkiKoloni.map((kolona) => ({ klyuch: kolona.key, ime: kolona.header, zadalzhitelna: kolona.key === 'date' })),
        vidimi: koloni.map((kolona) => kolona.key),
        onSvali: svali,
      } : null}
    />
  );
}
