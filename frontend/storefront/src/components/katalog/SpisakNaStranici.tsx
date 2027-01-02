interface SpisakNaStraniciProps {
  stranica: number;
  stranici: number;
  adresNaStranica: (nomer: number) => string;
  className: string;

  /**
   * Колко номера около текущата да се виждат; другите стават „…“. Без него —
   * всички (каталогът: там страниците са малко, а „Зареди още“ върши работата).
   */
  prozorec?: number;

  /** Стрелките стоят и в двата края, неактивни (блогът, по макета). */
  vinagiStrelki?: boolean;
}

/**
 * Номерата на страниците като истински връзки `?page=n` (Р62) — общото на
 * каталога и на блога. Текущата е `aria-current="page"`, без връзка.
 */
export function SpisakNaStranici({
  stranica,
  stranici,
  adresNaStranica,
  className,
  prozorec,
  vinagiStrelki = false,
}: SpisakNaStraniciProps) {
  return (
    <ol className={className}>
      {stranica > 1 ? (
        <li>
          <a href={adresNaStranica(stranica - 1)} rel="prev" aria-label="Предишна страница">
            ‹
          </a>
        </li>
      ) : (
        vinagiStrelki && (
          <li>
            {/* Неактивната стрелка: текстът за екранния четец е вътре (на `span` `aria-label` не се чете). */}
            <span aria-disabled="true">
              <span aria-hidden="true">‹</span>
              <span className="sr">Предишна страница</span>
            </span>
          </li>
        )
      )}

      {nomera(stranica, stranici, prozorec).map((nomer, indeks) =>
        nomer === null ? (
          <li key={`prekasvane-${indeks}`} aria-hidden="true">
            <span className="prekasvane">…</span>
          </li>
        ) : (
          <li key={nomer}>
            {nomer === stranica ? (
              <span aria-current="page">{nomer}</span>
            ) : (
              <a href={adresNaStranica(nomer)} aria-label={`Страница ${nomer}`}>
                {nomer}
              </a>
            )}
          </li>
        ))}

      {stranica < stranici ? (
        <li>
          <a href={adresNaStranica(stranica + 1)} rel="next" aria-label="Следваща страница">
            ›
          </a>
        </li>
      ) : (
        vinagiStrelki && (
          <li>
            <span aria-disabled="true">
              <span aria-hidden="true">›</span>
              <span className="sr">Следваща страница</span>
            </span>
          </li>
        )
      )}
    </ol>
  );
}

/**
 * Номерата за показване: първата, последната и `prozorec` около текущата;
 * прекъсването е `null`. Прекъсване от една страница не се прави — по-добре
 * номерът, отколкото „…“ на мястото му.
 */
export function nomera(stranica: number, stranici: number, prozorec?: number): (number | null)[] {
  const vsichki = Array.from({ length: stranici }, (_, nomer) => nomer + 1);

  if (prozorec === undefined) {
    return vsichki;
  }

  const vidimi = vsichki.filter(
    (nomer) => nomer === 1 || nomer === stranici || Math.abs(nomer - stranica) <= prozorec,
  );
  const izhod: (number | null)[] = [];

  for (const nomer of vidimi) {
    const predishen = izhod[izhod.length - 1];

    if (typeof predishen === 'number' && nomer - predishen === 2) {
      izhod.push(predishen + 1);
    } else if (typeof predishen === 'number' && nomer - predishen > 2) {
      izhod.push(null);
    }

    izhod.push(nomer);
  }

  return izhod;
}
