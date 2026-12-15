import { useState } from 'react';

import type { Faset, Opciya, Plochka } from '../../api/katalog';

interface FiltarenPanelProps {
  faseti: Faset[];

  // Празната лента има две причини: списъкът НЯМА филтри, или всичките му
  // филтри са промотирани и стоят над решетката (Р66). „Няма филтри за този
  // списък“ под редица от отметки е лъжа, затова съобщението пита за второто.
  nyamaNikakvi: boolean;

  plochki: Plochka[];
  zaglavieNaPlochkite: string;
  imaPrilozheni: boolean;
  onObarni: (klyuch: string, stoynost: string) => void;
  onIzchisti: () => void;
}

/**
 * Филтърният панел (секции 7 и 14 от проучването).
 *
 * Трите неща, които проучването мери като най-скъпи у конкурента, са решени
 * по конструкция: ОТМЕТКИ вместо падащо меню с един избор (Baymard: девет
 * стъпки за сравняване на две стойности), БРОЙ съвпадения до всяка опция
 * (Yee: 82 празни резултата без фасети срещу 26 с фасети) и опция с нула,
 * която е неактивна, а не скрита.
 *
 * Навигацията по категории стои НАД филтрите, защото сменя обхвата, а не го
 * стеснява — 47% от сайтовете не я показват никъде.
 *
 * Няма вътрешна скролираща зона (О22): дълъг списък се отрязва с „Покажи
 * всички“, защото зона в зона се губи при скрол с колелце.
 */
export function FiltarenPanel({
  faseti,
  nyamaNikakvi,
  plochki,
  zaglavieNaPlochkite,
  imaPrilozheni,
  onObarni,
  onIzchisti,
}: FiltarenPanelProps) {
  return (
    <div className="panel__karta">
      {plochki.length > 0 && (
        <nav className="panel__kategorii" aria-label={zaglavieNaPlochkite}>
          <p className="panel__nadpis">{zaglavieNaPlochkite}</p>
          <div className="panel__spisak">
            {plochki.map((plochka) => (
              <a key={plochka.slug} href={plochka.url}>
                {plochka.name} <span>{plochka.productCount}</span>
              </a>
            ))}
          </div>
        </nav>
      )}

      <div className="panel__glava">
        <h2>Филтри</h2>
        {imaPrilozheni && (
          <button type="button" className="panel__izchisti" onClick={onIzchisti}>
            Изчисти всички
          </button>
        )}
      </div>

      {nyamaNikakvi && <p className="panel__nyama">Няма филтри за този списък.</p>}

      {!nyamaNikakvi && faseti.length === 0 && (
        <p className="panel__nyama">Филтрите на този списък стоят над решетката.</p>
      )}

      {faseti.map((faset) => (
        <FasetnaGrupa key={faset.key} faset={faset} onObarni={onObarni} />
      ))}
    </div>
  );
}

/** Колко опции се показват, преди „Покажи всички“ (О22). */
const VIDIMI = 5;

function FasetnaGrupa({
  faset,
  onObarni,
}: {
  faset: Faset;
  onObarni: (klyuch: string, stoynost: string) => void;
}) {
  // Свитото състояние идва от сървъра (`isCollapsed`), но е НАЧАЛНО: оттам
  // нататък решава посетителят. Избран филтър никога не е свит — инак
  // чипът горе сочи към нещо, което не се вижда.
  const izbran = faset.options.some((opciya) => opciya.selected);
  const [otvoren, setOtvoren] = useState(!faset.isCollapsed || izbran);
  const [vsichki, setVsichki] = useState(false);

  const opcii = vsichki ? faset.options : faset.options.slice(0, VIDIMI);
  const id = `faset-${faset.key}`;

  return (
    <fieldset className="faset">
      <legend>
        <button
          type="button"
          className="faset__button"
          aria-expanded={otvoren}
          aria-controls={id}
          onClick={() => setOtvoren(!otvoren)}
        >
          {faset.label}
          <span aria-hidden="true">{otvoren ? '−' : '+'}</span>
        </button>
      </legend>

      <div id={id} hidden={!otvoren}>
        {/* Р31: помощният текст е задължителен за филтър. Baymard: 62–66% от
            сайтовете не обясняват категорийните си филтри, а „стъб перо“ е
            дума, която купувачът на първа писалка не знае. */}
        {faset.helpText !== null && <p className="faset__pomosht">{faset.helpText}</p>}

        {opcii.map((opciya) => (
          <FasetnaOpciya
            key={opciya.value}
            faset={faset}
            opciya={opciya}
            onObarni={onObarni}
          />
        ))}

        {faset.options.length > VIDIMI && (
          <button
            type="button"
            className="faset__oshte"
            onClick={() => setVsichki(!vsichki)}
          >
            {vsichki ? 'Покажи по-малко' : `Покажи всички ${faset.options.length}`}
          </button>
        )}
      </div>
    </fieldset>
  );
}

function FasetnaOpciya({
  faset,
  opciya,
  onObarni,
}: {
  faset: Faset;
  opciya: Opciya;
  onObarni: (klyuch: string, stoynost: string) => void;
}) {
  return (
    <label className={opciya.enabled ? 'opciya' : 'opciya opciya--neaktivna'}>
      <input
        type="checkbox"
        checked={opciya.selected}
        disabled={!opciya.enabled && !opciya.selected}
        onChange={() => onObarni(faset.key, opciya.value)}
      />

      {faset.kind === 'Swatch' && (
        <span
          className="sw"
          aria-hidden="true"
          style={
            opciya.swatchHex === null
              ? undefined
              : opciya.swatchHex2 === null
                ? { background: opciya.swatchHex }
                : {
                    background:
                      `linear-gradient(135deg, ${opciya.swatchHex} 50%, ${opciya.swatchHex2} 50%)`,
                  }
          }
        />
      )}

      <span className="opciya__ime">{opciya.label}</span>
      <span className="opciya__broy">{opciya.count}</span>
    </label>
  );
}
