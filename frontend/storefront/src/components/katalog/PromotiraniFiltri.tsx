import type { Faset } from '../../api/katalog';

interface PromotiraniFiltriProps {
  faseti: Faset[];
  onObarni: (klyuch: string, stoynost: string) => void;
}

/**
 * Промотираните филтри (решение Р66).
 *
 * Стоят НАД решетката и преди страничната лента — различно място, не само
 * различен ред. Редакторът ги отмята в панела, защото той знае коя е първата
 * дума на купувача в своята категория: „цвят“ при мастилата, „ширина на
 * перото“ при писалките.
 *
 * Contentsquare мери, че средният посетител вижда около половината страница
 * (50,5% на десктоп) — затова един-два филтъра тук решават повече от десет в
 * лентата отстрани. По същата причина панелът предупреждава над четири: всеки
 * следващ измества първия ред продукти надолу.
 *
 * Тук няма „свито“ състояние и няма „Покажи всички“: промотиран филтър, който
 * трябва да се отваря, не е промотиран. Дълъг списък от стойности се вижда
 * цял — редакторът избира кратките.
 */
export function PromotiraniFiltri({ faseti, onObarni }: PromotiraniFiltriProps) {
  if (faseti.length === 0) {
    return null;
  }

  return (
    <div className="promo">
      {faseti.map((faset) => (
        <section key={faset.key} className="promo__grupa" aria-label={faset.label}>
          <p className="promo__nadpis">{faset.label}</p>

          <div className="promo__opcii">
            {faset.options.map((opciya) => (
              <button
                key={opciya.value}
                type="button"
                className={
                  opciya.selected ? 'promo__opciya promo__opciya--izbrana' : 'promo__opciya'
                }
                aria-pressed={opciya.selected}
                disabled={!opciya.enabled && !opciya.selected}
                onClick={() => onObarni(faset.key, opciya.value)}
              >
                {faset.kind === 'Swatch' && opciya.swatchHex !== null && (
                  <span
                    className="sw"
                    aria-hidden="true"
                    style={
                      opciya.swatchHex2 === null
                        ? { background: opciya.swatchHex }
                        : {
                            background:
                              `linear-gradient(135deg, ${opciya.swatchHex} 50%, ${opciya.swatchHex2} 50%)`,
                          }
                    }
                  />
                )}

                <span>{opciya.shortLabel ?? opciya.label}</span>
                <span className="promo__broy">{opciya.count}</span>
              </button>
            ))}
          </div>
        </section>
      ))}
    </div>
  );
}
