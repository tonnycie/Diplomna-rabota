import type { Chip, Karta } from '../../api/katalog';
import { ProduktovaKarta } from './ProduktovaKarta';

interface PraznoSastoyanieProps {
  chipove: Chip[];
  predlozheniya: Karta[];
  onMahni: (klyuch: string, stoynost: string) => void;
  onIzchisti: () => void;
}

/**
 * Празният резултат (решение Р70, критерий 9, О33).
 *
 * Казва КОЙ филтър е причината и дава бутон за махането му по един — а не
 * само „няма резултати“, което праща посетителя обратно в търсачката.
 * Основната защита срещу празен резултат обаче е другаде: броят съвпадения
 * до всяка опция (Yee: 82 празни резултата без фасети срещу 26 с фасети).
 */
export function PraznoSastoyanie({
  chipove,
  predlozheniya,
  onMahni,
  onIzchisti,
}: PraznoSastoyanieProps) {
  return (
    <div className="prazno">
      <h2>Няма продукти с тази комбинация</h2>

      {chipove.length > 0 && (
        <>
          <p>
            Активни са филтрите{' '}
            {chipove.map((chip, nomer) => (
              <span key={`${chip.key}:${chip.value}`}>
                {nomer > 0 && ', '}
                <strong>{chip.label}</strong>
              </span>
            ))}
            .
          </p>

          <div className="prazno__deystviya">
            {chipove.map((chip) => (
              <button
                key={`${chip.key}:${chip.value}`}
                type="button"
                className="cta cta--ghost"
                onClick={() => onMahni(chip.key, chip.value)}
              >
                Премахни „{chip.label}“
              </button>
            ))}

            <button type="button" className="cta" onClick={onIzchisti}>
              Изчисти всички филтри
            </button>
          </div>
        </>
      )}

      {predlozheniya.length > 0 && (
        <section className="prazno__predlozheniya" aria-label="Продукти от категорията">
          <h3>Други от тази категория</h3>
          <div className="grid">
            {predlozheniya.map((karta) => (
              <ProduktovaKarta key={karta.id} karta={karta} />
            ))}
          </div>
        </section>
      )}
    </div>
  );
}
