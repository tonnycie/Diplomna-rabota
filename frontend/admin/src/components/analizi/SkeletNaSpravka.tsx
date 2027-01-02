import { useMemo, useRef, useState } from 'react';
import type { ComponentProps, ReactNode, RefObject } from 'react';
import { useNavigate, useSearchParams } from 'react-router';
import { useQueryClient } from '@tanstack/react-query';

import type { ObshtAdres } from '../../adresNaSpravkite';
import type { ReportRange } from '../../api/analizi';
import { useAuth } from '../../auth/AuthProvider';
import { useIzgled } from '../../hooks/useIzgled';
import type { TableView } from '../../izgledNaTablica';
import { NADPISI_NA_PERIODITE, NADPISI_NA_SRAVNENIYATA, obhvatVTekst } from '../../periodVTekst';
import type { LiniyaNaGrafikata, TochkaNaGrafikata } from '../GrafikaPoVreme';
import { IzborNaPeriod } from '../IzborNaPeriod';
import type { IzbranPeriod } from '../IzborNaPeriod';
import { DataTablePage } from '../templates/DataTablePage';
import type { DataTablePageProps } from '../templates/DataTablePage';
import { ButonIzteglyane } from './ButonIzteglyane';
import { GreshkaNaSpravka, eOtkazZaIzbora, greshkaVTekst } from './GreshkaNaSpravka';
import { MenyuTriTochki } from './MenyuTriTochki';
import { ProzorecZaIzteglyane } from './ProzorecZaIzteglyane';

import '../templates/FormPage.css';
import './Analizi.css';

/**
 * Общият скелет на справките в „Анализи“ (задача „Анализи → четири справки“,
 * Етап 1). Всяка страница описва само своето — показателите, колоните,
 * филтрите и сборния ред; тук е общото: изборът на период с „Обновяване“,
 * картите и графиката с приглушаването и грешките, изходът „Покажи „Този
 * месец““, лентата над таблицата с изтеглянето и трите точки, редовете на
 * страница и прозорецът „Изтегляне“.
 */

/** Какво казва сървърът за периода — „днес“, периодът и сравнението. */
export interface PeriodOtSarvara {
  today: string;
  period: ReportRange;
  /** `null` при „От началото“. */
  comparison: ReportRange | null;
}

/** Адресът на справка: общото плюс подредбата с посоката. */
export type AdresNaSpravka = ObshtAdres & { podredba: string; posoka: 'asc' | 'desc' };

interface NastroykiNaSpravkata<A extends AdresNaSpravka> {
  /** Четенето и писането на адреса — функциите на страницата. */
  procheti: (parametri: URLSearchParams) => A;
  napishi: (adres: A) => string;
  /** Ключът на изгледа и на заявките: `analizi-produkti` → `['analizi', 'produkti']`. */
  klyuch: string;
  podrazbiranIzgled: TableView;
  /** Полето на сървъра за колоната; без такова колоната не се подрежда. */
  podredbaNaKolona: (klyuch: string) => A['podredba'] | undefined;
  /** Подредбата, към която се връща таблицата, когато подредената колона се скрие. */
  podredbaSledSkrivane: (adres: A) => Pick<A, 'podredba'>;
}

/** Каквото куката дава на страницата и на частите на скелета. */
export interface Spravka<A extends AdresNaSpravka> {
  adres: A;
  potrebitel: string | undefined;
  izgled: TableView;
  setIzgled: (nov: TableView) => void;
  /** Нова стъпка в историята или смяна на текущата („Назад“ не иска десет натискания). */
  smeni: (promeni: Partial<A>, novaStapka: boolean) => void;
  /** „Обновяване“: с непроменен избор пак се чете наново, иначе — нов адрес. */
  obnovi: (izbor: IzbranPeriod) => void;
  /** Изходът при отказ за самия избор: „Този месец“. */
  poPodrazbirane: () => void;
  /** Редовете на страница — от трите точки и от долната лента: запомнят се и връщат на първа страница. */
  smeniRedovete: (pageSize: number) => void;
  /** Скрита подредена колона връща подредбата към подразбирането на страницата. */
  smeniKolona: (klyuch: string, vidima: boolean) => void;
  /** Заглавие на колона: първо низходящо, второто цъкане обръща. */
  podrediPo: (klyuch: string) => void;
  prozorec: {
    otvoren: boolean;
    otvori: () => void;
    /** Затваряне — фокусът се връща на „Изтегляне“. */
    zatvori: () => void;
    ref: RefObject<HTMLButtonElement | null>;
  };
}

