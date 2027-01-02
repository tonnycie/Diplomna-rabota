import { useQuery } from '@tanstack/react-query';
import { evro } from '@shared/pari';

import { MAKS_IZBRANI } from '../adresNaIzbora';
import { kategoriiZaSarvara, napishiKategoriite, prochetiKategoriite } from '../adresNaKategoriite';
import type { KategoriiAdres, PodredbaNaKategoriite, PokazatelNaKategoriite } from '../adresNaKategoriite';
import { obobshtenieNaKategoriite, tablicaNaKategoriite } from '../api/analizi';
import type { CategoryReportRow } from '../api/analizi';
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

import '../components/templates/FormPage.css';
import './Produkti.css';
import './AnaliziProdukti.css';
import './AnaliziSpravki.css';

const NADPISI_NA_POKAZATELITE: Record<PokazatelNaKategoriite, string> = {
  items: 'Разпродадени продукти',
  net: 'Чисти продажби',
  orders: 'Поръчки',
};

/** Колоните, които се скриват; „Категория“ не се скрива. */
const SKRIVAEMI_KOLONI = [
  { key: 'items', header: 'Разпродадени продукти', visible: true },
  { key: 'net', header: 'Чисти продажби', visible: true },
  { key: 'products', header: 'Продукти', visible: true },
  { key: 'orders', header: 'Поръчки', visible: true },
] as const;

const PODRAZBIRAN_IZGLED = podrazbiranIzgled(SKRIVAEMI_KOLONI, 25);

const PODREDBA_NA_KOLONA: Record<string, PodredbaNaKategoriite> = {
  category: 'name',
  items: 'items',
  net: 'net',
  products: 'products',
  orders: 'orders',
};

const BEZ_KATEGORIYA = 'bez-kategoriya';

const chislo = chisloBg;

function formatirai(pokazatel: PokazatelNaKategoriite, stoynost: number): string {
  return pokazatel === 'net' ? evro(stoynost) : chislo.format(stoynost);
}

function klyuchNaRed(red: CategoryReportRow): string {
  return red.categoryId ?? BEZ_KATEGORIYA;
}

/**
 * „Анализи → Категории“ (задача „Анализи → четири справки“, 6.3): продажбата
 * се брои във всяка категория на продукта и в родителите ѝ, затова сборът на
 * редовете е по-голям от общото. Картите и сборният ред са за обединението —
 * всяка продажба веднъж; числата идват от сървъра.
 */
