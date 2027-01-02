import { useState } from 'react';
import type { ReactNode } from 'react';
import { useMutation } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import { ProduktSekciya } from '../pages/ProduktSekciya';
import { Ikona } from './Ikona';
import { Vapros } from './Vapros';
import { NEPALNA_DATA } from './VhodSData';

/*
 * Общото на дясната лента на продукта и на публикацията в блога (задача „Блог“,
 * 4.2): секцията „Публикуване“ със статуса, датата и часовника на сървъра (Р202),
 * и изборът с отметки от термините. Извадено от `ProduktRedaktiraneLenta`, без да
 * се сменя разметката: страницата на продукта остава до пиксел същата.
 */

const IKONA_STATUS = 'M12 14.5V21M8 3.5h8l-1 5.5 3 3.5v2H6v-2L9 9z';
const IKONA_DATA =
  'M7 3v3M17 3v3M4 9.5h16M5.5 5h13A1.5 1.5 0 0 1 20 6.5v12a1.5 1.5 0 0 1-1.5 1.5h-13'
  + 'A1.5 1.5 0 0 1 4 18.5v-12A1.5 1.5 0 0 1 5.5 5z';

const MINALA_DATA = 'Не може да се избере такава дата.';

/** Месеците за менюто, като на образеца: „10-окт.“. */
const MESETSI = [
  'яну', 'фев', 'мар', 'апр', 'май', 'юни', 'юли', 'авг', 'сеп', 'окт', 'ное', 'дек',
].map((ime, nomer) => ({ nomer: nomer + 1, etiket: `${nomer + 1}-${ime}.` }));

function denIChas(moment: string): string {
  const data = new Date(moment);
  const dve = (chislo: number) => String(chislo).padStart(2, '0');

  return `${dve(data.getDate())}.${dve(data.getMonth() + 1)}.${data.getFullYear()}`
    + ` в ${dve(data.getHours())}:${dve(data.getMinutes())}`;
}

/** Петте полета на датата, попълнени от момент. */
interface PoletaNaData {
  den: string;
  mesec: number;
  godina: string;
  chas: string;
  minuti: string;
}

function kamPoleta(moment: Date): PoletaNaData {
  return {
    den: String(moment.getDate()),
    mesec: moment.getMonth() + 1,
    godina: String(moment.getFullYear()),
    chas: String(moment.getHours()).padStart(2, '0'),
    minuti: String(moment.getMinutes()).padStart(2, '0'),
  };
}

/** Цяло число от полето, или NaN при празно и нечетимо. */
function kamChislo(pole: string): number {
  const tekst = pole.trim();

  return /^\d+$/.test(tekst) ? Number(tekst) : NaN;
}

/** Сглобеният момент, или null при непълна или несглобима дата. */
function otPoleta({ den, mesec, godina, chas, minuti }: PoletaNaData): Date | null {
  const d = kamChislo(den);
  const g = kamChislo(godina);
  const ch = kamChislo(chas);
  const m = kamChislo(minuti);

  if ([d, g, ch, m].some(Number.isNaN)) {
    return null;
  }

  const data = new Date(g, mesec - 1, d, ch, m);

  // „31 февруари“ се прелива в март: сглобеното трябва да върне същите числа.
  return data.getFullYear() === g
    && data.getMonth() === mesec - 1
    && data.getDate() === d
    && data.getHours() === ch
    && data.getMinutes() === m
    ? data
    : null;
}

/** Каквото секцията чете от записа: продукт или публикация. */
export interface ZapisZaPublikuvane {
  status: string;
  publishedAt: string | null;
  scheduledFor: string | null;
}