export function useSpravka<A extends AdresNaSpravka>(nastroyki: NastroykiNaSpravkata<A>): Spravka<A> {
  const { procheti, napishi, klyuch, podrazbiranIzgled, podredbaNaKolona, podredbaSledSkrivane } = nastroyki;
  const { user } = useAuth();
  const [parametri] = useSearchParams();
  const navigiray = useNavigate();
  const kesh = useQueryClient();

  const adres = useMemo(() => procheti(parametri), [procheti, parametri]);
  const [izgled, setIzgled] = useIzgled(klyuch, user?.id, podrazbiranIzgled);
  const [otvoren, setOtvoren] = useState(false);
  const ref = useRef<HTMLButtonElement>(null);

  function smeni(promeni: Partial<A>, novaStapka: boolean) {
    navigiray(napishi({ ...adres, ...promeni }), { replace: !novaStapka });
  }

  return {
    adres,
    potrebitel: user?.id,
    izgled,
    setIzgled,
    smeni,
    obnovi(izbor) {
      const nov = napishi({
        ...adres,
        period: izbor.period as A['period'],
        ot: izbor.ot,
        do: izbor.do,
        sravnenie: izbor.sravnenie,
        stranica: 1,
      });

      // С непроменен избор пак се чете наново: картите, графиката и
      // таблицата наведнъж.
      if (nov === napishi(adres)) {
        void kesh.invalidateQueries({ queryKey: klyuch.split('-') });
      } else {
        navigiray(nov);
      }
    },
    poPodrazbirane() {
      navigiray(napishi({ ...adres, period: 'month', ot: '', do: '', stranica: 1 }));
    },
    smeniRedovete(pageSize) {
      setIzgled({ ...izgled, pageSize });
      smeni({ stranica: 1 } as Partial<A>, false);
    },
    smeniKolona(kolona, vidima) {
      setIzgled({ ...izgled, columns: { ...izgled.columns, [kolona]: vidima } });

      if (!vidima && podredbaNaKolona(kolona) === adres.podredba) {
        smeni({ ...podredbaSledSkrivane(adres), posoka: 'desc', stranica: 1 } as Partial<A>, false);
      }
    },
    podrediPo(kolona) {
      const pole = podredbaNaKolona(kolona);

      if (!pole) {
        return;
      }

      // Подредена от заглавието таблица не сменя графиката.
      smeni(
        {
          podredba: pole,
          posoka: pole === adres.podredba && adres.posoka === 'desc' ? 'asc' : 'desc',
          stranica: 1,
        } as Partial<A>,
        false,
      );
    },
    prozorec: {
      otvoren,
      otvori: () => setOtvoren(true),
      zatvori: () => {
        setOtvoren(false);
        ref.current?.focus();
      },
      ref,
    },
  };
}

/**
 * Линиите „период“ и „сравнение“ на графиката. Втората е само при сравнение:
 * „От началото“ го няма (Р274).
 */
export function liniiNaPerioda<T extends TochkaNaGrafikata>(
  adres: ObshtAdres,
  danni: PeriodOtSarvara & { points: T[]; comparisonPoints: T[] },
  obshto: string,
  obshtoPredi: string,
): LiniyaNaGrafikata<T>[] {
  const linii: LiniyaNaGrafikata<T>[] = [
    {
      klyuch: 'period',
      ime: `${NADPISI_NA_PERIODITE[adres.period]} (${obhvatVTekst(danni.period.from, danni.period.to)})`,
      obshto,
      cvyat: 'var(--grafika-tekusht)',
      tochki: danni.points,
    },
  ];

  if (danni.comparison) {
    linii.push({
      klyuch: 'sravnenie',
      ime: `${NADPISI_NA_SRAVNENIYATA[adres.sravnenie]} (${obhvatVTekst(danni.comparison.from, danni.comparison.to)})`,
      obshto: obshtoPredi,
      cvyat: 'var(--grafika-sravnenie)',
      tochki: danni.comparisonPoints,
    });
  }

  return linii;
}

/** Заявката на картите и графиката — само онова, което горната част гледа. */
interface ZayavkaNaObobshtenieto {
  isError: boolean;
  error: unknown;
  isFetching: boolean;
  refetch: () => unknown;
}

/**
 * Горната част: „Избери дата“ и филтрите до него, картите и графиката.
 * Докато нов избор пътува, старите данни стоят приглушени; грешка без данни
 * е съобщение с изход, грешка при обновяване — съобщение над старите.
 */
