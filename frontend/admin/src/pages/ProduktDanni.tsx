import { Ikona } from '../components/Ikona';
import { ProduktSekciya } from './ProduktSekciya';
import './ProduktDanni.css';

const VIDOVE = ['Обикновен продукт', 'Продукт с вариации'];

const IZBRAN_TAB = 'Основни';

const TABOVE = [
  {
    label: IZBRAN_TAB,
    path:
      'M20 7.5a4.5 4.5 0 0 1-6 4.2l-6.5 6.5a2 2 0 0 1-2.8-2.8L11.2 9a4.5 4.5 0 0 1 5.3-5.8L13.8 6'
      + 'l.6 2.6 2.6.6z',
  },
  { label: 'Инвентар', path: 'M4 8l8-4 8 4v8l-8 4-8-4zM4 8l8 4 8-4M12 12v8' },
  {
    label: 'Доставка',
    path:
      'M3 6.5h11V16H3zM14 10h3.8l3.2 3v3h-7M8.8 17.2a1.8 1.8 0 1 1-3.6 0 1.8 1.8 0 0 1 3.6 0z'
      + 'M18.8 17.2a1.8 1.8 0 1 1-3.6 0 1.8 1.8 0 0 1 3.6 0z',
  },
  {
    label: 'Свързани продукти',
    path:
      'M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1'
      + 'M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1',
  },
  { label: 'Атрибути', path: 'M4 5h16v14H4zM8 9.5h.01M11 9.5h6M8 14.5h.01M11 14.5h6' },
  {
    label: 'Разширени',
    path:
      'M4 7h9M17 7h3M4 17h3M11 17h9M17 7a2 2 0 1 1-4 0 2 2 0 0 1 4 0z'
      + 'M11 17a2 2 0 1 1-4 0 2 2 0 0 1 4 0z',
  },
  { label: 'Често купувани', path: 'M5 8h14l1 12H4zM9 8V6.5a3 3 0 0 1 6 0V8' },
];

/**
 * „Данни за продукт“. Има съдържание само за „Основни“: полетата на другите
 * шест таба още не са решени (Р194).
 */
export function ProduktDanni() {
  return (
    <ProduktSekciya
      title="Данни за продукт"
      titleExtra={
        <select className="forma__vhod prod-danni__vid" aria-label="Вид на продукта">
          {VIDOVE.map((vid) => (
            <option key={vid}>{vid}</option>
          ))}
        </select>
      }
    >
      <div className="prod-danni">
        <div className="prod-danni__tabove">
          {TABOVE.map(({ label, path }) => (
            <button
              key={label}
              type="button"
              className={
                label === IZBRAN_TAB ? 'prod-danni__tab prod-danni__tab--akt' : 'prod-danni__tab'
              }
            >
              <Ikona path={path} size={16} />
              {label}
            </button>
          ))}
        </div>

        <div className="prod-danni__panel">
          <div className="prod-danni__pole">
            <label htmlFor="redovna-cena">Редовна цена (€)</label>
            <input id="redovna-cena" className="forma__vhod" type="text" inputMode="decimal" />
          </div>

          <div className="prod-danni__pole">
            <label htmlFor="promocionalna-cena">Промоционална цена (€)</label>
            <div>
              <input
                id="promocionalna-cena"
                className="forma__vhod"
                type="text"
                inputMode="decimal"
              />
              <button type="button" className="prod-strana__vrazka">
                Планиране
              </button>
            </div>
          </div>
        </div>
      </div>
    </ProduktSekciya>
  );
}
