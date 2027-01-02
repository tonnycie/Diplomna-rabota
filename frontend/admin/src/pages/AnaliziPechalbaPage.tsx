import { useMemo, useState } from 'react';
import { Link } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { evro } from '@shared/pari';

import {
  napishiPechalbata,
  pechalbaZaSarvara,
  prochetiPechalbata,
} from '../adresNaPechalbata';
import type { PechalbaAdres, PodredbaNaPechalbata, PokazatelNaPechalbata } from '../adresNaPechalbata';
import { obobshtenieNaPechalbata, popalniLipsvashtite } from '../api/analizi';
import type { ProfitPoint, ProfitReportSummary } from '../api/analizi';
import { predayNaBrauzara, svaliFayl } from '../api/client';
import { drobVProcent } from '../danatsiVPole';
import { GrafikaPoVreme } from '../components/GrafikaPoVreme';
import { Pomosht } from '../components/Pomosht';
import { Vapros } from '../components/Vapros';
import type { TableColumn } from '../components/templates/DataTablePage';
import { KartaNaSpravka } from '../components/analizi/KartaNaSpravka';
import type { CvyatNaKartata } from '../components/analizi/KartaNaSpravka';
import { broyS, chisloBg } from '../components/analizi/ButonIzteglyane';
import { greshkaVTekst } from '../components/analizi/GreshkaNaSpravka';
import {
  GornaChastNaSpravka,
  LentaNaSpravka,
  TablicaNaSpravka,
  liniiNaPerioda,
  useSpravka,
} from '../components/analizi/SkeletNaSpravka';
import type { FormatZaIzteglyane, VidRed } from '../components/analizi/izteglyaneIzbor';
import { podrazbiranIzgled } from '../izgledNaTablica';
import {
  dumaZaKofi,
  kofaVTekst,
  obhvatVTekst,
  zaglavieNaKofata,
} from '../periodVTekst';
import { podrediPechalbata } from '../podredbaNaPechalbata';
import { stranicaOtRedovete } from '../podredbaNaPrihodite';

import '../components/templates/FormPage.css';
import './AnaliziPrihodi.css';
import './AnaliziPechalba.css';

/**
 * Петте карти (Р325): името, подсказката и какво значи ръстът. Себестойността
 * и платеното на куриера растат „зле“. Данъкът няма карта: той няма стойност
 * по дни (Р328), затова е в сметката.
 */
const KARTITE: { pokazatel: PokazatelNaPechalbata; ime: string; pomosht: string; cvyat: CvyatNaKartata }[] = [
  {
    pokazatel: 'net',
    ime: 'Чисти продажби',
    pomosht: 'Същото число като в „Приходи“: брутни продажби минус върнати и отстъпки. Без ДДС и доставка.',
    cvyat: 'rastat-e-dobre',
  },
  {
    pokazatel: 'shipping',
    ime: 'Доставка',
    pomosht: 'Платената от клиентите доставка — същото число като в „Приходи“. Без ДДС.',
    cvyat: 'rastat-e-dobre',
  },
  {
    pokazatel: 'cost',
    ime: 'Себестойност',
    pomosht: 'Доставната цена на продадените бройки, записана в поръчката в деня на продажбата. Без ДДС.',
    cvyat: 'rastat-e-zle',
  },
  {
    pokazatel: 'courier',
    ime: 'Платено на куриера',
    pomosht: 'Какво струва пратката на магазина, записано в поръчката. И върнатата поръчка го плаща. Без ДДС.',
    cvyat: 'rastat-e-zle',
  },
  {
    pokazatel: 'profit',
    ime: 'Печалба преди данъци',
    pomosht: 'Чисти продажби на продуктите с доставна цена плюс доставката, минус себестойността и платеното на куриера.',
    cvyat: 'rastat-e-dobre',
  },
];

const IME_NA_POKAZATELYA = Object.fromEntries(KARTITE.map((karta) => [karta.pokazatel, karta.ime])) as Record<
  PokazatelNaPechalbata,
  string
>;

/** Колоните, които се скриват; „Дата“ не се скрива. Имената са от таблицата. */
const SKRIVAEMI_KOLONI = [
  { key: 'orders', header: 'Поръчки', visible: true },
  { key: 'net', header: 'Чисти продажби', visible: true },
  { key: 'netWithoutCost', header: 'Без доставна цена', visible: true },
  { key: 'shipping', header: 'Доставка', visible: true },
  { key: 'cost', header: 'Себестойност', visible: true },
  { key: 'courier', header: 'Платено на куриера', visible: true },
  { key: 'profit', header: 'Печалба', visible: true },
] as const;

