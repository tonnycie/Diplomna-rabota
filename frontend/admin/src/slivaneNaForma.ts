/**
 * Сливане на отворена форма с нов запис от сървъра (Д20).
 *
 * Записът на екрана се презарежда и без човекът да е искал: първа снимка,
 * „Скрий“ или промяна във „Варианти“ сменят продукта. Заместена цялата, формата
 * губи написаното, без да каже. Затова всяко поле се решава само за себе си.
 *
 * Чисти функции, без нито един import, за да се проверяват самостоятелно.
 */

/**
 * Масивът във форма е набор от отметки: сървърът го връща в свой ред, а махната
 * и пак сложена отметка отива накрая. Редът не е промяна.
 */
function ednakvi(edno: unknown, drugo: unknown): boolean {
  if (Array.isArray(edno) && Array.isArray(drugo)) {
    return edno.length === drugo.length && edno.every((chast) => drugo.includes(chast));
  }

  return edno === drugo;
}

function poletataNa<T extends object>(forma: T): (keyof T)[] {
  return Object.keys(forma) as (keyof T)[];
}

/**
 * Непипнатото поле взима новото, написаното остава. `osnova` е онова, спрямо
 * което се познава написаното: последният приет запис, а след запис — точно
 * изпратените стойности.
 *
 * Второ извикване със същите нови стойности не променя резултата: в разработка
 * `StrictMode` пуска ефектите два пъти.
 */
export function sley<T extends object>(osnova: T, segashni: T, novi: T): T {
  const rezultat = { ...novi };

  for (const pole of poletataNa(novi)) {
    if (!ednakvi(segashni[pole], osnova[pole])) {
      rezultat[pole] = segashni[pole];
    }
  }

  return rezultat;
}

/** Със същото сравнение като сливането, за да не си противоречат. */
export function imaPromeni<T extends object>(osnova: T, segashni: T): boolean {
  return poletataNa(osnova).some((pole) => !ednakvi(segashni[pole], osnova[pole]));
}
