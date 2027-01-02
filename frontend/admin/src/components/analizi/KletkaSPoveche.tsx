import type { ReactNode } from 'react';

/**
 * Клетка с първия елемент и „+2 повече“, което разгъва останалите на място —
 * категориите на продукта в „Продукти“ и продуктите на поръчката в
 * „Поръчки“. Кои редове са разгънати, пази страницата (`smeniRazgarnatite`).
 */
export function KletkaSPoveche<T>({
  elementi,
  klas,
  razgarnata,
  onRazgarni,
  pokazhi,
}: {
  elementi: readonly T[];
  klas: string;
  razgarnata: boolean;
  onRazgarni: () => void;
  /** Един елемент, с `key`. */
  pokazhi: (element: T, index: number) => ReactNode;
}) {
  const pokazani = razgarnata ? elementi : elementi.slice(0, 1);
  const oshte = elementi.length - 1;

  return (
    <div className={klas}>
      {pokazani.map(pokazhi)}

      {oshte > 0 && (
        <button type="button" className="anl-oshte" aria-expanded={razgarnata} onClick={onRazgarni}>
          {razgarnata ? 'По-малко' : `+${oshte} повече`}
        </button>
      )}
    </div>
  );
}

/** Разгъва реда, ако е свит, и го свива, ако е разгънат. */
export function smeniRazgarnatite(predi: string[], klyuch: string): string[] {
  return predi.includes(klyuch) ? predi.filter((drug) => drug !== klyuch) : [...predi, klyuch];
}