interface PublikuvaneProps {
  /** При нов запис (`null`) статусът и датата са `inert`. */
  zapis: ZapisZaPublikuvane | null;
  imenaNaStatusite: Record<string, string>;
  /** Целите на менюто; текущото „друго“ състояние се добавя отпред. */
  celi: { kod: string; etiket: string }[];
  /** С колко часовникът на сървъра е пред този на машината, в ms (Р202). */
  clockOffset: number;
  canWrite: boolean;
  update: ReactNode;
  notes: ReactNode;
  /** Смяната от менюто и от датата. Отказът се хвърля. */
  smeni: (status: string, scheduledFor?: string) => Promise<unknown>;
  /** Отказът на смяната: текстът и, ако има, липсите като списък. */
  opishiOtkaz: (greshka: unknown) => { otkaz: string; lipsi: string[] };
  /** Текстът за 404 при преместването в кошчето. */
  nyamaGo: string;
  /** Редът „SEO“ — само при продукта. */
  seo?: boolean;
  /** „Копиране като нова чернова“ — само при продукта. */
  kopie?: ReactNode;
  koshche: { zaglavie: string; tekst: string; premesti: () => Promise<unknown> };
  /** Адресът в магазина, или `null` с подсказка защо „Преглед“ е неактивен. */
  pregled: { adres: string | null; podskazka: string };
}

