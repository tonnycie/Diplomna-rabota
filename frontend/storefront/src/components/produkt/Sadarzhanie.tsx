import type { Karta } from '../../api/katalog';
import type { PravniDanni, SvoystvaGrupa, SvoystvoRed } from '../../api/produkt';
import { ProduktovaKarta } from '../katalog/ProduktovaKarta';
import { TekstSPoveche } from './TekstSPoveche';

/**
 * Акцентите (секция 9).
 *
 * Проучването ги нарича „единственият формат, който се сканира успешно“, а
 * 78% от сайтовете не структурират описанието така. Акцентът не е ново
 * съдържание: той е същото свойство, повторено на по-видно място (Р80) —
 * затова всеки акцент стои и в таблицата по-долу.
 */
export function Akcenti({ redove }: { redove: SvoystvoRed[] }) {
  return (
    <section className="akcenti" aria-label="Накратко">
      <h2>Накратко</h2>
      <ul>
        {redove.map((red) => (
          <li key={red.label}>
            <span className="akcenti__ime">{red.label}</span>
            <span className="akcenti__stoynost">{red.value}</span>
          </li>
        ))}
      </ul>
    </section>
  );
}

interface OpisanieProps {
  html: string | null;
  more: string | null;
}

/** Разширеното описание (секция 10). Без текст няма и заглавие. */
export function Opisanie({ html, more }: OpisanieProps) {
  if (!html) {
    return null;
  }

  return (
    <section className="opisanie" aria-label="Описание">
      <h2>Описание</h2>
      <TekstSPoveche html={html} more={more} />
    </section>
  );
}

/**
 * Спецификациите (секция 12) като ТЕКСТОВА таблица с еднакви етикети.
 *
 * Текстът се сравнява на четири нива: между вариантите на един продукт,
 * между продуктите в сайта, между сайта и конкурентите, и от AI агент.
 * Снимка на таблица не се чете на нито едно от тях.
 *
 * Акцентираният ред се вижда и тук — посетителят, който е прочел „Накратко“
 * и е слязъл за подробности, трябва да намери същото твърдение.
 */
export function Specifikacii({ grupi }: { grupi: SvoystvaGrupa[] }) {
  return (
    <section className="spec" aria-label="Спецификации">
      <h2>Спецификации</h2>

      {grupi.map((grupa) => (
        <div key={grupa.name} className="spec__grupa">
          <h3>{grupa.name}</h3>
          <dl>
            {grupa.rows.map((red) => (
              <div key={red.label} className={red.isHighlight ? 'spec__red spec__red--akcent' : 'spec__red'}>
                <dt>{red.label}</dt>
                <dd>{red.value}</dd>
              </div>
            ))}
          </dl>
        </div>
      ))}
    </section>
  );
}

/**
 * Производител и безопасност (секция 14).
 *
 * Чл. 19 от Регламент (ЕС) 2023/988 (GPSR), в сила от 13.12.2024: данните на
 * производителя и на отговорното лице в ЕС трябва да са на продуктовата
 * страница. Етап 5 ги прави условие за публикуване (Р42) — тук остава само
 * да се виждат.
 */
export function PravniBlok({ danni }: { danni: PravniDanni }) {
  return (
    <section className="pravno" aria-label="Производител и безопасност">
      <h2>Производител и безопасност</h2>
      <dl>
        <div className="pravno__red">
          <dt>Производител</dt>
          <dd>
            {danni.manufacturerName}
            {danni.manufacturerAddress !== '' && `, ${danni.manufacturerAddress}`}
          </dd>
        </div>

        {danni.euResponsibleName !== null && (
          <div className="pravno__red">
            <dt>Отговорно лице в ЕС</dt>
            <dd>
              {danni.euResponsibleName}
              {danni.euResponsibleAddress !== null && `, ${danni.euResponsibleAddress}`}
            </dd>
          </div>
        )}

        {danni.safetyWarnings !== null && (
          <div className="pravno__red">
            <dt>Предупреждения за безопасност</dt>
            <dd>{danni.safetyWarnings}</dd>
          </div>
        )}
      </dl>
    </section>
  );
}

/**
 * Свързани продукти: съвместими консумативи (18), „подходящо за“ (18
 * обърнато), „от по-висок клас“ (Р212) и алтернативи (19).
 *
 * Пласт V никога не влиза НАД пласт IV: крос-селовете, поставени преди
 * отзивите, отклоняват вниманието от продукта, върху който се взема решение.
 * Затова тези блокове стоят най-долу, в този ред.
 */
export function SvarzaniProdukti({ zaglavie, karti }: { zaglavie: string; karti: Karta[] }) {
  if (karti.length === 0) {
    return null;
  }

  return (
    <section className="svarzani" aria-label={zaglavie}>
      <h2>{zaglavie}</h2>
      <div className="grid">
        {karti.map((karta) => (
          <ProduktovaKarta key={karta.id} karta={karta} />
        ))}
      </div>
    </section>
  );
}
