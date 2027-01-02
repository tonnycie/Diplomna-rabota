import { useQuery } from '@tanstack/react-query';
import { evro } from '@shared/pari';

import { MAKS_IZBRANI } from '../adresNaIzbora';
import { kodoveZaSarvara, napishiKodovete, prochetiKodovete } from '../adresNaKodovete';
import type { KodoveAdres, PodredbaNaKodovete, PokazatelNaKodovete } from '../adresNaKodovete';
import { obobshtenieNaKodovete, tablicaNaKodovete } from '../api/analizi';
import type { CouponReportRow } from '../api/analizi';
import { predayNaBrauzara, svaliFayl } from '../api/client';
import { GrafikaPoVreme } from '../components/GrafikaPoVreme';
import { Pomosht } from '../components/Pomosht';
import type { TableColumn } from '../components/templates/DataTablePage';
import {
  ButonSravnenie,
  ChipoveNaIzbora,
  belezhkaZaTablicata,
  liniiSIzbor,
  useIzborZaSravnenie,
} from '../components/analizi/IzborZaSravnenie';
import { KartaNaSpravka } from '../components/analizi/KartaNaSpravka';
import type { CvyatNaKartata } from '../components/analizi/KartaNaSpravka';
import { broyS, chisloBg } from '../components/analizi/ButonIzteglyane';
import {
  GornaChastNaSpravka,
  LentaNaSpravka,
  TablicaNaSpravka,
  liniiNaPerioda,
  useSpravka,
} from '../components/analizi/SkeletNaSpravka';
import { TarseneVLentata } from '../components/analizi/TarseneVLentata';
import type { FormatZaIzteglyane } from '../components/analizi/izteglyaneIzbor';
import { podrazbiranIzgled } from '../izgledNaTablica';
import { obhvatVTekst } from '../periodVTekst';
import { sastoyanieNaKoda, validnostNaKoda, vidNaKoda } from '../spravkiVTekst';

import '../components/templates/FormPage.css';
import './Produkti.css';
import './AnaliziProdukti.css';
import './AnaliziSpravki.css';

/** Двете карти: „Намаление“ е неутрално — повече отстъпки не са нито добре, нито зле сами по себе си. */
const KARTITE: { pokazatel: PokazatelNaKodovete; ime: string; pomosht: string; cvyat: CvyatNaKartata }[] = [
  { pokazatel: 'orders', ime: 'Поръчки с код', pomosht: 'Без отказаните и върнатите.', cvyat: 'rastat-e-dobre' },
  {
    pokazatel: 'amount',
    ime: 'Намаление',
    pomosht: 'Колко са свалили кодовете. Без ДДС, с върнатите поръчки, както „Отстъпки от купони“ в „Приходи“.',
    cvyat: 'neutralen',
  },
];

const IME_NA_POKAZATELYA: Record<PokazatelNaKodovete, string> = { orders: 'Поръчки с код', amount: 'Намаление' };

/** Колоните, които се скриват; „Код“ не се скрива. */
const SKRIVAEMI_KOLONI = [
  { key: 'orders', header: 'Поръчки', visible: true },
  { key: 'returned', header: 'Върнати', visible: true },
  { key: 'amount', header: 'Намаление', visible: true },
  { key: 'validity', header: 'Валидност', visible: true },
  { key: 'kind', header: 'Вид', visible: true },
] as const;

const PODRAZBIRAN_IZGLED = podrazbiranIzgled(SKRIVAEMI_KOLONI, 25);

const PODREDBA_NA_KOLONA: Record<string, PodredbaNaKodovete> = {
  code: 'code',
  orders: 'orders',
  returned: 'returned',
  amount: 'amount',
};

const chislo = chisloBg;

function formatirai(pokazatel: PokazatelNaKodovete, stoynost: number): string {
  return pokazatel === 'amount' ? evro(stoynost) : chislo.format(stoynost);
}

/**
 * „Анализи → Кодове за отстъпка“ (задача „Анализи → четири справки“, 6.4):
 * по купона, а без купон — по текста; преименуваният код е един ред с
 * днешното си име. „Намаление“ е без ДДС и с върнатите — числото на
 * „Отстъпки от купони“ в „Приходи“; върнатите поръчки са в „Върнати“.
 */
