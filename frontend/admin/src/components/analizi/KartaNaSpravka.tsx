import { useId } from 'react';

import type { ReportCard } from '../../api/analizi';
import { Pomosht } from '../Pomosht';

import '../templates/FormPage.css';
import './Analizi.css';

/**
 * Какво значи ръстът за това число: „добре“ (зелено нагоре, червено надолу),
 * „зле“ (обратното — повече върнати не е добра новина) или нищо (неутрално:
 * отстъпките и данъкът не са нито добри, нито лоши сами по себе си).
 * Стрелката винаги показва посоката на числото; сменя се само цветът.
 */
export type CvyatNaKartata = 'rastat-e-dobre' | 'rastat-e-zle' | 'neutralen';

interface KartaNaSpravkaProps {
  ime: string;
  karta: ReportCard | undefined;
  izbrana: boolean;
  onIzberi: () => void;
  formatirai: (stoynost: number) => string;
  /** Подсказката до картата — не вътре в бутона: бутон в бутон е невалиден HTML. */
  pomosht?: string;
  cvyat?: CvyatNaKartata;
  /**
   * „От началото“: няма с какво да се сравни — без значка и без „преди: …“
   * за екранния четец. Височината на картата е същата: числото държи реда.
   */
  bezSravnenie?: boolean;
}

function klasNaZnachkata(karta: ReportCard, cvyat: CvyatNaKartata): string {
  if (cvyat === 'neutralen' || (karta.trend !== 'up' && karta.trend !== 'down')) {
    return 'anl-znachka';
  }

  const dobre = (karta.trend === 'up') === (cvyat === 'rastat-e-dobre');

  return dobre ? 'anl-znachka anl-znachka--nagore' : 'anl-znachka anl-znachka--nadolu';
}

/** Значката до числото: зелена или червена по `cvyat`, неутрална при 0%, „ново“ и тире. */
function Znachka({
  karta,
  formatirai,
  cvyat,
}: {
  karta: ReportCard;
  formatirai: (stoynost: number) => string;
  cvyat: CvyatNaKartata;
}) {
  let tekst: string;

  if (karta.trend === 'up') {
    tekst = `▲ ${karta.percent}%`;
  } else if (karta.trend === 'down') {
    tekst = `▼ ${Math.abs(karta.percent ?? 0)}%`;
  } else if (karta.trend === 'flat') {
    tekst = '0%';
  } else if (karta.trend === 'new') {
    tekst = 'ново';
  } else {
    tekst = '—';
  }

  // Значката се вижда, а екранният четец чува описанието на картата
  // („нагоре с 12%; преди: …“): „▲“ иначе се чете като име на знак.
  return (
    <span className={klasNaZnachkata(karta, cvyat)} aria-hidden="true">
      {tekst}
      <span className="anl-znachka__predi" role="tooltip">
        Преди: {formatirai(karta.previous)}
      </span>
    </span>
  );
}

/**
 * Картата в „Анализи“: името, числото и значката „сега срещу преди“.
 * Цъкането избира показателя на графиката (страницата решава и подредбата).
 */
export function KartaNaSpravka({
  ime,
  karta,
  izbrana,
  onIzberi,
  formatirai,
  pomosht,
  cvyat = 'rastat-e-dobre',
  bezSravnenie = false,
}: KartaNaSpravkaProps) {
  const id = useId();
  const sasSravnenie = karta !== undefined && !bezSravnenie;
  const promyana = karta === undefined
    ? ''
    : karta.trend === 'up'
      ? `нагоре с ${karta.percent}%`
      : karta.trend === 'down'
        ? `надолу с ${Math.abs(karta.percent ?? 0)}%`
        : karta.trend === 'flat'
          ? 'без промяна'
          : karta.trend === 'new'
            ? 'ново'
            : 'няма движение';

  return (
    <div className={izbrana ? 'anl-karta anl-karta--izbrana' : 'anl-karta'}>
      <button
        type="button"
        className="anl-karta__but"
        aria-pressed={izbrana}
        aria-describedby={sasSravnenie ? `${id}-predi` : undefined}
        onClick={onIzberi}
      >
        <span className="anl-karta__ime">{ime}</span>
        <span className="anl-karta__red">
          <span className="anl-karta__chislo">
            {karta ? formatirai(karta.value) : '…'}
          </span>
          {karta && sasSravnenie && <Znachka karta={karta} formatirai={formatirai} cvyat={cvyat} />}
        </span>
      </button>

      {karta && sasSravnenie && (
        <span id={`${id}-predi`} className="vizualno-skrito">
          {promyana}; преди: {formatirai(karta.previous)}
        </span>
      )}

      {/* Подсказката сама е бутон, затова стои ДО картата: бутон в бутон е
          невалиден HTML. */}
      {pomosht && (
        <span className="anl-karta__pomosht">
          <Pomosht label={ime} text={pomosht} />
        </span>
      )}
    </div>
  );
}