export function GornaChastNaSpravka<A extends AdresNaSpravka>({
  spravka,
  otSarvara,
  filtri,
  zayavka,
  greshki,
  klasNaKartite,
  karti,
  podKartite,
  grafika,
}: {
  spravka: Spravka<A>;
  otSarvara: PeriodOtSarvara | undefined;
  /** До „Избери дата“: „Показване“, чипчетата. */
  filtri?: ReactNode;
  zayavka: ZayavkaNaObobshtenieto;
  greshki: { nezaredeni: string; neobnoveni: string };
  /** Модификатор на решетката: `anl-karti--sedem`. Общият клас не се пипа. */
  klasNaKartite?: string;
  karti: ReactNode;
  /**
   * Между картите и графиката: сметката на „Печалба“. Другите страници не го
   * подават и са както досега.
   */
  podKartite?: ReactNode;
  /** Графиката, щом има данни; без тях — празно място със същата височина. */
  grafika: ReactNode | null;
}) {
  const { adres } = spravka;
  const imaDanni = otSarvara !== undefined;

  return (
    <div className="anl-gore">
      <div className="anl-filtri">
        <IzborNaPeriod
          izbran={{ period: adres.period, ot: adres.ot, do: adres.do, sravnenie: adres.sravnenie }}
          otSarvara={otSarvara ? { today: otSarvara.today, period: otSarvara.period, comparison: otSarvara.comparison } : null}
          onObnovi={spravka.obnovi}
        />

        {filtri}
      </div>

      {zayavka.isError && !imaDanni ? (
        <GreshkaNaSpravka
          tekst={greshkaVTekst(zayavka.error, greshki.nezaredeni)}
          onPak={() => void zayavka.refetch()}
          // Отказ за самия избор (бъдещ ден в изпратена връзка, над 10 години):
          // без отговор полето за период няма „днес“ и не се отваря, затова
          // изходът е тук.
          onPodrazbirane={eOtkazZaIzbora(zayavka.error) ? spravka.poPodrazbirane : undefined}
        />
      ) : (
        <div className={zayavka.isFetching && imaDanni ? 'anl-karti-i-grafika anl-prigusheno' : 'anl-karti-i-grafika'}>
          {zayavka.isError && (
            <GreshkaNaSpravka
              tekst={greshkaVTekst(zayavka.error, greshki.neobnoveni)}
              onPak={() => void zayavka.refetch()}
            />
          )}

          <div className={klasNaKartite ? `anl-karti ${klasNaKartite}` : 'anl-karti'}>
            {karti}
          </div>

          {podKartite}

          {grafika ?? <div className="anl-grafika-chaka" aria-busy="true" />}
        </div>
      )}
    </div>
  );
}

/**
 * Лентата над таблицата: името, своето на страницата („Сравнение“,
 * търсачката), „Изтегляне“ и трите точки.
 */
export function LentaNaSpravka<A extends AdresNaSpravka>({
  spravka,
  ime,
  children,
  izteglyaneNeaktivno,
  koloni,
}: {
  spravka: Spravka<A>;
  ime: string;
  children?: ReactNode;
  /**
   * Докато новият избор пътува, на екрана са старите данни: прозорец, отворен
   * тогава, би казал стария брой, а свалил новия.
   */
  izteglyaneNeaktivno: boolean;
  /** Колоните, които се скриват. */
  koloni: readonly { key: string; header: string }[];
}) {
  return (
    <div className="anl-lenta">
      <span className="anl-lenta__ime">{ime}</span>

      {children}

      <ButonIzteglyane
        ref={spravka.prozorec.ref}
        disabled={izteglyaneNeaktivno}
        onClick={spravka.prozorec.otvori}
      />

      <MenyuTriTochki
        columns={koloni}
        view={spravka.izgled}
        onColumnToggle={spravka.smeniKolona}
        onPageSizeChange={spravka.smeniRedovete}
      />
    </div>
  );
}

type SvoetoNaTablicata<T> = Omit<
  DataTablePageProps<T>,
  'sortKey' | 'sortAsc' | 'onSort' | 'pageSize' | 'onPageChange' | 'redoveNaStranica' | 'highlightKey'
> & { page: number };

type SvoetoNaProzoreca = Omit<
  ComponentProps<typeof ProzorecZaIzteglyane>,
  'potrebitel' | 'onZatvori'
>;

/**
 * Таблицата и прозорецът „Изтегляне“. Подредбата, страниците, редовете на
 * страница и оцветената колона са общите; докато таблицата чака, старите
 * редове стоят приглушени.
 */
export function TablicaNaSpravka<T, A extends AdresNaSpravka>({
  spravka,
  klas,
  chaka,
  tablica,
  izteglyane,
  children,
}: {
  spravka: Spravka<A>;
  /** Свой клас на страницата до общия `anl`: `anl-prihodi`. */
  klas?: string;
  /** Нови редове пътуват, а на екрана са старите. */
  chaka: boolean;
  tablica: SvoetoNaTablicata<T>;
  /** Прозорецът — рисува се само отворен и само когато има данни. */
  izteglyane: SvoetoNaProzoreca | null;
  /** Своите прозорци на страницата (попъпите), след изтеглянето. */
  children?: ReactNode;
}) {
  const { adres, izgled } = spravka;
  const osnova = klas ? `anl ${klas}` : 'anl';

  return (
    <div className={chaka ? `${osnova} anl--tablica-chaka` : osnova}>
      <DataTablePage
        {...tablica}
        sortKey={adres.podredba}
        sortAsc={adres.posoka === 'asc'}
        onSort={spravka.podrediPo}
        pageSize={izgled.pageSize}
        onPageChange={(nova) => spravka.smeni({ stranica: nova } as Partial<A>, false)}
        redoveNaStranica={{ onSmyana: spravka.smeniRedovete }}
        highlightKey={adres.podredba}
      />

      {spravka.prozorec.otvoren && izteglyane && (
        <ProzorecZaIzteglyane
          {...izteglyane}
          potrebitel={spravka.potrebitel}
          onZatvori={spravka.prozorec.zatvori}
        />
      )}

      {children}
    </div>
  );
}
