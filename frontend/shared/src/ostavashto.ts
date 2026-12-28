/**
 * Оставащото време до даден момент (Р202). Едно за панела и за магазина.
 *
 * Не се пази и не идва от сървъра: след секунда вече е друго. Сървърът дава
 * края и своя час, а тук е само разликата. Чисти функции, без нито един import.
 */
export interface Ostavashto {
  dni: number;
  chasove: number;
  minuti: number;
  sekundi: number;
}

/**
 * С колко часовникът на сървъра е пред този на машината, в ms. Компютър със
 * сгрешен час инак би показал чуждо време и би „свършил“ промоцията по-рано.
 */
export function otmestvane(serverNow: string, poluchenoV: number): number {
  return new Date(serverNow).getTime() - poluchenoV;
}

/** `sega` е по часовника на сървъра. `null` значи, че краят е минал. */
export function ostavashto(kray: string, sega: number): Ostavashto | null {
  const razlika = new Date(kray).getTime() - sega;

  if (razlika < 0) {
    return null;
  }

  const vsichkoSekundi = Math.floor(razlika / 1000);

  return {
    dni: Math.floor(vsichkoSekundi / 86_400),
    chasove: Math.floor(vsichkoSekundi / 3_600) % 24,
    minuti: Math.floor(vsichkoSekundi / 60) % 60,
    sekundi: vsichkoSekundi % 60,
  };
}

/**
 * „Остават 4 дни, 10 ч.“. Двете най-едри мерки стигат; нулевата втора се
 * пропуска. Числото и мярката са с твърд интервал, за да не се делят на два реда.
 */
export function opishiOstavashto({ dni, chasove, minuti, sekundi }: Ostavashto): string {
  const den = dni === 1 ? 'ден' : 'дни';

  const [broy, parvo, vtoro] =
    dni > 0
      ? [dni, `${dni}\u00a0${den}`, chasove > 0 ? `, ${chasove}\u00a0ч.` : '']
      : chasove > 0
        ? [chasove, `${chasove}\u00a0ч.`, minuti > 0 ? ` ${minuti}\u00a0мин.` : '']
        : minuti > 0
          ? [minuti, `${minuti}\u00a0мин.`, sekundi > 0 ? ` ${sekundi}\u00a0сек.` : '']
          : [sekundi, `${sekundi}\u00a0сек.`, ''];

  return `${broy === 1 ? 'Остава' : 'Остават'} ${parvo}${vtoro}`;
}

const NAY_MNOGO = 3_600_000;

/**
 * След колко ms да се поиска новата цена: секунда след края на промоцията.
 * Таванът е един час, защото интервал над 24,8 дни се задейства веднага.
 * `false` значи, че няма какво да се чака.
 */
export function doNovataCena(
  saleEndsAt: string | null | undefined,
  clockOffset: number,
  mashina: number,
): number | false {
  if (!saleEndsAt) {
    return false;
  }

  const ostava = new Date(saleEndsAt).getTime() - (mashina + clockOffset);

  return Math.min(Math.max(ostava, 0) + 1000, NAY_MNOGO);
}
