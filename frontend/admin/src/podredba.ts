/**
 * Разменя два елемента и връща НОВ списък.
 *
 * Стои на едно място, защото го искат три екрана — галерията, вариантите и
 * съвместимостта — и защото при включен `noUncheckedIndexedAccess` кратката
 * размяна `[a[i], a[j]] = [a[j], a[i]]` не минава проверката на типовете:
 * индексът дава „или елемент, или нищо“. Проверката тук е една, вместо три
 * пъти изписано същото с удивителна.
 *
 * Излизане извън границите връща същия списък: бутонът „нагоре“ на първия ред
 * е забранен, но код, който разчита на забранен бутон, се чупи при първата
 * промяна на екрана.
 */
export function razmeni<T>(spisak: readonly T[], nomer: number, kam: number): T[] {
  const parvi = spisak[nomer];
  const vtori = spisak[kam];

  if (parvi === undefined || vtori === undefined) {
    return [...spisak];
  }

  const novi = [...spisak];

  novi[nomer] = vtori;
  novi[kam] = parvi;

  return novi;
}
