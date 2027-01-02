import { useEffect, useId, useLayoutEffect, useRef, useState } from 'react';

import {
  TAVAN_NA_TOCHKITE,
  deleniyaSMinus,
  myastoNaProzorcheto,
  parvaIvicaSNadpis,
  poziciyaY,
  shirinaNaIvicata,
  shirinaNaNadpisa,
  stalbOtNulata,
  stapkaNaNadpisite,
} from '../grafikaMashtab';
import { tochkaVTekst } from '../periodVTekst';

import './GrafikaPoVreme.css';

export type GrupaNaGrafikata = 'hour' | 'day' | 'week' | 'month';

/** Каквото графиката знае за една точка: обхватът ѝ. Числото дава `stoynost`. */
export interface TochkaNaGrafikata {
  start: string;
  end: string;
  /** 0–23 по българско време; само при групиране по час. */
  hour: number | null;
}

export interface LiniyaNaGrafikata<T extends TochkaNaGrafikata = TochkaNaGrafikata> {
  klyuch: string;
  ime: string;
  /** Общото число до името, вече форматирано от сървъра. */
  obshto: string;
  /** CSS стойност от токените: `var(--grafika-tekusht)`. */
  cvyat: string;
  tochki: T[];
}

interface GrafikaPoVremeProps<T extends TochkaNaGrafikata> {
  /** Името на показателя — заглавието над графиката и в прозорчето. */
  zaglavie: string;
  linii: LiniyaNaGrafikata<T>[];
  /**
   * Числото на точката за показания показател. Графиката не знае кои
   * показатели има: страницата я пита с точка и получава число.
   */
  stoynost: (tochka: T) => number;
  /** Цели числа (бройки, поръчки): деленията по Y са без 2,5 и без десетични. */
  celi: boolean;
  formatirai: (stoynost: number) => string;
  grupa: GrupaNaGrafikata;
  razresheni: GrupaNaGrafikata[];
  onGrupa: (grupa: GrupaNaGrafikata) => void;
  vid: 'linii' | 'stalbove';
  onVid: (vid: 'linii' | 'stalbove') => void;
}

const NADPISI_NA_GRUPITE: Record<GrupaNaGrafikata, string> = {
  hour: 'По час',
  day: 'По ден',
  week: 'По седмица',
  month: 'По месец',
};

const KRATKI = ['ян.', 'февр.', 'март', 'апр.', 'май', 'юни', 'юли', 'авг.', 'септ.', 'окт.', 'ноем.', 'дек.'];

const VISOCHINA = 300;
const GORE = 14;
const DOLU = 44;
const SHIRINA_NA_OSTA = 56;
const SHIRINA_NA_PROZORCHETO = 260;

/** Надписът под ивицата: час, ден от месеца, началото на седмицата или месецът. */
function nadpisX(tochka: TochkaNaGrafikata, grupa: GrupaNaGrafikata): string {
  if (grupa === 'hour') {
    return `${tochka.hour ?? 0}:00`;
  }

  const den = Number(tochka.start.slice(8, 10));
  const mesec = Number(tochka.start.slice(5, 7));

  if (grupa === 'month') {
    return `${KRATKI[mesec - 1]} ${tochka.start.slice(2, 4)}`;
  }

  if (grupa === 'week') {
    return `${den}.${String(mesec).padStart(2, '0')}`;
  }

  return String(den);
}

/**
 * Графиката по време в „Анализи“ (задача „Анализи“, Етап 5) — собствен SVG,
 * без библиотека (Р163). Мащабът и надписите са чисти функции в
 * `grafikaMashtab.ts`; тук е само рисуването.
 *
 * Двата периода се наслагват ПО МЯСТО: първият ден върху първия ден. Оста е с
 * дължината на по-дългия ред, за да не се губи нищо. Нищо не се събира тук:
 * стойностите и общите числа идват от сървъра.
 */
