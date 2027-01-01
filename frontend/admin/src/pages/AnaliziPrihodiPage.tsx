import { useMemo, useRef, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { evro } from '@shared/pari';

import {
  napishiPrihodite,
  prihodiZaSarvara,
  prochetiPrihodite,
} from '../adresNaPrihodite';
import type { PodredbaNaPrihodite, PokazatelNaPrihodite, PrihodiAdres } from '../adresNaPrihodite';
import { obobshtenieNaPrihodite } from '../api/analizi';
import type { RevenuePoint } from '../api/analizi';
import { predayNaBrauzara, svaliFayl } from '../api/client';
import { useAuth } from '../auth/AuthProvider';
import { GrafikaPoVreme } from '../components/GrafikaPoVreme';
import type { LiniyaNaGrafikata } from '../components/GrafikaPoVreme';
import { IzborNaPeriod } from '../components/IzborNaPeriod';
import { Pomosht } from '../components/Pomosht';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { GreshkaNaSpravka, eOtkazZaIzbora, greshkaVTekst } from '../components/analizi/GreshkaNaSpravka';
import { KartaNaSpravka } from '../components/analizi/KartaNaSpravka';
import type { CvyatNaKartata } from '../components/analizi/KartaNaSpravka';
import { ButonIzteglyane, broyS, chisloBg } from '../components/analizi/ButonIzteglyane';
import { MenyuTriTochki } from '../components/analizi/MenyuTriTochki';
import { ProzorecZaIzteglyane } from '../components/analizi/ProzorecZaIzteglyane';
import type { FormatZaIzteglyane, VidRed } from '../components/analizi/izteglyaneIzbor';
import { useIzgled } from '../hooks/useIzgled';
import { podrazbiranIzgled } from '../izgledNaTablica';
import {
  NADPISI_NA_PERIODITE,
  NADPISI_NA_SRAVNENIYATA,
  dumaZaKofi,
  kofaVTekst,
  obhvatVTekst,
  zaglavieNaKofata,
} from '../periodVTekst';
import { podrediPrihodite, stranicaOtRedovete } from '../podredbaNaPrihodite';

import '../components/templates/FormPage.css';
import './AnaliziPrihodi.css';

/** Седемте карти: името, подсказката до картата и какво значи ръстът (цветът на процента). */
const KARTITE: { pokazatel: PokazatelNaPrihodite; ime: string; pomosht: string; cvyat: CvyatNaKartata }[] = [
  {
    pokazatel: 'gross',
    ime: 'Брутни продажби',
    pomosht: 'Стойността на продуктите преди отстъпките. Без ДДС и доставка.',
    cvyat: 'rastat-e-dobre',
  },
  {
    pokazatel: 'returns',
    ime: 'Върнати',
    pomosht: 'Продуктите от поръчки със състояние „Върната“, в деня на поръчката. Без ДДС.',
    cvyat: 'rastat-e-zle',
  },
  {
    pokazatel: 'coupons',
    ime: 'Отстъпки от купони',
    pomosht: 'Колко са свалили купоните. Без ДДС.',
    cvyat: 'neutralen',
  },
  {
    pokazatel: 'net',
    ime: 'Чисти продажби',
    pomosht: 'Брутни продажби минус върнати и отстъпки. Без ДДС и доставка.',
    cvyat: 'rastat-e-dobre',
  },
  {
    pokazatel: 'vat',
    ime: 'ДДС',
    pomosht: 'Данъкът върху продуктите и доставката. Спрямо фактурите може да има разлика от стотинки.',
    cvyat: 'neutralen',
  },
  {
    pokazatel: 'shipping',
    ime: 'Доставка',
    pomosht: 'Платената от клиентите доставка. Без ДДС.',
    cvyat: 'rastat-e-dobre',
  },
  {
    pokazatel: 'total',
    ime: 'Общо продажби',
    pomosht: 'Чисти продажби плюс ДДС и доставка: платеното от клиентите, без върнатите поръчки.',
    cvyat: 'rastat-e-dobre',
  },
];

const IME_NA_POKAZATELYA = Object.fromEntries(KARTITE.map((karta) => [karta.pokazatel, karta.ime])) as Record<
  PokazatelNaPrihodite,
  string
>;

/** Колоните, които се скриват; „Дата“ не се скрива. Имената са от таблицата. */
const SKRIVAEMI_KOLONI = [
  { key: 'orders', header: 'Поръчки', visible: true },
  { key: 'gross', header: 'Брутни продажби', visible: true },
  { key: 'returns', header: 'Върнати', visible: true },
  { key: 'coupons', header: 'Отстъпки от купони', visible: true },
  { key: 'net', header: 'Чисти продажби', visible: true },
  { key: 'vat', header: 'ДДС', visible: true },
  { key: 'shipping', header: 'Доставка', visible: true },
  { key: 'total', header: 'Общо продажби', visible: true },
] as const;

const PODRAZBIRAN_IZGLED = podrazbiranIzgled(SKRIVAEMI_KOLONI, 25);

/** Видовете ред в прозореца „Изтегляне“: „Ден · 731 реда“. */
const IMENA_NA_VIDOVETE: Record<VidRed['klyuch'], string> = {
  hour: 'Час',
  day: 'Ден',
  week: 'Седмица',
  month: 'Месец',
};

const chislo = chisloBg;


function klyuchNaRed(red: RevenuePoint): string {
  return `${red.start}:${red.hour ?? ''}`;
}

/**
 * „Анализи → Приходи“ (задача „Анализи → Приходи“, Етап 5) по образеца на
 * WooCommerce → Analytics → Revenue: седем карти, графика и таблица по кофи.
 *
 * Една заявка носи всичко (Р269): картите, графиката и редовете на
 * таблицата са едни и същи точки, а сборният ред е `totals` от сървъра.
 * Браузърът само подрежда и разделя на страници — пари не събира.
 */
export function AnaliziPrihodiPage() {
  const { user } = useAuth();
  const [parametri] = useSearchParams();
  const navigiray = useNavigate();
  const kesh = useQueryClient();
  const izteglyaneRef = useRef<HTMLButtonElement>(null);

  const adres = useMemo(() => prochetiPrihodite(parametri), [parametri]);
  const [izgled, setIzgled] = useIzgled('analizi-prihodi', user?.id, PODRAZBIRAN_IZGLED);
  const [prozorecOtvoren, setProzorecOtvoren] = useState(false);

  /** „Обновяване“ е нова стъпка в историята; останалото заменя текущата. */
  function smeni(promeni: Partial<PrihodiAdres>, novaStapka: boolean) {
    navigiray(napishiPrihodite({ ...adres, ...promeni }), { replace: !novaStapka });
  }

  // --- Данните ---------------------------------------------------------------

  const zapitvane = prihodiZaSarvara(adres);

  // Ключът е заявката: закъснял отговор за стар избор отива в стария ключ и
  // не замества новия. Докато новите данни пътуват, старите стоят приглушени.
  const spravka = useQuery({
    queryKey: ['analizi', 'prihodi', zapitvane],
    queryFn: () => obobshtenieNaPrihodite(zapitvane),
    placeholderData: (predishni) => predishni,
  });

  const danni = spravka.data;
  const grupa = danni?.group ?? 'day';

  // --- Таблицата: подредба и страници в браузъра ----------------------------

  const podredeni = useMemo(
    () => podrediPrihodite(danni?.points ?? [], adres.podredba, adres.posoka === 'desc'),
    [danni, adres.podredba, adres.posoka],
  );

  const stranici = Math.max(1, Math.ceil(podredeni.length / izgled.pageSize));
  const stranica = Math.min(adres.stranica, stranici);
  const redove = stranicaOtRedovete(podredeni, stranica, izgled.pageSize);

  function pari(pole: Exclude<PodredbaNaPrihodite, 'date' | 'orders'>, ime: string): TableColumn<RevenuePoint> {
    return {
      key: pole,
      header: ime,
      sortable: true,
      align: 'right',
      render: (red) => evro(red[pole]),
    };
  }

  const vsichkiKoloni: TableColumn<RevenuePoint>[] = [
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
      // Числото не е връзка: „Анализи → Поръчки“ още няма.
      render: (red) => chislo.format(red.orders),
      headerExtra: <Pomosht label="Поръчки" text="Без отказаните и върнатите." />,
    },
    pari('gross', 'Брутни продажби'),
    pari('returns', 'Върнати'),
    pari('coupons', 'Отстъпки от купони'),
    pari('net', 'Чисти продажби'),
    pari('vat', 'ДДС'),
    pari('shipping', 'Доставка'),
    pari('total', 'Общо продажби'),
  ];

  const koloni = vsichkiKoloni.filter(
    (kolona) => kolona.key === 'date' || izgled.columns[kolona.key] !== false,
  );

  /** Редовете на страница — от трите точки и от долната лента: запомнят се и връщат на първа страница. */
  function smeniRedovete(pageSize: number) {
    setIzgled({ ...izgled, pageSize });
    smeni({ stranica: 1 }, false);
  }

  function smeniKolona(klyuch: string, vidima: boolean) {
    setIzgled({ ...izgled, columns: { ...izgled.columns, [klyuch]: vidima } });

    // Скрита подредена колона връща подредбата по „Дата“, низходящо.
    if (!vidima && klyuch === adres.podredba) {
      smeni({ podredba: 'date', posoka: 'desc', stranica: 1 }, false);
    }
  }

  // --- Графиката --------------------------------------------------------------

  // Втората линия е само при сравнение: „От началото“ го няма (Р274).
  const bezSravnenie = danni?.comparison === null;
  const linii: LiniyaNaGrafikata<RevenuePoint>[] = [];

  if (danni) {
    linii.push({
      klyuch: 'period',
      ime: `${NADPISI_NA_PERIODITE[adres.period]} (${obhvatVTekst(danni.period.from, danni.period.to)})`,
      obshto: evro(danni.cards[adres.pokazatel].value),
      cvyat: 'var(--grafika-tekusht)',
      tochki: danni.points,
    });

    if (danni.comparison) {
      linii.push({
        klyuch: 'sravnenie',
        ime: `${NADPISI_NA_SRAVNENIYATA[adres.sravnenie]} (${obhvatVTekst(danni.comparison.from, danni.comparison.to)})`,
        obshto: evro(danni.cards[adres.pokazatel].previous),
        cvyat: 'var(--grafika-sravnenie)',
        tochki: danni.comparisonPoints,
      });
    }
  }

  // --- Изтеглянето ------------------------------------------------------------

  const periodTekst = danni ? obhvatVTekst(danni.period.from, danni.period.to) : '';

  // Видовете ред за файла с броя им — от сървъра; прозорецът не смята (Р276).
  const vidoveRed: VidRed[] = (danni?.fileGroups ?? []).map((vid) => ({
    klyuch: vid.group,
    ime: IMENA_NA_VIDOVETE[vid.group],
    broy: vid.rows,
    parvaKolona: zaglavieNaKofata(vid.group),
  }));

  async function svali(format: FormatZaIzteglyane, kolonite: string[], vidRed: VidRed['klyuch'] | null) {
    // Сървърът сглобява файла от същата справка: всички редове за периода по
    // избрания вид ред, с подредбата от страницата.
    predayNaBrauzara(await svaliFayl('/api/reports/revenue/export', {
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
    <div className="anl-gore">
      <div className="anl-filtri">
        <IzborNaPeriod
          izbran={{ period: adres.period, ot: adres.ot, do: adres.do, sravnenie: adres.sravnenie }}
          otSarvara={danni ? { today: danni.today, period: danni.period, comparison: danni.comparison } : null}
          onObnovi={(izbor) => {
            const nov = napishiPrihodite({
              ...adres,
              period: izbor.period as PrihodiAdres['period'],
              ot: izbor.ot,
              do: izbor.do,
              sravnenie: izbor.sravnenie,
              stranica: 1,
            });

            // С непроменен избор пак се чете наново: картите, графиката и
            // таблицата наведнъж.
            if (nov === napishiPrihodite(adres)) {
              void kesh.invalidateQueries({ queryKey: ['analizi', 'prihodi'] });
            } else {
              navigiray(nov);
            }
          }}
        />
      </div>

      {spravka.isError && !danni ? (
        <GreshkaNaSpravka
          tekst={greshkaVTekst(spravka.error, 'Приходите не се заредиха.')}
          onPak={() => void spravka.refetch()}
          onPodrazbirane={
            eOtkazZaIzbora(spravka.error)
              ? () => navigiray(napishiPrihodite({ ...adres, period: 'month', ot: '', do: '', stranica: 1 }))
              : undefined
          }
        />
      ) : (
        <div className={spravka.isFetching && danni ? 'anl-karti-i-grafika anl-prigusheno' : 'anl-karti-i-grafika'}>
          {spravka.isError && (
            <GreshkaNaSpravka
              tekst={greshkaVTekst(spravka.error, 'Приходите не се обновиха.')}
              onPak={() => void spravka.refetch()}
            />
          )}

          <div className="anl-karti anl-karti--sedem">
            {KARTITE.map((karta) => (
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
                  // Картата сменя графиката И подредбата на таблицата, от първа страница.
                  smeni({ pokazatel: karta.pokazatel, podredba: karta.pokazatel, posoka: 'desc', stranica: 1 }, false)}
              />
            ))}
            {/* Празното място до седмата карта, както на образеца. */}
            <div className="anl-karta anl-karta--prazna" aria-hidden="true" />
          </div>

          {danni ? (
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
          ) : (
            <div className="anl-grafika-chaka" aria-busy="true" />
          )}
        </div>
      )}
    </div>
  );

  const filtri = (
    <div className="anl-lenta">
      <span className="anl-lenta__ime">Приходи</span>

      <span className="anl-lenta__razdel" />

      {/* Докато новият период пътува, на екрана са старите данни: прозорец,
          отворен тогава, би казал броя на стария период, а свалил новия. */}
      <ButonIzteglyane
        ref={izteglyaneRef}
        disabled={!danni || spravka.isPlaceholderData}
        onClick={() => setProzorecOtvoren(true)}
      />

      <MenyuTriTochki
        columns={SKRIVAEMI_KOLONI}
        view={izgled}
        onColumnToggle={smeniKolona}
        onPageSizeChange={smeniRedovete}
      />
    </div>
  );

  const totals = danni?.totals;

  return (
    <div className={spravka.isFetching && danni ? 'anl anl-prihodi anl--tablica-chaka' : 'anl anl-prihodi'}>
      <DataTablePage
        title="Приходи"
        statusBar={statusBar}
        filters={filtri}
        columns={koloni}
        rows={redove}
        rowId={klyuchNaRed}
        sortKey={adres.podredba}
        sortAsc={adres.posoka === 'asc'}
        onSort={(klyuch) => {
          const pole = klyuch as PodredbaNaPrihodite;

          // Заглавието сменя само подредбата: първо низходящо, второто цъкане обръща.
          smeni(
            {
              podredba: pole,
              posoka: pole === adres.podredba && adres.posoka === 'desc' ? 'asc' : 'desc',
              stranica: 1,
            },
            false,
          );
        }}
        selectable={false}
        page={stranica}
        pageSize={izgled.pageSize}
        total={podredeni.length}
        onPageChange={(nova) => smeni({ stranica: nova }, false)}
        redoveNaStranica={{ onSmyana: smeniRedovete }}
        emptyTitle={spravka.isError ? 'Таблицата не се зареди' : 'Зареждане…'}
        emptyHint=""
        highlightKey={adres.podredba}
        summaryRow={
          totals ? (
            <span className="anl-sbor">
              <strong>{chislo.format(totals.rows)} {dumaZaKofi(grupa, totals.rows)}</strong>
              {' · '}
              <strong>{broyS(totals.orders, 'поръчка', 'поръчки')}</strong>
              {' · '}
              <strong>{evro(totals.gross)}</strong> брутни
              {' · '}
              <strong>{evro(totals.returns)}</strong> върнати
              {' · '}
              <strong>{evro(totals.coupons)}</strong> отстъпки
              {' · '}
              <strong>{evro(totals.net)}</strong> чисти
              {' · '}
              <strong>{evro(totals.vat)}</strong> ДДС
              {' · '}
              <strong>{evro(totals.shipping)}</strong> доставка
              {' · '}
              <strong>{evro(totals.total)}</strong> общо
            </span>
          ) : undefined
        }
      />

      {prozorecOtvoren && danni && (
        <ProzorecZaIzteglyane
          imeNaSpravkata="Приходи"
          klyuchNaSpravkata="analizi-prihodi"
          potrebitel={user?.id}
          periodTekst={periodTekst}
          broyRedove={danni.points.length}
          koloni={vsichkiKoloni.map((kolona) => ({
            klyuch: kolona.key,
            ime: kolona.header,
            zadalzhitelna: kolona.key === 'date',
          }))}
          vidimi={koloni.map((kolona) => kolona.key)}
          vidoveRed={vidoveRed}
          // „От началото“ е по ден: файлът е за смятане; иначе — както на екрана.
          podrazbiranVidRed={adres.period === 'all' ? 'day' : danni.group}
          onSvali={svali}
          onZatvori={() => {
            setProzorecOtvoren(false);
            izteglyaneRef.current?.focus();
          }}
        />
      )}
    </div>
  );
}