/** „Публикуване“ (Р224, Р225): статусът като в WooCommerce, насрочването с часовника на сървъра. */
export function PublikuvaneSekciya({
  zapis,
  imenaNaStatusite,
  celi,
  clockOffset,
  canWrite,
  update,
  notes,
  smeni,
  opishiOtkaz,
  nyamaGo,
  seo = false,
  kopie,
  koshche,
  pregled,
}: PublikuvaneProps) {
  const [otvoreno, setOtvoreno] = useState<'status' | 'data' | null>(null);
  const [izbranStatus, setIzbranStatus] = useState<string>('Draft');
  const [poleta, setPoleta] = useState<PoletaNaData>(() => kamPoleta(new Date()));
  const [otkaz, setOtkaz] = useState<string | null>(null);
  const [lipsi, setLipsi] = useState<string[]>([]);
  const [pitaZaKoshche, setPitaZaKoshche] = useState(false);

  /** Часът на сървъра сега (Р202): миналото се мери по него, не по машината. */
  const sarvarnoSega = () => new Date(Date.now() + clockOffset);

  const smyana = useMutation({
    mutationFn: ({ status, scheduledFor }: { status: string; scheduledFor?: string }) =>
      smeni(status, scheduledFor),
    networkMode: 'always',
    onSuccess: () => {
      setOtvoreno(null);
      setOtkaz(null);
      setLipsi([]);
    },
    onError: (greshka: unknown) => {
      const opisan = opishiOtkaz(greshka);

      setOtkaz(opisan.otkaz);
      setLipsi(opisan.lipsi);
    },
  });

  const mestene = useMutation({
    mutationFn: () => koshche.premesti(),
    onSuccess: () => setPitaZaKoshche(false),
    onError: (greshka: unknown) => {
      setPitaZaKoshche(false);
      setOtkaz(opishiGreshka(greshka, nyamaGo));
      setLipsi([]);
    },
  });

  const status = zapis?.status ?? 'Draft';

  // Менюто предлага целите + текущото състояние, когато е друго (И3): иначе
  // редът би лъгал, че записът е в една от тях.
  const optsii = celi.some((cel) => cel.kod === status)
    ? celi
    : [{ kod: status, etiket: imenaNaStatusite[status] ?? status }, ...celi];

  function otvoriStatusa() {
    setIzbranStatus(status);
    setOtkaz(null);
    setLipsi([]);
    setOtvoreno('status');
  }

  function zapishiStatusa() {
    // Повторният идентичен избор не праща нищо: няма какво да се промени.
    if (izbranStatus === status) {
      setOtvoreno(null);

      return;
    }

    smyana.mutate({ status: izbranStatus });
  }

  function otvoriData() {
    setPoleta(kamPoleta(zapis?.scheduledFor ? new Date(zapis.scheduledFor) : sarvarnoSega()));
    setOtkaz(null);
    setLipsi([]);
    setOtvoreno('data');
  }

  function zapishiData() {
    const moment = otPoleta(poleta);

    if (!moment) {
      setOtkaz(NEPALNA_DATA);
      setLipsi([]);

      return;
    }

    // Минала или сегашна дата: съобщението и полетата се връщат на сегашната, по
    // часовника на СЪРВЪРА (И4). Той проверява винаги — това тук е само
    // удобството да не пътува обречена заявка.
    if (moment.getTime() <= sarvarnoSega().getTime()) {
      setOtkaz(MINALA_DATA);
      setLipsi([]);
      setPoleta(kamPoleta(sarvarnoSega()));

      return;
    }

    smyana.mutate({ status: 'Scheduled', scheduledFor: moment.toISOString() });
  }

  const redNaData = zapis?.status === 'Scheduled' && zapis.scheduledFor
    ? { nadpis: 'Насрочено за', moment: zapis.scheduledFor, redaktirane: true }
    : zapis?.status === 'Published' && zapis.publishedAt
      // Датата на първото публикуване носи смисъл за търсачките и не се
      // пренаписва: редът е само за четене.
      ? { nadpis: 'Публикувано на', moment: zapis.publishedAt, redaktirane: false }
      : zapis?.publishedAt
        ? { nadpis: 'Публикувано на', moment: zapis.publishedAt, redaktirane: true }
        : { nadpis: 'Публикувано на', moment: null, redaktirane: true };

  return (
    <ProduktSekciya title="Публикуване" active>
      <div className="prod-strana__telo" inert={!zapis}>
        <div className="prod-strana__s-ikona">
          <Ikona path={IKONA_STATUS} />
          <div className="prod-strana__red-sas-stoynost">
            <p className="prod-strana__red-nadpis">
              Статус: <strong>{imenaNaStatusite[status] ?? status}</strong>{' '}
              {canWrite && otvoreno !== 'status' && (
                <button
                  type="button"
                  className="prod-strana__vrazka"
                  onClick={otvoriStatusa}
                >
                  Редактиране
                </button>
              )}
            </p>

            {otvoreno === 'status' && (
              <div className="prod-strana__redakciya">
                <select
                  className="forma__vhod prod-strana__status-izbor"
                  aria-label="Нов статус"
                  value={izbranStatus}
                  onChange={(event) => setIzbranStatus(event.target.value)}
                >
                  {optsii.map(({ kod, etiket }) => (
                    <option key={kod} value={kod}>
                      {etiket}
                    </option>
                  ))}
                </select>

                <div className="prod-strana__redakciya-butoni">
                  <button
                    type="button"
                    className="forma__but"
                    disabled={smyana.isPending}
                    onClick={zapishiStatusa}
                  >
                    Добре
                  </button>
                  <button
                    type="button"
                    className="prod-strana__vrazka"
                    onClick={() => {
                      setOtvoreno(null);
                      setOtkaz(null);
                      setLipsi([]);
                    }}
                  >
                    Отказ
                  </button>
                </div>
              </div>
            )}
          </div>
        </div>

        <div className="prod-strana__s-ikona">
          <Ikona path={IKONA_DATA} />
          <div className="prod-strana__red-sas-stoynost">
            <p className="prod-strana__red-nadpis">
              {redNaData.nadpis}:{' '}
              <strong>{redNaData.moment ? denIChas(redNaData.moment) : '—'}</strong>{' '}
              {canWrite && redNaData.redaktirane && otvoreno !== 'data' && (
                <button type="button" className="prod-strana__vrazka" onClick={otvoriData}>
                  Редактиране
                </button>
              )}
            </p>

            {otvoreno === 'data' && (
              <div className="prod-strana__redakciya">
                <div className="prod-strana__data-poleta">
                  <label>
                    <span className="sr">Ден</span>
                    <input
                      className="forma__vhod prod-strana__pole-den"
                      inputMode="numeric"
                      maxLength={2}
                      value={poleta.den}
                      onChange={(event) => setPoleta({ ...poleta, den: event.target.value })}
                    />
                  </label>
                  <label>
                    <span className="sr">Месец</span>
                    <select
                      className="forma__vhod prod-strana__pole-mesec"
                      value={poleta.mesec}
                      onChange={(event) =>
                        setPoleta({ ...poleta, mesec: Number(event.target.value) })}
                    >
                      {MESETSI.map(({ nomer, etiket }) => (
                        <option key={nomer} value={nomer}>
                          {etiket}
                        </option>
                      ))}
                    </select>
                  </label>
                  <label>
                    <span className="sr">Година</span>
                    <input
                      className="forma__vhod prod-strana__pole-godina"
                      inputMode="numeric"
                      maxLength={4}
                      value={poleta.godina}
                      onChange={(event) => setPoleta({ ...poleta, godina: event.target.value })}
                    />
                  </label>
                  <span aria-hidden="true">в</span>
                  <label>
                    <span className="sr">Час</span>
                    <input
                      className="forma__vhod prod-strana__pole-chas"
                      inputMode="numeric"
                      maxLength={2}
                      value={poleta.chas}
                      onChange={(event) => setPoleta({ ...poleta, chas: event.target.value })}
                    />
                  </label>
                  <span aria-hidden="true">:</span>
                  <label>
                    <span className="sr">Минути</span>
                    <input
                      className="forma__vhod prod-strana__pole-chas"
                      inputMode="numeric"
                      maxLength={2}
                      value={poleta.minuti}
                      onChange={(event) => setPoleta({ ...poleta, minuti: event.target.value })}
                    />
                  </label>
                </div>

                <div className="prod-strana__redakciya-butoni">
                  <button
                    type="button"
                    className="forma__but"
                    disabled={smyana.isPending}
                    onClick={zapishiData}
                  >
                    Добре
                  </button>
                  <button
                    type="button"
                    className="prod-strana__vrazka"
                    onClick={() => {
                      setOtvoreno(null);
                      setOtkaz(null);
                      setLipsi([]);
                    }}
                  >
                    Отказ
                  </button>
                </div>
              </div>
            )}
          </div>
        </div>

        {otkaz && (
          <div role="alert">
            <p className="forma__greshka">{otkaz}</p>

            {lipsi.length > 0 && (
              <ul className="prod-strana__lipsi">
                {lipsi.map((lipsa) => (
                  <li key={lipsa}>{lipsa}</li>
                ))}
              </ul>
            )}
          </div>
        )}
      </div>

      {seo && (
        <p className="prod-strana__seo" inert>
          <Ikona path="M4 20v-7M9.5 20V9M15 20v-6M20.5 20V5" />
          SEO: — / 100
        </p>
      )}

      {/* `inert` не е на целия блок: при нов запис бутонът е „Публикуване“ и
          трябва да работи (И9); кошчето няма какво да мести и остава спряно само то. */}
      <div className="prod-strana__deystviya">
        {kopie}

        {canWrite && (
          <button
            type="button"
            className="prod-strana__vrazka prod-strana__vrazka--opasno"
            inert={!zapis}
            onClick={() => setPitaZaKoshche(true)}
          >
            Преместване в кошчето
          </button>
        )}

        <div className="prod-strana__butoni">
          {pregled.adres ? (
            <a
              className="forma__but"
              href={pregled.adres}
              target="_blank"
              rel="noreferrer"
            >
              Преглед
            </a>
          ) : (
            <button
              type="button"
              className="forma__but"
              aria-disabled="true"
              title={pregled.podskazka}
            >
              Преглед
            </button>
          )}
          {update}
        </div>

        {notes}
      </div>

      {pitaZaKoshche && zapis && (
        <Vapros
          title={koshche.zaglavie}
          text={koshche.tekst}
          confirmLabel="Премести"
          busy={mestene.isPending}
          onConfirm={() => mestene.mutate()}
          onClose={() => setPitaZaKoshche(false)}
        />
      )}
    </ProduktSekciya>
  );
}

