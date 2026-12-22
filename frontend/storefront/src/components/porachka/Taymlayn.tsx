const STAPKI = [
  { kod: 'New', etiket: 'Приета', red: 'Записахме поръчката.' },
  { kod: 'Accepted', etiket: 'Подготвя се', red: 'Опаковаме я в склада.' },
  { kod: 'Shipped', etiket: 'Изпратена', red: 'Предадена на куриера.' },
  { kod: 'Delivered', etiket: 'Доставена', red: 'При теб.' },
];

/**
 * Къде е поръчката сега и кое е следващото движение (решение 8 на макета).
 *
 * Таймлайнът съществува, защото проследяване при куриера още няма какво да
 * покаже в първите часове (Р107: няма интеграция). Четири състояния, с
 * отбелязано текущото, казват повече от празна страница „няма информация“.
 *
 * Отказаната поръчка НЕ се рисува като стъпка от пътя: тя е излизане от него.
 */
export function Taymlayn({ sastoyanie }: { sastoyanie: string }) {
  if (sastoyanie === 'Cancelled') {
    return (
      <p className="got__otkazana" role="status">
        Поръчката е отказана. Ако това е грешка, обади се и ще я върнем в ход.
      </p>
    );
  }

  const sega = Math.max(
    STAPKI.findIndex((stapka) => stapka.kod === sastoyanie),
    0,
  );

  return (
    <ol className="got__taymlayn">
      {STAPKI.map((stapka, nomer) => {
        const minala = nomer < sega;
        const tekushta = nomer === sega;

        return (
          <li
            className={
              tekushta
                ? 'got__stapka got__stapka--sega'
                : minala
                  ? 'got__stapka got__stapka--minala'
                  : 'got__stapka'
            }
            key={stapka.kod}
            aria-current={tekushta ? 'step' : undefined}
          >
            <span className="got__tochka" aria-hidden="true" />

            <span className="got__stapka-t">{stapka.etiket}</span>
            <span className="got__stapka-r">{stapka.red}</span>

            {/* Състоянието се изписва и с ДУМА за екранния четец: цветът и
                позицията на точката не се четат на глас. */}
            {tekushta && <span className="sr"> — сега</span>}
          </li>
        );
      })}
    </ol>
  );
}
