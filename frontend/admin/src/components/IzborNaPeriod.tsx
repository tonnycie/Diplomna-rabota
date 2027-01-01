import { useEffect, useId, useRef, useState } from 'react';
import type { KeyboardEvent } from 'react';

import { mesecNaDen, podrediKraishtata } from '../kalendarDni';
import type { Mesec } from '../kalendarDni';
import {
  NADPISI_NA_PERIODITE,
  NADPISI_NA_SRAVNENIYATA,
  PODREDBA_NA_PERIODITE,
  denOtPole,
  denZaPole,
  greshkaVPerioda,
  obhvatVTekst,
} from '../periodVTekst';
import { MesechnaReshetka } from './MesechnaReshetka';

import './templates/FormPage.css';
import './IzborNaPeriod.css';

/**
 * Колко години назад започва решетката на „Персонален“: таванът е 10 години
 * (`MAKS_DNI`), а период от 10 години трябва да се избира и с мишката, и
 * написана по-ранна дата да показва вярната година в менюто.
 */
const GODINI_NAZAD = 10;

/** Текстът до бутоните за сравнение, когато е избрано „От началото“ (Р274). */
const BEZ_SRAVNENIE = 'Преди първата поръчка няма с какво да се сравни.';

export interface IzbranPeriod {
  period: string;
  /** `YYYY-MM-DD`; само при `custom`. */
  ot: string;
  do: string;
  sravnenie: 'year' | 'period';
}

interface IzborNaPeriodProps {
  izbran: IzbranPeriod;

  /** Датите идват от сървъра; докато ги няма, полето чака. Без сравнение („От началото“) `comparison` е `null`. */
  otSarvara: {
    today: string;
    period: { from: string; to: string };
    comparison: { from: string; to: string } | null;
  } | null;

  /** Само „Обновяване“ го вика — и с непроменен избор, за да се прочете наново. */
  onObnovi: (izbor: IzbranPeriod) => void;
}

/**
 * „Избери дата“ в „Анализи“ (задача „Анализи“, Етап 4).
 *
 * Затворено е поле на два реда: периодът и с какво се сравнява. Отворено е
 * панел ПОД полето, както на образеца — нарочно изключение от правилото за
 * `<dialog>` с `showModal()`: панелът е продължение на полето, не отделен
 * прозорец, и страницата под него трябва да се вижда.
 *
 * Само „Обновяване“ сменя страницата. Esc и клик извън панела го затварят,
 * без да променят нищо, и фокусът се връща на полето.
 */
export function IzborNaPeriod({ izbran, otSarvara, onObnovi }: IzborNaPeriodProps) {
  const [otvoren, setOtvoren] = useState(false);
  const poleRef = useRef<HTMLButtonElement>(null);
  const obvivkaRef = useRef<HTMLDivElement>(null);
  const idNaPanela = useId();

  function zatvori() {
    setOtvoren(false);
    poleRef.current?.focus();
  }

  // Клик извън полето и панела отказва избора.
  useEffect(() => {
    if (!otvoren) {
      return undefined;
    }

    function priNatiskane(sabitie: PointerEvent) {
      if (!obvivkaRef.current?.contains(sabitie.target as Node)) {
        setOtvoren(false);
      }
    }

    document.addEventListener('pointerdown', priNatiskane);

    return () => document.removeEventListener('pointerdown', priNatiskane);
  }, [otvoren]);

  const nadpis = NADPISI_NA_PERIODITE[izbran.period] ?? NADPISI_NA_PERIODITE.month;
  const sreshtu = NADPISI_NA_SRAVNENIYATA[izbran.sravnenie];

  return (
    <div
      className="izbor-period"
      ref={obvivkaRef}
      onKeyDown={(sabitie) => {
        if (sabitie.key === 'Escape' && otvoren) {
          sabitie.stopPropagation();
          zatvori();
        }
      }}
    >
      <span className="izbor-period__etiket" id={`${idNaPanela}-etiket`}>Избери дата</span>

      <button
        ref={poleRef}
        type="button"
        className="izbor-period__pole"
        aria-expanded={otvoren}
        aria-controls={idNaPanela}
        aria-labelledby={`${idNaPanela}-etiket ${idNaPanela}-stoynost`}
        disabled={otSarvara === null}
        onClick={() => setOtvoren((bil) => !bil)}
      >
        <span id={`${idNaPanela}-stoynost`} className="izbor-period__redove">
          {otSarvara === null ? (
            <span className="izbor-period__red1">Зареждане…</span>
          ) : (
            <>
              <span className="izbor-period__red1">
                {nadpis} ({obhvatVTekst(otSarvara.period.from, otSarvara.period.to)})
              </span>
              <span className="izbor-period__red2">
                {/* Същите текстови възли като преди: друг строеж мести букви с части от пиксела. */}
                {otSarvara.comparison === null ? (
                  'без сравнение'
                ) : (
                  <>срещу {sreshtu} ({obhvatVTekst(otSarvara.comparison.from, otSarvara.comparison.to)})</>
                )}
              </span>
            </>
          )}
        </span>
        <span className="izbor-period__strelka" aria-hidden="true" />
      </button>

      {/* Рисува се само докато е отворен: всяко отваряне тръгва от сегашния
          избор, а затворен панел не държи чернова. */}
      {otvoren && otSarvara !== null && (
        <PanelNaPerioda
          id={idNaPanela}
          izbran={izbran}
          dnes={otSarvara.today}
          onObnovi={(izbor) => {
            onObnovi(izbor);
            zatvori();
          }}
        />
      )}
    </div>
  );
}