// --- Изборът с отметки (Р229, Р230) -------------------------------------------

/** Отстъпът на едно ниво, в пиксели. */
const OTSTAP_NA_NIVO = 18;

/** Ред от списъка с отметки: термин, с отстъпа и значката си. */
export interface RedVSpisaka {
  id: string;
  ime: string;
  /** Нивото в дървото; най-горното е 0. Плоските списъци са с 0. */
  otstap: number;
  /** Скрит/изключен термин: значката „скрита“. Записът може вече да го носи. */
  skrit: boolean;
}

interface IzborOtSpisakProps {
  /** Заглавието на списъка — някогашният таб. Етикетите нямат такова. */
  zaglavie?: string;

  /** `undefined`, докато списъкът пътува: тогава секцията не твърди „няма“ (Д14). */
  redove: RedVSpisaka[] | undefined;
  neuspeh: boolean;
  neZaredeni: string;
  prazno: string;

  izbrani: string[];

  /** Основната (И4); без нея кръгче няма — етикетите и блогът. */
  osnovna?: string;

  /** „Избери поне една…“ от клиентската проверка, под списъка. */
  greshka?: string;

  /** Името на полето с грешката: по него `pokazhi` намира секцията. */
  pole?: string;

  canWrite: boolean;
  onCakni: (id: string, redove: RedVSpisaka[]) => void;
  onOsnovna?: (id: string) => void;
}

