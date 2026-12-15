import type { Chip, Podredba } from '../../api/katalog';

interface LentaKontroliProps {
  ot: number;
  do_: number;
  obshto: number;
  podredbi: Podredba[];
  onPodredba: (stoynost: string) => void;
}

/**
 * Лентата с контроли над решетката (секция 8 от проучването).
 *
 * Броят резултати е в ЖИВА област (`role="status"`, О10 и О46): при всяко
 * филтриране екранният четец съобщава новия брой, вместо посетителят да
 * открие сам, че списъкът се е сменил.
 */
export function LentaKontroli({
  ot,
  do_,
  obshto,
  podredbi,
  onPodredba,
}: LentaKontroliProps) {
  const tekushta = podredbi.find((red) => red.selected)?.value ?? '';

  return (
    <div className="kontroli">
      <p className="kontroli__broy" role="status" aria-live="polite">
        {obshto === 0 ? (
          'Няма продукти с тази комбинация'
        ) : (
          <>
            Показани <strong>{ot}–{do_}</strong> от <strong>{obshto}</strong> продукта
          </>
        )}
      </p>

      <div className="kontroli__podredba">
        <label htmlFor="podredba">Подреди по</label>
        <select
          id="podredba"
          value={tekushta}
          onChange={(event) => onPodredba(event.target.value)}
        >
          {podredbi.map((red) => (
            <option key={red.value} value={red.value}>
              {red.label}
            </option>
          ))}
        </select>
      </div>
    </div>
  );
}

/**
 * Приложените филтри като чипове (секция 9, О25). Само 1 от 10 прегледани
 * сайта има такъв преглед, а само броят приложени филтри не стига:
 * тестваните пак трябва да отворят панела, за да махнат един.
 */
export function PrilozheniFiltri({
  chipove,
  onMahni,
  onIzchisti,
}: {
  chipove: Chip[];
  onMahni: (klyuch: string, stoynost: string) => void;
  onIzchisti: () => void;
}) {
  if (chipove.length === 0) {
    return null;
  }

  return (
    <div className="chipove">
      <span className="chipove__nadpis">Приложени филтри:</span>

      <ul>
        {chipove.map((chip) => (
          <li key={`${chip.key}:${chip.value}`}>
            <button
              type="button"
              onClick={() => onMahni(chip.key, chip.value)}
              aria-label={`Премахни филтъра ${chip.facetLabel}: ${chip.label}`}
            >
              {chip.label}
              <span aria-hidden="true">✕</span>
            </button>
          </li>
        ))}
      </ul>

      <button type="button" className="chipove__izchisti" onClick={onIzchisti}>
        Изчисти всички
      </button>
    </div>
  );
}