const PODRAZBIRAN_IZGLED = podrazbiranIzgled(SKRIVAEMI_KOLONI, 25);

/** Видовете ред в прозореца „Изтегляне“: „Ден · 731 реда“. */
const IMENA_NA_VIDOVETE: Record<VidRed['klyuch'], string> = {
  hour: 'Час',
  day: 'Ден',
  week: 'Седмица',
  month: 'Месец',
};

/** Защо таблицата е без данък — решение 15, казано на човека. */
const ZASHTO_BEZ_DANAK =
  'Данък по редове няма: той се смята веднъж за цялата година върху печалбата ѝ, '
  + 'а загубата в един ден намалява данъка на другите. Затова е само в сметката над графиката.';

const chislo = chisloBg;

function klyuchNaRed(red: ProfitPoint): string {
  return `${red.start}:${red.hour ?? ''}`;
}

/** „10% за 2027“ — ставката е дроб от сървъра; тук само се изписва. */
function stavkaZaGodina(stavka: number, godina: number): string {
  return `${drobVProcent(stavka)}% за ${godina}`;
}

/**
 * Сметката за избрания период (Р325, Р328, Р329): най-важното на страницата.
 * Всяко число е от сървъра — тук само се подреждат редовете.
 */
function Smetka({ danni }: { danni: ProfitReportSummary }) {
  const { totals, taxes } = danni;
  const godiniSDividend = taxes.years.filter((godina) => godina.legalForm === 'Company');

  return (
    <section className="pch-smetka" aria-labelledby="pch-smetka-zaglavie">
      <h2 className="pch-smetka__zaglavie" id="pch-smetka-zaglavie">
        Сметка за {obhvatVTekst(danni.period.from, danni.period.to)}
      </h2>

      <dl className="pch-smetka__redove">
        <div className="pch-smetka__red">
          <dt>Чисти продажби</dt>
          <dd>{evro(totals.net)}</dd>
        </div>
        <div className="pch-smetka__red">
          <dt>− Продажби без доставна цена</dt>
          <dd>{evro(totals.netWithoutCost)}</dd>
        </div>
        <div className="pch-smetka__red">
          <dt>+ Доставка от клиентите</dt>
          <dd>{evro(totals.shipping)}</dd>
        </div>
        <div className="pch-smetka__red">
          <dt>− Себестойност</dt>
          <dd>{evro(totals.cost)}</dd>
        </div>
        <div className="pch-smetka__red">
          <dt>− Платено на куриера</dt>
          <dd>{evro(totals.courier)}</dd>
        </div>
        <div className="pch-smetka__red pch-smetka__red--sbor">
          <dt>= Печалба преди данъци</dt>
          <dd>{evro(totals.profit)}</dd>
        </div>

        {taxes.years.map((godina) => (
          <div className="pch-smetka__red" key={`danak-${godina.year}`}>
            <dt>
              − Данък върху печалбата ({stavkaZaGodina(godina.profitRate, godina.year)})
              {godina.profit < 0 && <span className="pch-smetka__belezhka"> година на загуба — без данък</span>}
              {/* Без свой запис ставката е от най-близката предходна година, а без такава — подразбирането. */}
              {godina.isDefault && <span className="pch-smetka__belezhka"> няма запис за годината</span>}
            </dt>
            <dd>{evro(godina.profitTax)}</dd>
          </div>
        ))}

        {godiniSDividend.map((godina) => (
          <div className="pch-smetka__red" key={`dividend-${godina.year}`}>
            <dt>
              − Данък върху дивидента ({stavkaZaGodina(godina.dividendRate, godina.year)}),
              {' '}ако изтеглиш цялата печалба
            </dt>
            <dd>{evro(godina.dividendTax)}</dd>
          </div>
        ))}

        <div className="pch-smetka__red pch-smetka__red--ostava">
          <dt>= Остава</dt>
          <dd>{evro(taxes.left)}</dd>
        </div>
      </dl>

      <p className="pch-smetka__dds">
        ДДС, начислен на клиентите: <strong>{evro(danni.vat)}</strong>. Той не е твоя печалба и вече е изваден.
      </p>

      <p className="pch-smetka__poyasnenie">
        Данъкът е ориентировъчен: наем, заплати, реклама и другите разходи на магазина не влизат в сметката.
        {taxes.years.some((godina) => godina.isDefault)
          && ' За година без запис в „Данъци“ важи най-близката предходна година, а ако и нея я няма — фирма, 10% върху печалбата и 5% върху дивидента.'}
      </p>
    </section>
  );
}

