import { ApiError } from '../../api/client';

import '../templates/FormPage.css';
import './Analizi.css';

/** Текстът на сървъра, ако е отказ; иначе подразбирането на страницата. */
export function greshkaVTekst(greshka: unknown, podrazbirane: string): string {
  return greshka instanceof ApiError ? greshka.message : podrazbirane;
}

/** Отказ за самия избор (`report.…`): бъдещ ден в изпратена връзка, над 10 години. */
export function eOtkazZaIzbora(greshka: unknown): boolean {
  return greshka instanceof ApiError && (greshka.code?.startsWith('report.') ?? false);
}

/**
 * Съобщението за грешка в „Анализи“ с изхода си: „Опитай пак“, а при отказ за
 * самия избор — „Покажи „Този месец““. Без отговор от сървъра полето за
 * период няма „днес“ и не се отваря, затова изходът е тук.
 */
export function GreshkaNaSpravka({
  tekst,
  onPak,
  onPodrazbirane,
}: {
  tekst: string;
  onPak: () => void;
  onPodrazbirane?: () => void;
}) {
  return (
    <div className="anl-greshka" role="alert">
      <span>{tekst}</span>
      {onPodrazbirane ? (
        <button type="button" className="forma__but" onClick={onPodrazbirane}>
          Покажи „Този месец“
        </button>
      ) : (
        <button type="button" className="forma__but" onClick={onPak}>
          Опитай пак
        </button>
      )}
    </div>
  );
}