export function AnaliziKategoriiPage() {
  const spravka = useSpravka<KategoriiAdres>({
    procheti: prochetiKategoriite,
    napishi: napishiKategoriite,
    klyuch: 'analizi-kategorii',
    podrazbiranIzgled: PODRAZBIRAN_IZGLED,
    podredbaNaKolona: (klyuch) => PODREDBA_NA_KOLONA[klyuch],
    podredbaSledSkrivane: (adres) => ({ podredba: adres.pokazatel }),
  });
  const { adres, izgled, smeni } = spravka;

  const zaObobshtenieto = kategoriiZaSarvara(adres, { grupa: true });
  const zaTablicata = kategoriiZaSarvara(adres, { podredba: true, stranica: adres.stranica, pageSize: izgled.pageSize });

  const obobshtenie = useQuery({
    queryKey: ['analizi', 'kategorii', 'obobshtenie', zaObobshtenieto],
    queryFn: () => obobshtenieNaKategoriite(zaObobshtenieto),
    placeholderData: (predishni) => predishni,
  });

  const tablica = useQuery({
    queryKey: ['analizi', 'kategorii', 'tablica', zaTablicata],
    queryFn: () => tablicaNaKategoriite(zaTablicata),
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
    if (red.categoryId) {
      imena[red.categoryId] ??= red.path.join(' › ');
    }
  }

  const { cvyatNa, otmetnati, setOtmetnati, zaSravnenie, sravnenieAktivno } =
    useIzborZaSravnenie(adres.izbrani, zaTablicata, MAKS_IZBRANI);

  function izberi(idta: string[]) {
    smeni({ izbrani: idta, tarsene: '', stranica: 1 }, true);
  }

  // --- Изтеглянето ------------------------------------------------------------

  async function svali(format: FormatZaIzteglyane, kolonite: string[]) {
    predayNaBrauzara(await svaliFayl('/api/reports/categories/export', {
      preset: adres.period,
      from: adres.period === 'custom' ? adres.ot : null,
      to: adres.period === 'custom' ? adres.do : null,
      compare: adres.sravnenie,
      categoryIds: adres.izbrani,
      q: adres.izbrani.length === 0 && adres.tarsene ? adres.tarsene : null,
      sort: adres.podredba,
      desc: adres.posoka === 'desc',
      format,
      columns: kolonite,
    }));
  }

  // --- Колоните ------------------------------------------------------------------

  const vsichkiKoloni: TableColumn<CategoryReportRow>[] = [
    {
      key: 'category',
      header: 'Категория',
      sortable: true,
      render: (red) => (
        <span className="anl-pat">
          <span>
            {red.path.slice(0, -1).map((ime, index) => (
              <span key={`${ime}-${index}`}>{ime} › </span>
            ))}
            <span className="anl-pat__posledno">{red.path[red.path.length - 1]}</span>
          </span>
        </span>
      ),
      headerExtra: (
        <Pomosht
          label="Категория"
          text="Продажбата се брои във всяка категория на продукта и в родителите ѝ. Затова сборът на редовете е по-голям от общото."
        />
      ),
    },
    { key: 'items', header: 'Разпродадени продукти', sortable: true, align: 'right', render: (red) => chislo.format(red.items) },
    { key: 'net', header: 'Чисти продажби', sortable: true, align: 'right', render: (red) => evro(red.net) },
    { key: 'products', header: 'Продукти', sortable: true, align: 'right', render: (red) => chislo.format(red.products) },
    { key: 'orders', header: 'Поръчки', sortable: true, align: 'right', render: (red) => chislo.format(red.orders) },
  ];

  const koloni = vsichkiKoloni.filter((kolona) => kolona.key === 'category' || izgled.columns[kolona.key] !== false);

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
          <span className="anl-pokazvane__etiket">Избрани категории</span>
          <ChipoveNaIzbora
            etiket="Избрани категории"
            izbrani={adres.izbrani}
            imeNa={(id) => imena[id]}
            rezervnoIme="Категория"
            rezervnoImeVMahni="категорията"
            cvyatNa={cvyatNa}
            onMahni={(id) => izberi(adres.izbrani.filter((drug) => drug !== id))}
          />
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
      ime="Категории"
      izteglyaneNeaktivno={!stranica || !danni || obobshtenie.isPlaceholderData || tablica.isPlaceholderData}
      koloni={SKRIVAEMI_KOLONI}
    >
      <ButonSravnenie
        zaSravnenie={zaSravnenie}
        maks={MAKS_IZBRANI}
        aktivno={sravnenieAktivno}
        mnozhestveno="категории"
        oshteEdno="Отметни поне още една категория."
        onSravni={() => izberi(zaSravnenie)}
      />

      <TarseneVLentata
        stoynost={adres.tarsene}
        placeholder="Търсене на категория…"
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
        title: 'Категории',
        statusBar,
        filters: filtri,
        resultsNote: belezhkaZaTablicata(tablica),
        columns: koloni,
        rows: stranica?.items ?? [],
        rowId: klyuchNaRed,
        rowLabel: (red) => red.path.join(' › '),
        // „Без категория“ няма отметка: не е категория, с която да се сравнява.
        rowSelectable: (red) => red.categoryId !== null,
        selected: otmetnati,
        onSelectedChange: setOtmetnati,
        page: adres.stranica,
        total: stranica?.total ?? 0,
        emptyTitle:
          stranica === undefined
            ? tablica.isError ? 'Таблицата не се зареди' : 'Зареждане…'
            : adres.tarsene
              ? 'Няма категория с това име и продажби за периода.'
              : imaFiltar ? 'Няма категории по този избор.' : 'Няма продажби за този период.',
        emptyHint:
          stranica === undefined
            ? ''
            : imaFiltar ? 'Промени търсенето или избора на категории.' : 'Избери друг период или друго сравнение.',
        summaryRow:
          totals && (totals.categories > 0 || totals.items > 0) ? (
            <span className="anl-sbor">
              <strong>{broyS(totals.categories, 'категория', 'категории')}</strong>
              {' · '}
              <strong>{broyS(totals.items, 'бройка', 'бройки')}</strong>
              {' · '}
              <strong>{evro(totals.net)}</strong> чисти продажби
              {' · '}
              <strong>{broyS(totals.products, 'продукт', 'продукта')}</strong>
              {' · '}
              <strong>{broyS(totals.orders, 'поръчка', 'поръчки')}</strong>
            </span>
          ) : undefined,
      }}
      izteglyane={stranica && danni ? {
        imeNaSpravkata: 'Категории',
        klyuchNaSpravkata: 'analizi-kategorii',
        periodTekst: obhvatVTekst(danni.period.from, danni.period.to),
        broyRedove: stranica.total,
        koloni: vsichkiKoloni.map((kolona) => ({ klyuch: kolona.key, ime: kolona.header, zadalzhitelna: kolona.key === 'category' })),
        vidimi: koloni.map((kolona) => kolona.key),
        onSvali: svali,
      } : null}
    />
  );
}