export function AnaliziKodovePage() {
  const spravka = useSpravka<KodoveAdres>({
    procheti: prochetiKodovete,
    napishi: napishiKodovete,
    klyuch: 'analizi-kodove',
    podrazbiranIzgled: PODRAZBIRAN_IZGLED,
    podredbaNaKolona: (klyuch) => PODREDBA_NA_KOLONA[klyuch],
    podredbaSledSkrivane: (adres) => ({ podredba: adres.pokazatel }),
  });
  const { adres, izgled, smeni } = spravka;

  const zaObobshtenieto = kodoveZaSarvara(adres, { grupa: true });
  const zaTablicata = kodoveZaSarvara(adres, { podredba: true, stranica: adres.stranica, pageSize: izgled.pageSize });

  const obobshtenie = useQuery({
    queryKey: ['analizi', 'kodove', 'obobshtenie', zaObobshtenieto],
    queryFn: () => obobshtenieNaKodovete(zaObobshtenieto),
    placeholderData: (predishni) => predishni,
  });

  const tablica = useQuery({
    queryKey: ['analizi', 'kodove', 'tablica', zaTablicata],
    queryFn: () => tablicaNaKodovete(zaTablicata),
    placeholderData: (predishni) => predishni,
  });

  const danni = obobshtenie.data;
  const stranica = tablica.data;

  // --- Имената, цветовете и отметките ------------------------------------------

  const imena: Record<string, string> = {};

  for (const seriya of danni?.series ?? []) {
    imena[seriya.key] = seriya.name;
  }

  for (const red of stranica?.items ?? []) {
    imena[red.key] ??= red.code;
  }

  const { cvyatNa, otmetnati, setOtmetnati, zaSravnenie, sravnenieAktivno } =
    useIzborZaSravnenie(adres.izbrani, zaTablicata, MAKS_IZBRANI);

  function izberi(klyuchove: string[]) {
    smeni({ izbrani: klyuchove, tarsene: '', stranica: 1 }, true);
  }

  // --- Изтеглянето ------------------------------------------------------------

  async function svali(format: FormatZaIzteglyane, kolonite: string[]) {
    predayNaBrauzara(await svaliFayl('/api/reports/coupons/export', {
      preset: adres.period,
      from: adres.period === 'custom' ? adres.ot : null,
      to: adres.period === 'custom' ? adres.do : null,
      compare: adres.sravnenie,
      keys: adres.izbrani,
      q: adres.izbrani.length === 0 && adres.tarsene ? adres.tarsene : null,
      sort: adres.podredba,
      desc: adres.posoka === 'desc',
      format,
      columns: kolonite,
    }));
  }

  // --- Колоните ------------------------------------------------------------------

  const vsichkiKoloni: TableColumn<CouponReportRow>[] = [
    {
      key: 'code',
      header: 'Код',
      sortable: true,
      render: (red) => (
        <span className="anl-dva-reda">
          <span>{red.code}</span>
          {red.name && <small>{red.name}</small>}
        </span>
      ),
    },
    { key: 'orders', header: 'Поръчки', sortable: true, align: 'right', render: (red) => chislo.format(red.orders) },
    {
      key: 'returned',
      header: 'Върнати',
      sortable: true,
      align: 'right',
      render: (red) => chislo.format(red.returned),
      headerExtra: <Pomosht label="Върнати" text="Поръчки с този код, които са върнати. Не влизат в „Поръчки“." />,
    },
    { key: 'amount', header: 'Намаление', sortable: true, align: 'right', render: (red) => evro(red.amount) },
    {
      key: 'validity',
      header: 'Валидност',
      render: (red) => {
        if (red.state === null) {
          return '—';
        }

        const duma = sastoyanieNaKoda(red.state);

        return (
          <span className="anl-dva-reda">
            <span>{validnostNaKoda(red.validFrom, red.validTo)}</span>
            {duma && <small>{duma}</small>}
          </span>
        );
      },
    },
    { key: 'kind', header: 'Вид', render: (red) => vidNaKoda(red.kind, red.value) || '—' },
  ];

  const koloni = vsichkiKoloni.filter((kolona) => kolona.key === 'code' || izgled.columns[kolona.key] !== false);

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
      filtri={adres.izbrani.length > 0 && (
        <div className="anl-pokazvane">
          <span className="anl-pokazvane__etiket">Избрани кодове</span>
          <ChipoveNaIzbora
            etiket="Избрани кодове"
            izbrani={adres.izbrani}
            imeNa={(klyuch) => imena[klyuch]}
            rezervnoIme="Код"
            rezervnoImeVMahni="кода"
            cvyatNa={cvyatNa}
            onMahni={(klyuch) => izberi(adres.izbrani.filter((drug) => drug !== klyuch))}
          />
        </div>
      )}
      klasNaKartite="anl-karti--dve"
      karti={KARTITE.map((karta) => (
        <KartaNaSpravka
          key={karta.pokazatel}
          ime={karta.ime}
          karta={danni?.cards[karta.pokazatel]}
          izbrana={adres.pokazatel === karta.pokazatel}
          formatirai={(stoynost) => formatirai(karta.pokazatel, stoynost)}
          pomosht={karta.pomosht}
          cvyat={karta.cvyat}
          bezSravnenie={danni?.comparison === null}
          onIzberi={() => smeni({ pokazatel: karta.pokazatel, podredba: karta.pokazatel, posoka: 'desc', stranica: 1 }, false)}
        />
      ))}
      grafika={danni ? (
        <GrafikaPoVreme
          zaglavie={IME_NA_POKAZATELYA[adres.pokazatel]}
          linii={linii}
          stoynost={(tochka) => tochka[adres.pokazatel]}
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
      ime="Кодове за отстъпка"
      izteglyaneNeaktivno={!stranica || !danni || obobshtenie.isPlaceholderData || tablica.isPlaceholderData}
      koloni={SKRIVAEMI_KOLONI}
    >
      <ButonSravnenie
        zaSravnenie={zaSravnenie}
        maks={MAKS_IZBRANI}
        aktivno={sravnenieAktivno}
        mnozhestveno="кода"
        oshteEdno="Отметни поне още един код."
        onSravni={() => izberi(zaSravnenie)}
      />

      <TarseneVLentata
        stoynost={adres.tarsene}
        placeholder="Търсене на код…"
        onTarsi={(duma) => smeni({ izbrani: [], tarsene: duma, stranica: 1 }, false)}
      />
    </LentaNaSpravka>
  );

  const imaFiltar = adres.izbrani.length > 0 || adres.tarsene !== '';
  const totals = stranica?.totals;

  return (
    <TablicaNaSpravka
      spravka={spravka}
      klas="anl-spravka"
      chaka={tablica.isFetching && stranica !== undefined}
      tablica={{
        title: 'Кодове за отстъпка',
        statusBar,
        filters: filtri,
        resultsNote: belezhkaZaTablicata(tablica),
        columns: koloni,
        rows: stranica?.items ?? [],
        rowId: (red) => red.key,
        rowLabel: (red) => red.code,
        selected: otmetnati,
        onSelectedChange: setOtmetnati,
        page: adres.stranica,
        total: stranica?.total ?? 0,
        emptyTitle:
          stranica === undefined
            ? tablica.isError ? 'Таблицата не се зареди' : 'Зареждане…'
            : adres.tarsene
              ? 'Няма такъв код за този период.'
              : imaFiltar ? 'Няма кодове по този избор.' : 'Няма поръчки с код за отстъпка за този период.',
        emptyHint:
          stranica === undefined
            ? ''
            : imaFiltar ? 'Промени търсенето или избора на кодове.' : 'Избери друг период или друго сравнение.',
        summaryRow:
          totals && totals.coupons > 0 ? (
            <span className="anl-sbor">
              <strong>{broyS(totals.coupons, 'код', 'кода')}</strong>
              {' · '}
              <strong>{broyS(totals.orders, 'поръчка', 'поръчки')}</strong>
              {' · '}
              <strong>{broyS(totals.returned, 'върната', 'върнати')}</strong>
              {' · '}
              <strong>{evro(totals.amount)}</strong> намаление
            </span>
          ) : undefined,
      }}
      izteglyane={stranica && danni ? {
        imeNaSpravkata: 'Кодове за отстъпка',
        klyuchNaSpravkata: 'analizi-kodove',
        periodTekst: obhvatVTekst(danni.period.from, danni.period.to),
        broyRedove: stranica.total,
        koloni: vsichkiKoloni.map((kolona) => ({ klyuch: kolona.key, ime: kolona.header, zadalzhitelna: kolona.key === 'code' })),
        vidimi: koloni.map((kolona) => kolona.key),
        onSvali: svali,
      } : null}
    />
  );
}