/**
 * Продажбите без доставна цена и поръчките без куриер (Р326): стоят над
 * сметката, с имената и „Попълни липсващите“.
 */
function Lipsvashti({ danni }: { danni: ProfitReportSummary }) {
  const { missing } = danni;
  const kesh = useQueryClient();
  const [pita, setPita] = useState(false);
  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);

  const popalvane = useMutation({
    mutationFn: popalniLipsvashtite,
    onSuccess: (rezultat) => {
      setPita(false);
      setSaobshtenie(
        rezultat.lines === 0 && rezultat.orders === 0
          ? 'Нямаше какво да се попълни: продуктите и методите още са без цена.'
          : `Попълнени: ${broyS(rezultat.lines, 'ред', 'реда')} и ${broyS(rezultat.orders, 'поръчка', 'поръчки')}.`,
      );
      void kesh.invalidateQueries({ queryKey: ['analizi'] });
    },
  });

  if (missing.lines === 0 && missing.ordersWithoutCourier === 0) {
    return saobshtenie ? <p className="pch-lipsva pch-lipsva--gotovo" role="status">{saobshtenie}</p> : null;
  }

  return (
    <section className="pch-lipsva" aria-label="Липсващи данни">
      {missing.lines > 0 && (
        <p className="pch-lipsva__tekst">
          <strong>
            {broyS(missing.productCount, 'продукт е продаден', 'продукта са продадени')} без доставна цена
          </strong>
          {' '}<span className="pch-suma">({evro(missing.net)})</span> и не {missing.productCount === 1 ? 'влиза' : 'влизат'} в печалбата.
        </p>
      )}

      {missing.products.length > 0 && (
        <ul className="pch-lipsva__imena">
          {missing.products.map((produkt, poreden) => (
            <li key={produkt.productId ?? `iztrit-${poreden}`}>
              {produkt.productId
                ? <Link to={`/produkti/${produkt.productId}`}>{produkt.name}</Link>
                : <span>{produkt.name} (не е в каталога)</span>}
            </li>
          ))}
          {missing.productCount > missing.products.length && (
            <li className="pch-lipsva__oshte">и още {chislo.format(missing.productCount - missing.products.length)}</li>
          )}
        </ul>
      )}

      {missing.ordersWithoutCourier > 0 && (
        <p className="pch-lipsva__tekst">
          <strong>{broyS(missing.ordersWithoutCourier, 'поръчка е', 'поръчки са')} без платено на куриера</strong>
          {' '}и печалбата {missing.ordersWithoutCourier === 1 ? 'ѝ' : 'им'} изглежда по-голяма, отколкото е.
        </p>
      )}

      <div className="pch-lipsva__deystviya">
        <button type="button" className="forma__but" onClick={() => setPita(true)}>
          Попълни липсващите
        </button>
        {saobshtenie && <span role="status">{saobshtenie}</span>}
      </div>

      {popalvane.isError && (
        <p className="pch-lipsva__greshka" role="alert">
          {greshkaVTekst(popalvane.error, 'Липсващите не се попълниха. Опитай пак.')}
        </p>
      )}

      {pita && (
        <Vapros
          title="Да попълня ли липсващите?"
          text={
            'В празните полета на старите поръчки, за всички периоди, ще запиша сегашната доставна цена '
            + 'на продукта и сегашната цена на куриера за метода. Числата са днешните, а не от деня на '
            + 'продажбата. Попълнено число не се сменя повече; ред с изтрит вариант и поръчка с изтрит '
            + 'метод остават празни.'
          }
          confirmLabel="Попълни"
          busy={popalvane.isPending}
          onConfirm={() => popalvane.mutate()}
          onClose={() => setPita(false)}
        />
      )}
    </section>
  );
}

/**
 * „Анализи → Печалба“ (задача „Доставка с карта, данъци и печалба“, Етап 8)
 * по образеца на „Приходи“: пет карти, сметката с данъците, графика и таблица
 * по кофи.
 *
 * Една заявка носи всичко: картите, графиката и редовете на таблицата са едни
 * и същи точки, сборният ред е `totals`, а данъците — `taxes` от сървъра.
 * Браузърът само подрежда и разделя на страници — пари не смята.
 */
