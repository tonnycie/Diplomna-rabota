import { ApiError } from './client';

/**
 * Грешките по полета от сървъра, с имена, каквито формата ги знае.
 *
 * ModelState ги връща с имената на свойствата на C# — тоест с главна буква
 * (`AltText`, `MetaTitle`), а полетата във формата са с малка. Без това
 * привеждане грешката пристига, но никое поле не се оцветява.
 */
export function greshkiPoPoleta(problem: unknown): Record<string, string> {
  if (!(problem instanceof ApiError) || !problem.errors) {
    return {};
  }

  const spisak: Record<string, string> = {};

  for (const [pole, sashtnosti] of Object.entries(problem.errors)) {
    const ime = pole.charAt(0).toLowerCase() + pole.slice(1);
    const parva = sashtnosti[0];

    if (parva) {
      spisak[ime] = parva;
    }
  }

  return spisak;
}

/**
 * Съобщение за човек от отказ на сървъра. `nyamaGo` е текстът за 404 —
 * различен е на всеки екран („такъв файл няма“, „такава категория няма“), а
 * общият текст на сървъра е твърде сух за екран, на който човекът току-що е
 * щракнал върху нещо.
 */
export function opishiGreshka(problem: unknown, nyamaGo?: string): string {
  if (!(problem instanceof ApiError)) {
    return 'Нещо се обърка. Опитай пак след малко.';
  }

  if (problem.status === 404 && nyamaGo) {
    return nyamaGo;
  }

  return problem.message;
}