export function GrafikaPoVreme<T extends TochkaNaGrafikata>({
  zaglavie,
  linii,
  stoynost,
  celi,
  formatirai,
  grupa,
  razresheni,
  onGrupa,
  vid,
  onVid,
}: GrafikaPoVremeProps<T>) {
  const id = useId();
  const ramkaRef = useRef<HTMLDivElement>(null);
  const [shirinaNaRamkata, setShirinaNaRamkata] = useState(800);
  const [skrolnato, setSkrolnato] = useState(0);
  const [skriti, setSkriti] = useState<string[]>([]);
  const [aktiven, setAktiven] = useState<number | null>(null);
  const [fokusirana, setFokusirana] = useState(false);

  // Ширината се мери: графиката се разпъва в рамката си, а не се побере ли,
  // се превърта вътре в нея. Страницата никога не се превърта настрани.
  useLayoutEffect(() => {
    const ramka = ramkaRef.current;

    if (!ramka) {
      return undefined;
    }

    const nablyudatel = new ResizeObserver(([zapis]) => {
      if (zapis) {
        setShirinaNaRamkata(Math.max(200, zapis.contentRect.width));
      }
    });

    nablyudatel.observe(ramka);

    return () => nablyudatel.disconnect();
  }, []);

  // Махнатата линия, която вече я няма (нов избор на продукти), не се помни.
  const klyuchove = linii.map((liniya) => liniya.klyuch).join('|');

  useEffect(() => {
    setSkriti((predi) => predi.filter((klyuch) => klyuchove.split('|').includes(klyuch)));
  }, [klyuchove]);

  const vidimi = linii.filter((liniya) => !skriti.includes(liniya.klyuch));
  const broyIvici = Math.max(0, ...linii.map((liniya) => liniya.tochki.length));
  // Рамката вече е без оста Y: тя стои отделно вляво.
  const shirinaNaPlota = shirinaNaRamkata;
  const ivica = shirinaNaIvicata(broyIvici, shirinaNaPlota);
  const shirina = Math.max(shirinaNaPlota, ivica * broyIvici);
  const visochinaNaPlota = VISOCHINA - GORE - DOLU;

  const chislata = vidimi.flatMap((liniya) => liniya.tochki.map((tochka) => stoynost(tochka)));
  const maksimum = Math.max(0, ...chislata);
  // Под нулата слиза само печалбата (загуба): тогава оста има и минус, а
  // нулата остава видимо деление. Без минус деленията са както досега.
  const minimum = Math.min(0, ...chislata);
  const osY = deleniyaSMinus(minimum, maksimum, celi);

  const y = (chislo: number) => poziciyaY(chislo, osY, GORE, visochinaNaPlota);
  const x = (index: number) => index * ivica + ivica / 2;
  const yNaNulata = y(0);

  const sTochki = broyIvici <= TAVAN_NA_TOCHKITE;
  const shirinaNaNadpis = shirinaNaNadpisa(grupa);
  const stapka = stapkaNaNadpisite(broyIvici, ivica, shirinaNaNadpis);

  // По месец надписът е широк: при тесни ивици (много месеци) първият и
  // последният биха излезли от рамката, затова се пишат само целите. При ден,
  // седмица и час надписите са както досега.
  const parviNadpis = grupa === 'month' ? parvaIvicaSNadpis(ivica, shirinaNaNadpis) : 0;
  const imaNadpis = (index: number) =>
    index >= parviNadpis
    && (index - parviNadpis) % stapka === 0
    && (grupa !== 'month' || index * ivica + ivica / 2 + shirinaNaNadpis / 2 <= shirina);
  const osnovna = linii[0]?.tochki ?? [];

  function premesti(posoka: number) {
    if (broyIvici === 0) {
      return;
    }

    const nov = aktiven === null
      ? (posoka > 0 ? 0 : broyIvici - 1)
      : Math.min(broyIvici - 1, Math.max(0, aktiven + posoka));

    setAktiven(nov);

    // Денят се вижда: при превъртяна графика рамката го следва.
    const ramka = ramkaRef.current;

    if (ramka) {
      const centar = x(nov);

      if (centar < ramka.scrollLeft || centar > ramka.scrollLeft + ramka.clientWidth) {
        ramka.scrollLeft = Math.max(0, centar - ramka.clientWidth / 2);
      }
    }
  }

  function smeniOtmetka(klyuch: string) {
    setSkriti((predi) => {
      if (predi.includes(klyuch)) {
        return predi.filter((drug) => drug !== klyuch);
      }

      // Последната видима линия не може да се махне: празна графика не казва нищо.
      return vidimi.length <= 1 ? predi : [...predi, klyuch];
    });
  }

  // Прозорчето: заглавието е показателят, после всеки период на свой ред.
  const redoveVProzorcheto = aktiven === null
    ? []
    : vidimi
      .map((liniya) => ({ liniya, tochka: liniya.tochki[aktiven] }))
      .filter((red): red is { liniya: LiniyaNaGrafikata<T>; tochka: T } => red.tochka !== undefined);

  const zaChetecha = redoveVProzorcheto
    .map(({ liniya, tochka }) =>
      `${liniya.ime}: ${tochkaVTekst(tochka.start, tochka.end, tochka.hour)}, ${formatirai(stoynost(tochka))}`)
    .join('; ');

  const prozorchetoX = aktiven === null
    ? 0
    : myastoNaProzorcheto(
      SHIRINA_NA_OSTA + x(aktiven) - skrolnato,
      ivica / 2,
      SHIRINA_NA_PROZORCHETO,
      SHIRINA_NA_OSTA,
      SHIRINA_NA_OSTA + shirinaNaRamkata,
    );

  const broyStalbove = Math.max(1, vidimi.length);
  const shirinaNaGrupata = Math.min(ivica * 0.72, 18 * broyStalbove + 2 * (broyStalbove - 1));
  const shirinaNaStalba = Math.max(1, (shirinaNaGrupata - 2 * (broyStalbove - 1)) / broyStalbove);

  return (
    <section className="grafika" aria-labelledby={`${id}-zaglavie`}>
      <div className="grafika__gore">
        <h2 className="grafika__zaglavie" id={`${id}-zaglavie`}>{zaglavie}</h2>

        <ul className="grafika__legenda">
          {linii.map((liniya) => {
            const vidima = !skriti.includes(liniya.klyuch);

            return (
              <li key={liniya.klyuch}>
                <label className="grafika__otmetka">
                  <input
                    type="checkbox"
                    checked={vidima}
                    aria-disabled={(vidima && vidimi.length <= 1) || undefined}
                    onChange={() => smeniOtmetka(liniya.klyuch)}
                  />
                  <span
                    className="grafika__znak"
                    style={{ background: liniya.cvyat }}
                    aria-hidden="true"
                  />
                  <span className="grafika__ime">{liniya.ime}</span>
                  <strong className="grafika__obshto">{liniya.obshto}</strong>
                </label>
              </li>
            );
          })}
        </ul>

        <div className="grafika__kontroli">
          <label className="grafika__grupa">
            <span className="vizualno-skrito">Групиране</span>
            <select
              value={grupa}
              onChange={(sabitie) => onGrupa(sabitie.target.value as GrupaNaGrafikata)}
            >
              {razresheni.map((kod) => (
                <option key={kod} value={kod}>
                  {NADPISI_NA_GRUPITE[kod]}
                </option>
              ))}
            </select>
          </label>

          <div className="grafika__vid" role="group" aria-label="Вид на графиката">
            <button
              type="button"
              className="grafika__vid-but"
              aria-pressed={vid === 'linii'}
              aria-label="Линии"
              title="Линии"
              onClick={() => onVid('linii')}
            >
              <svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="none"
                stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round">
                <path d="M3 17l5-6 4 4 8-9" />
                <path d="M3 21h18" />
              </svg>
            </button>
            <button
              type="button"
              className="grafika__vid-but"
              aria-pressed={vid === 'stalbove'}
              aria-label="Стълбове"
              title="Стълбове"
              onClick={() => onVid('stalbove')}
            >
              <svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="currentColor">
                <rect x="4" y="11" width="3.5" height="9" />
                <rect x="10.25" y="5" width="3.5" height="15" />
                <rect x="16.5" y="8" width="3.5" height="12" />
              </svg>
            </button>
          </div>
        </div>
      </div>

      <div className="grafika__tyalo">
        {/* Оста Y не се превърта: деленията стоят, докато дните минават под тях. */}
        <svg className="grafika__os" width={SHIRINA_NA_OSTA} height={VISOCHINA} aria-hidden="true">
          {osY.map((delenie) => (
            <text
              key={delenie}
              x={SHIRINA_NA_OSTA - 10}
              y={y(delenie) + 4}
              textAnchor="end"
              className="grafika__nadpis"
            >
              {celi
                ? delenie
                : new Intl.NumberFormat('bg-BG', { maximumFractionDigits: 2 }).format(delenie)}
            </text>
          ))}
        </svg>

        <div
          ref={ramkaRef}
          className={fokusirana ? 'grafika__ramka grafika__ramka--fokus' : 'grafika__ramka'}
          tabIndex={0}
          role="group"
          aria-label={`Графика „${zaglavie}“. Стрелките наляво и надясно местят деня.`}
          aria-describedby={`${id}-chetec`}
          onScroll={(sabitie) => setSkrolnato(sabitie.currentTarget.scrollLeft)}
          onFocus={() => setFokusirana(true)}
          onBlur={() => {
            setFokusirana(false);
            setAktiven(null);
          }}
          onKeyDown={(sabitie) => {
            if (sabitie.key === 'ArrowRight' || sabitie.key === 'ArrowLeft') {
              sabitie.preventDefault();
              premesti(sabitie.key === 'ArrowRight' ? 1 : -1);
            } else if (sabitie.key === 'Home' || sabitie.key === 'End') {
              sabitie.preventDefault();
              setAktiven(sabitie.key === 'Home' ? 0 : broyIvici - 1);
            } else if (sabitie.key === 'Escape') {
              setAktiven(null);
            }
          }}
          onPointerLeave={() => {
            if (!fokusirana) {
              setAktiven(null);
            }
          }}
        >
          <svg
            className="grafika__plot"
            width={shirina}
            height={VISOCHINA}
            aria-hidden="true"
          >
            {/* Мрежата: хоризонтална и бледа. */}
            {osY.map((delenie) => (
              <line
                key={delenie}
                x1={0}
                x2={shirina}
                y1={y(delenie)}
                y2={y(delenie)}
                className={delenie === 0 ? 'grafika__nula' : 'grafika__mrezha'}
              />
            ))}

            {/* Надписите по оста X: колкото се побират без застъпване. */}
            {osnovna.map((tochka, index) =>
              imaNadpis(index) ? (
                <text
                  key={`x-${tochka.start}-${tochka.hour ?? ''}`}
                  x={x(index)}
                  y={VISOCHINA - DOLU + 18}
                  textAnchor="middle"
                  className="grafika__nadpis"
                >
                  {nadpisX(tochka, grupa)}
                </text>
              ) : null)}

            {grupa === 'day' && osnovna[0] && (
              <text x={x(0)} y={VISOCHINA - 8} textAnchor="start" className="grafika__nadpis grafika__nadpis--mesec">
                {KRATKI[Number(osnovna[0].start.slice(5, 7)) - 1]} {osnovna[0].start.slice(0, 4)}
              </text>
            )}

            {aktiven !== null && (
              <line
                x1={x(aktiven)}
                x2={x(aktiven)}
                y1={GORE}
                y2={GORE + visochinaNaPlota}
                className="grafika__vodach"
              />
            )}

            {vid === 'stalbove'
              ? vidimi.map((liniya, poreden) =>
                liniya.tochki.map((tochka, index) => {
                  const levo = x(index) - shirinaNaGrupata / 2 + poreden * (shirinaNaStalba + 2);
                  // Стълбът тръгва от нулевата линия: нагоре при плюс, надолу при минус.
                  const stalb = stalbOtNulata(y(stoynost(tochka)), yNaNulata);

                  return (
                    <rect
                      key={`${liniya.klyuch}-${index}`}
                      x={levo}
                      y={stalb.y}
                      width={shirinaNaStalba}
                      height={stalb.visochina}
                      style={{ fill: liniya.cvyat }}
                      className={aktiven === index ? 'grafika__stalb grafika__stalb--aktiven' : 'grafika__stalb'}
                    />
                  );
                }))
              : vidimi.map((liniya) => (
                <g key={liniya.klyuch}>
                  <path
                    d={liniya.tochki
                      .map((tochka, index) => `${index === 0 ? 'M' : 'L'}${x(index)},${y(stoynost(tochka))}`)
                      .join(' ')}
                    className="grafika__liniya"
                    style={{ stroke: liniya.cvyat }}
                  />
                  {liniya.tochki.map((tochka, index) =>
                    sTochki || aktiven === index ? (
                      <circle
                        key={index}
                        cx={x(index)}
                        cy={y(stoynost(tochka))}
                        r={aktiven === index ? 6 : 4}
                        className="grafika__tochka"
                        style={{ fill: liniya.cvyat }}
                      />
                    ) : null)}
                </g>
              ))}

            {/* Реагира цялата ивица на деня, не само точката. */}
            {Array.from({ length: broyIvici }, (_nishto, index) => (
              <rect
                key={`ivica-${index}`}
                x={index * ivica}
                y={0}
                width={ivica}
                height={VISOCHINA}
                className="grafika__ivica"
                onPointerEnter={() => setAktiven(index)}
                onPointerDown={() => setAktiven(index)}
              />
            ))}
          </svg>
        </div>

        {aktiven !== null && redoveVProzorcheto.length > 0 && (
          <div
            className="grafika__prozorche"
            style={{ left: prozorchetoX, width: SHIRINA_NA_PROZORCHETO }}
            aria-hidden="true"
          >
            <p className="grafika__prozorche-zaglavie">{zaglavie}</p>
            {redoveVProzorcheto.map(({ liniya, tochka }) => (
              <div className="grafika__prozorche-red" key={liniya.klyuch}>
                <span className="grafika__znak" style={{ background: liniya.cvyat }} />
                <span className="grafika__prozorche-data">
                  {tochkaVTekst(tochka.start, tochka.end, tochka.hour)}
                </span>
                <strong>{formatirai(stoynost(tochka))}</strong>
              </div>
            ))}
          </div>
        )}
      </div>

      {/* Казва стойностите на екранния четец при всяка стрелка. */}
      <p id={`${id}-chetec`} className="vizualno-skrito" aria-live="polite">
        {fokusirana ? zaChetecha : ''}
      </p>
    </section>
  );
}