export function AnaliziPechalbaPage() {
  const spravka = useSpravka<PechalbaAdres>({
    procheti: prochetiPechalbata,
    napishi: napishiPechalbata,
    klyuch: 'analizi-pechalba',
    podrazbiranIzgled: PODRAZBIRAN_IZGLED,
    podredbaNaKolona: (klyuch) => klyuch as PodredbaNaPechalbata,
    podredbaSledSkrivane: () => ({ podredba: 'date' }),
  });
  const { adres, izgled, smeni } = spravka;

  // --- Данните ---------------------------------------------------------------

  const zapitvane = pechalbaZaSarvara(adres);

  const zayavka = useQuery({
    queryKey: ['analizi', 'pechalba', zapitvane],
    queryFn: () => obobshtenieNaPechalbata(zapitvane),
    placeholderData: (predishni) => predishni,
  });

  const danni = zayavka.data;
  const grupa = danni?.group ?? 'day';

  // --- Таблицата: подредба и страници в браузъра ----------------------------

  const podredeni = useMemo(
    () => podrediPechalbata(danni?.points ?? [], adres.podredba, adres.posoka === 'desc'),
    [danni, adres.podredba, adres.posoka],
  );

  const stranici = Math.max(1, Math.ceil(podredeni.length / izgled.pageSize));
  const stranica = Math.min(adres.stranica, stranici);
  const redove = stranicaOtRedovete(podredeni, stranica, izgled.pageSize);

  function pari(
    pole: Exclude<PodredbaNaPechalbata, 'date' | 'orders'>,
    ime: string,
    pomosht?: string,
  ): TableColumn<ProfitPoint> {
    return {
      key: pole,
      header: ime,
      sortable: true,
      align: 'right',
      render: (red) => (
        <span className={red[pole] < 0 ? 'pch-minus' : undefined}>{evro(red[pole])}</span>
      ),
      headerExtra: pomosht ? <Pomosht label={ime} text={pomosht} /> : undefined,
    };
  }

  const vsichkiKoloni: TableColumn<ProfitPoint>[] = [
    {
      key: 'date',
      header: zaglavieNaKofata(grupa),
      sortable: true,
      render: (red) => kofaVTekst(grupa, red.start, red.end, red.hour),
    },
    {
      key: 'orders',
      header: 'Поръчки',
      sortable: true,
      align: 'right',
      render: (red) => chislo.format(red.orders),
      headerExtra: <Pomosht label="Поръчки" text="Без отказаните и върнатите, както в „Приходи“. Платеното на куриера за върнатите пак е в печалбата." />,
    },
    pari('net', 'Чисти продажби'),
    pari('netWithoutCost', 'Без доставна цена', 'Чистото на продадените без доставна цена. Не влиза в печалбата: иначе би изглеждало като 100% печалба.'),
    pari('shipping', 'Доставка'),
    pari('cost', 'Себестойност'),
    pari('courier', 'Платено на куриера'),
    pari('profit', 'Печалба', ZASHTO_BEZ_DANAK),
  ];

  const koloni = vsichkiKoloni.filter(
    (kolona) => kolona.key === 'date' || izgled.columns[kolona.key] !== false,
  );

  // --- Графиката --------------------------------------------------------------

  const bezSravnenie = danni?.comparison === null;
  const linii = danni
    ? liniiNaPerioda(
      adres,
      danni,
      evro(danni.cards[adres.pokazatel].value),
      evro(danni.cards[adres.pokazatel].previous),
    )
    : [];

  // --- Изтеглянето ------------------------------------------------------------

  const periodTekst = danni ? obhvatVTekst(danni.period.from, danni.period.to) : '';

  const vidoveRed: VidRed[] = (danni?.fileGroups ?? []).map((vid) => ({
    klyuch: vid.group,
    ime: IMENA_NA_VIDOVETE[vid.group],
    broy: vid.rows,
    parvaKolona: zaglavieNaKofata(vid.group),
  }));

  async function svali(format: FormatZaIzteglyane, kolonite: string[], vidRed: VidRed['klyuch'] | null) {
    // Файлът е от същата справка, със същите колони и „Общо“; данъкът не е
    // в него — той е за целия период, не за ред.
    predayNaBrauzara(await svaliFayl('/api/reports/profit/export', {
      preset: adres.period,
      from: adres.period === 'custom' ? adres.ot : null,
      to: adres.period === 'custom' ? adres.do : null,
      compare: adres.sravnenie,
      group: vidRed ?? danni?.group ?? (adres.grupa || null),
      sort: adres.podredba,
      desc: adres.posoka === 'desc',
      format,
      columns: kolonite,
    }));
  }

  // --- Части ------------------------------------------------------------------------

  const statusBar = (
    <GornaChastNaSpravka
      spravka={spravka}
      otSarvara={danni}
      zayavka={zayavka}
      greshki={{ nezaredeni: 'Печалбата не се зареди.', neobnoveni: 'Печалбата не се обнови.' }}
      klasNaKartite="anl-karti--pet"
      karti={KARTITE.map((karta) => (
        <KartaNaSpravka
          key={karta.pokazatel}
          ime={karta.ime}
          karta={danni?.cards[karta.pokazatel]}
          izbrana={adres.pokazatel === karta.pokazatel}
          formatirai={evro}
          pomosht={karta.pomosht}
          cvyat={karta.cvyat}
          bezSravnenie={bezSravnenie}
          onIzberi={() =>
            smeni({ pokazatel: karta.pokazatel, podredba: karta.pokazatel, posoka: 'desc', stranica: 1 }, false)}
        />
      ))}
      podKartite={danni ? (
        <div className="pch-pod-kartite">
          <Lipsvashti danni={danni} />
          <Smetka danni={danni} />
        </div>
      ) : null}
      grafika={danni ? (
        <GrafikaPoVreme
          zaglavie={IME_NA_POKAZATELYA[adres.pokazatel]}
          linii={linii}
          stoynost={(tochka) => tochka[adres.pokazatel]}
          celi={false}
          formatirai={evro}
          grupa={danni.group}
          razresheni={danni.allowedGroups}
          onGrupa={(nova) => smeni({ grupa: nova, stranica: 1 }, false)}
          vid={adres.vid}
          onVid={(vid) => smeni({ vid }, false)}
        />
      ) : null}
    />
  );

  const filtri = (
    <LentaNaSpravka
      spravka={spravka}
      ime="Печалба"
      izteglyaneNeaktivno={!danni || zayavka.isPlaceholderData}
      koloni={SKRIVAEMI_KOLONI}
    >
      <span className="anl-lenta__razdel" />
    </LentaNaSpravka>
  );

  const totals = danni?.totals;

  return (
    <TablicaNaSpravka
      spravka={spravka}
      klas="anl-prihodi anl-pechalba"
      chaka={zayavka.isFetching && danni !== undefined}
      tablica={{
        title: 'Печалба',
        statusBar,
        filters: filtri,
        columns: koloni,
        rows: redove,
        rowId: klyuchNaRed,
        selectable: false,
        page: stranica,
        total: podredeni.length,
        emptyTitle: zayavka.isError ? 'Таблицата не се зареди' : 'Зареждане…',
        emptyHint: '',
        summaryRow:
          totals ? (
            <span className="anl-sbor">
              <strong>{chislo.format(totals.rows)} {dumaZaKofi(grupa, totals.rows)}</strong>
              {' · '}
              <strong>{broyS(totals.orders, 'поръчка', 'поръчки')}</strong>
              {' · '}
              <strong>{evro(totals.net)}</strong> чисти
              {' · '}
              <strong>{evro(totals.netWithoutCost)}</strong> без доставна цена
              {' · '}
              <strong>{evro(totals.shipping)}</strong> доставка
              {' · '}
              <strong>{evro(totals.cost)}</strong> себестойност
              {' · '}
              <strong>{evro(totals.courier)}</strong> куриер
              {' · '}
              <strong>{evro(totals.profit)}</strong> печалба
            </span>
          ) : undefined,
      }}
      izteglyane={danni ? {
        imeNaSpravkata: 'Печалба',
        klyuchNaSpravkata: 'analizi-pechalba',
        periodTekst,
        broyRedove: danni.points.length,
        koloni: vsichkiKoloni.map((kolona) => ({
          klyuch: kolona.key,
          ime: kolona.header,
          zadalzhitelna: kolona.key === 'date',
        })),
        vidimi: koloni.map((kolona) => kolona.key),
        vidoveRed,
        podrazbiranVidRed: adres.period === 'all' ? 'day' : danni.group,
        onSvali: svali,
      } : null}
    />
  );
}