/**
 * Общото за секциите с термини: списък с отметки по истинските данни (И1). Нищо
 * не се записва при цъкане — наборът тръгва с единия бутон (И8).
 */
export function IzborOtSpisak({
  zaglavie,
  redove,
  neuspeh,
  neZaredeni,
  prazno,
  izbrani,
  osnovna,
  greshka,
  pole,
  canWrite,
  onCakni,
  onOsnovna,
}: IzborOtSpisakProps) {
  return (
    <div className="prod-strana__telo" data-greshka={greshka ? pole : undefined}>
      {zaglavie && (
        // Заглавие, не бутон: един самотен „таб“ не е таб (И5), а махнатият
        // „Най-използвани“ не бива да остави мъртъв бутон за Tab.
        <div className="prod-strana__tabove">
          <span className="prod-strana__tab prod-strana__tab--akt prod-strana__tab--nadpis">
            {zaglavie}
          </span>
        </div>
      )}

      {neuspeh ? (
        <p className="forma__greshka" role="alert">
          {neZaredeni}
        </p>
      ) : redove === undefined ? (
        <p className="prod-strana__podskazka">Зарежда…</p>
      ) : redove.length === 0 ? (
        <p className="prod-strana__podskazka">{prazno}</p>
      ) : (
        <ul className="prod-strana__spisak">
          {redove.map((red) => (
            <li
              key={red.id}
              className="prod-strana__red"
              style={{ paddingLeft: red.otstap * OTSTAP_NA_NIVO }}
            >
              <label className="prod-strana__otmetka">
                <input
                  type="checkbox"
                  checked={izbrani.includes(red.id)}
                  disabled={!canWrite}
                  onChange={() => onCakni(red.id, redove)}
                />
                <span>
                  {red.ime}
                  {red.skrit && (
                    <>
                      {' '}
                      <span className="prod-strana__znachka">скрита</span>
                    </>
                  )}
                </span>
              </label>

              {osnovna !== undefined
                && izbrani.includes(red.id)
                && (osnovna === red.id ? (
                  // Състояние, не действие: основната не се „сваля“ оттук (И4).
                  <span
                    className="prod-strana__osnovna prod-strana__osnovna--da"
                    role="img"
                    aria-label="Основна"
                    title="Основна"
                  />
                ) : (
                  <button
                    type="button"
                    className="prod-strana__osnovna"
                    aria-label={`Направи „${red.ime}“ основна`}
                    title={`Направи „${red.ime}“ основна`}
                    disabled={!canWrite}
                    onClick={() => onOsnovna?.(red.id)}
                  />
                ))}
            </li>
          ))}
        </ul>
      )}

      {greshka && (
        <p className="forma__greshka" role="alert">
          {greshka}
        </p>
      )}
    </div>
  );
}