function PanelNaPerioda({
  id,
  izbran,
  dnes,
  onObnovi,
}: {
  id: string;
  izbran: IzbranPeriod;
  dnes: string;
  onObnovi: (izbor: IzbranPeriod) => void;
}) {
  const personalen = izbran.period === 'custom';
  const [tab, setTab] = useState<'gotovi' | 'personalen'>(personalen ? 'personalen' : 'gotovi');
  const [gotov, setGotov] = useState(personalen ? 'month' : izbran.period);
  const [sravnenie, setSravnenie] = useState(izbran.sravnenie);
  const [otTekst, setOtTekst] = useState(personalen ? denZaPole(izbran.ot) : '');
  const [doTekst, setDoTekst] = useState(personalen ? denZaPole(izbran.do) : '');
  const [mesec, setMesec] = useState<Mesec>(mesecNaDen(personalen ? izbran.ot : dnes));

  const tabGotoviRef = useRef<HTMLButtonElement>(null);
  const tabPersonalenRef = useRef<HTMLButtonElement>(null);
  const parviRef = useRef<HTMLButtonElement>(null);

  // Фокусът влиза в панела на избрания готов период (или на първия таб).
  useEffect(() => {
    if (personalen) {
      tabPersonalenRef.current?.focus();
    } else {
      parviRef.current?.focus();
    }
  }, [personalen]);

  const ot = denOtPole(otTekst);
  const doKoga = doTekst.trim() === '' ? '' : denOtPole(doTekst);
  const greshka = greshkaVPerioda(otTekst, doTekst, dnes);
  const prazno = otTekst.trim() === '' && doTekst.trim() === '';

  // Полетата и решетката показват едно и също: решетката чете написаното.
  const nachalo = ot ?? '';
  const kray = doKoga ?? '';

  const mozheDaSeObnovi = tab === 'gotovi' || (!prazno && greshka === null && ot !== null);

  // „От началото“ няма сравнение: бутоните са неактивни, а изборът им се пази
  // и важи отново при друг период.
  const bezSravnenie = tab === 'gotovi' && gotov === 'all';

  function pishiOt(tekst: string) {
    setOtTekst(tekst);

    const den = denOtPole(tekst);

    if (den) {
      setMesec(mesecNaDen(den));
    }
  }

  function pishiDo(tekst: string) {
    setDoTekst(tekst);

    const den = denOtPole(tekst);

    if (den) {
      setMesec(mesecNaDen(den));
    }
  }

  function izberiDen(den: string) {
    // Първият клик е начало, вторият — край; по-ранен втори клик ги разменя;
    // трети започва наново.
    if (nachalo === '' || kray !== '') {
      setOtTekst(denZaPole(den));
      setDoTekst('');

      return;
    }

    const [novoOt, novoDo] = podrediKraishtata(nachalo, den);

    setOtTekst(denZaPole(novoOt));
    setDoTekst(denZaPole(novoDo));
  }

  function obnovi() {
    if (tab === 'gotovi') {
      onObnovi({ period: gotov, ot: '', do: '', sravnenie });

      return;
    }

    if (ot === null) {
      return;
    }

    // Само начало значи един ден.
    onObnovi({ period: 'custom', ot, do: doKoga || ot, sravnenie });
  }

  function klavishiNaTabovete(sabitie: KeyboardEvent) {
    if (sabitie.key === 'ArrowLeft' || sabitie.key === 'ArrowRight') {
      sabitie.preventDefault();

      const nov = tab === 'gotovi' ? 'personalen' : 'gotovi';

      setTab(nov);
      (nov === 'gotovi' ? tabGotoviRef : tabPersonalenRef).current?.focus();
    }
  }

  return (
    <div id={id} className="izbor-period__panel" role="group" aria-label="Избор на период от време">
      <p className="izbor-period__zaglavie">Избор на период от време</p>

      <div className="izbor-period__tabove" role="tablist" aria-label="Вид на периода">
        <button
          ref={tabGotoviRef}
          type="button"
          role="tab"
          id={`${id}-tab-gotovi`}
          aria-selected={tab === 'gotovi'}
          aria-controls={`${id}-gotovi`}
          tabIndex={tab === 'gotovi' ? 0 : -1}
          className="izbor-period__tab"
          onClick={() => setTab('gotovi')}
          onKeyDown={klavishiNaTabovete}
        >
          Предварителни настройки
        </button>
        <button
          ref={tabPersonalenRef}
          type="button"
          role="tab"
          id={`${id}-tab-personalen`}
          aria-selected={tab === 'personalen'}
          aria-controls={`${id}-personalen`}
          tabIndex={tab === 'personalen' ? 0 : -1}
          className="izbor-period__tab"
          onClick={() => setTab('personalen')}
          onKeyDown={klavishiNaTabovete}
        >
          Персонален
        </button>
      </div>

      {tab === 'gotovi' ? (
        <div
          id={`${id}-gotovi`}
          role="tabpanel"
          aria-labelledby={`${id}-tab-gotovi`}
          className="izbor-period__gotovi"
        >
          {PODREDBA_NA_PERIODITE.map((kod) => (
            <button
              key={kod}
              ref={kod === gotov ? parviRef : undefined}
              type="button"
              className={[
                'izbor-period__opciya',
                kod === gotov ? 'izbor-period__opciya--izbrana' : '',
                // „От началото“ стои под десетте, на цялата ширина.
                kod === 'all' ? 'izbor-period__opciya--cyal-red' : '',
              ].filter(Boolean).join(' ')}
              aria-pressed={kod === gotov}
              onClick={() => setGotov(kod)}
            >
              {NADPISI_NA_PERIODITE[kod]}
            </button>
          ))}
        </div>
      ) : (
        <div
          id={`${id}-personalen`}
          role="tabpanel"
          aria-labelledby={`${id}-tab-personalen`}
          className="izbor-period__personalen"
        >
          <div className="izbor-period__poleta">
            <input
              className="izbor-period__data"
              inputMode="numeric"
              placeholder="дд.мм.гггг"
              aria-label="От дата"
              aria-invalid={greshka !== null || undefined}
              aria-describedby={greshka ? `${id}-greshka` : undefined}
              value={otTekst}
              onChange={(sabitie) => pishiOt(sabitie.target.value)}
            />
            <span aria-hidden="true">до</span>
            <input
              className="izbor-period__data"
              inputMode="numeric"
              placeholder="дд.мм.гггг"
              aria-label="До дата"
              aria-invalid={greshka !== null || undefined}
              aria-describedby={greshka ? `${id}-greshka` : undefined}
              value={doTekst}
              onChange={(sabitie) => pishiDo(sabitie.target.value)}
            />
          </div>

          <p id={`${id}-greshka`} className="izbor-period__greshka" role="status">
            {greshka ?? ''}
          </p>

          <MesechnaReshetka
            mesec={mesec}
            onMesec={setMesec}
            nachalo={nachalo}
            kray={kray}
            onIzberi={izberiDen}
            parvaGodina={Number(dnes.slice(0, 4)) - GODINI_NAZAD}
            poslednaGodina={Number(dnes.slice(0, 4)) + 2}
            ogranichi
            posledenIzbiraem={dnes}
            nachalenFokus={nachalo || dnes}
            fokusPriOtvaryane={false}
          />
        </div>
      )}

      <p className="izbor-period__zaglavie">Сравнение с</p>

      <div className="izbor-period__sravnenie">
        {(['period', 'year'] as const).map((kod) => (
          <button
            key={kod}
            type="button"
            className={kod === sravnenie ? 'izbor-period__opciya izbor-period__opciya--izbrana' : 'izbor-period__opciya'}
            aria-pressed={kod === sravnenie}
            aria-describedby={bezSravnenie ? `${id}-bez-sravnenie` : undefined}
            disabled={bezSravnenie}
            onClick={() => setSravnenie(kod)}
          >
            {NADPISI_NA_SRAVNENIYATA[kod]}
          </button>
        ))}
        {bezSravnenie && (
          <p id={`${id}-bez-sravnenie`} className="izbor-period__bez-sravnenie">
            {BEZ_SRAVNENIE}
          </p>
        )}
      </div>

      <div className="izbor-period__dolu">
        {tab === 'personalen' && (
          <button
            type="button"
            className="forma__but forma__but--tih"
            onClick={() => {
              setOtTekst('');
              setDoTekst('');
            }}
          >
            Изчистване
          </button>
        )}
        <button
          type="button"
          className="forma__but forma__but--glaven"
          disabled={!mozheDaSeObnovi}
          onClick={obnovi}
        >
          Обновяване
        </button>
      </div>
    </div>
  );
}
