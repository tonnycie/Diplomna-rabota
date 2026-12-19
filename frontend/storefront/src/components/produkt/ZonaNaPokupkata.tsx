import { evro, leva } from '@shared/pari';

import type { Gravirane, Os, ProduktovaStranica, Variant } from '../../api/produkt';

/**
 * Цената (секция 3).
 *
 * Зачертаната цена е най-ниската от последните 30 дни (Р78) и текстът до нея
 * го КАЗВА. Това не е любезност към клиента, а самото правно изискване: чл.
 * 6а от Директива 98/6/ЕО иска числото да е обявено, не само показано.
 *
 * Двойното обозначаване идва от сървъра (Р48) — браузърът не смята курсове.
 */
export function CenaBlok({ variant }: { variant: Variant }) {
  return (
    <div className="cena">
      <p className="cena__red">
        <strong className="cena__sega">{evro(variant.price)}</strong>
        <span className="cena__leva">{leva(variant.priceBgn)}</span>
      </p>

      {variant.referencePrice !== null && (
        <p className="cena__predi">
          <s>{evro(variant.referencePrice)}</s>
          {variant.discountPercent !== null && (
            <span className="cena__otstapka">−{variant.discountPercent}%</span>
          )}
          <span className="cena__pravilo">Най-ниска цена за последните 30 дни</span>
        </p>
      )}

      {variant.unitPrice !== null && variant.packSize !== null && (
        <p className="cena__edinica">
          {evro(variant.unitPrice)} за брой · {variant.packSize} в опаковка
        </p>
      )}
    </div>
  );
}

/**
 * Наличността за ИЗБРАНИЯ вариант (секция 6), не за продукта: 20% от
 * изоставянията са заради бавна доставка, а „в наличност“ върху изчерпан
 * вариант е по-лошо от липсващо твърдение.
 *
 * Живата област съобщава смяната: посетител с екранен четец натиска бутон за
 * цвят и трябва да чуе какво се е променило.
 */
export function Nalichnost({ variant }: { variant: Variant }) {
  const tekst = !variant.inStock
    ? 'Изчерпан'
    : variant.lowStock
      ? `Последни бройки (${variant.stock})`
      : 'В наличност';

  const klas = !variant.inStock
    ? 'nalichnost nalichnost--nyama'
    : variant.lowStock
      ? 'nalichnost nalichnost--malko'
      : 'nalichnost';

  return (
    <p className={klas} role="status" aria-live="polite">
      {tekst}
    </p>
  );
}

interface VariaciiProps {
  stranica: ProduktovaStranica;
  onIzbor: (sku: string | null) => void;
}

/**
 * Вариациите (секция 4) — най-важната структурна секция в целия шаблон.
 *
 * Проучването нарича единичния избор през падащо меню „критичната грешка“:
 * 28% от сайтовете още го ползват, а потребителите ПРОПУСКАТ селектора и
 * грешат след бутона. Затова всяка ос е редица от бутони.
 *
 * Трите състояния се рисуват различно (Р76):
 * — наличен: нормален бутон;
 * — изчерпан: бутонът работи, но го казва — посетителят трябва да може да
 *   види варианта и после да поиска известие;
 * — невъзможен: бутонът е ВИДИМ и неактивен. Скритият бутон кара посетителя
 *   да мисли, че цветът изобщо го няма в магазина.
 */
export function Variacii({ stranica, onIzbor }: VariaciiProps) {
  return (
    <div className="var">
      {stranica.axes.map((os) => (
        <OsBlok key={os.attributeId} os={os} onIzbor={onIzbor} />
      ))}
    </div>
  );
}

function OsBlok({ os, onIzbor }: { os: Os; onIzbor: (sku: string | null) => void }) {
  const izbrana = os.values.find((stoynost) => stoynost.selected);

  return (
    <fieldset className="var__os">
      <legend className="var__ime">
        {os.name}
        {izbrana !== undefined && <span className="var__izbrana">{izbrana.name}</span>}
      </legend>

      {/* Секция 11 — помощ при избора. Само 2 от 9 прегледани сайта я имат,
          а „стъб перо“ е дума, която купувачът на първа писалка не знае. */}
      {os.helpText !== null && <p className="var__pomosht">{os.helpText}</p>}

      <div className="var__butoni">
        {os.values.map((stoynost) => (
          <button
            key={stoynost.id}
            type="button"
            className={
              stoynost.selected
                ? 'var__but var__but--izbran'
                : stoynost.state === 'Impossible'
                  ? 'var__but var__but--nevazmozhen'
                  : stoynost.state === 'OutOfStock'
                    ? 'var__but var__but--izcherpan'
                    : 'var__but'
            }
            aria-pressed={stoynost.selected}
            disabled={stoynost.state === 'Impossible'}
            title={
              stoynost.state === 'Impossible'
                ? 'Няма такова съчетание'
                : stoynost.state === 'OutOfStock'
                  ? 'Изчерпан'
                  : undefined
            }
            onClick={() => onIzbor(stoynost.variantSku)}
          >
            {os.kind === 'Swatch' && stoynost.swatchHex !== null && (
              <span
                className="sw"
                aria-hidden="true"
                style={
                  stoynost.swatchHex2 === null
                    ? { background: stoynost.swatchHex }
                    : {
                        background:
                          `linear-gradient(135deg, ${stoynost.swatchHex} 50%, ${stoynost.swatchHex2} 50%)`,
                      }
                }
              />
            )}
            <span>{stoynost.shortLabel ?? stoynost.name}</span>
          </button>
        ))}
      </div>
    </fieldset>
  );
}

/**
 * Гравирането (секция 5).
 *
 * Показва се ЦЯЛО, макар конфигураторът да чака количката (Етап 10). Baymard
 * мери, че 78% от сайтовете не показват подаръчни опции на продуктовата
 * страница и че потребителят може да НЕ добави продукта, ако не знае, че
 * опцията съществува. При гравирането аргументът е по-силен: то е причината
 * за покупката, а не допълнение към нея.
 *
 * Правото на отказ е изписано тук, а не в общите условия: гравираната вещ е
 * изработена по поръчка и връщане няма — това трябва да се прочете ПРЕДИ
 * решението, не след него.
 */
export function GraviranePanel({ gravirane }: { gravirane: Gravirane }) {
  return (
    <section className="grav" aria-label="Гравиране">
      <h2>Гравиране</h2>

      <ul className="grav__spisak">
        {gravirane.maxChars !== null && <li>До {gravirane.maxChars} знака</li>}
        {gravirane.price !== null && gravirane.priceBgn !== null && (
          <li>
            {evro(gravirane.price)} <span>({leva(gravirane.priceBgn)})</span>
          </li>
        )}
        {gravirane.extraDays !== null && <li>Добавя {gravirane.extraDays} дни към доставката</li>}
      </ul>

      <p className="grav__otkaz">
        Гравираната вещ е изработена по поръчка — правото на отказ не се прилага.
      </p>

      <p className="grav__skoro">Текстът се въвежда под бутона за количката.</p>
    </section>
  );
}
