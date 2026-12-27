/**
 * Бутоните над описанието на файл: какво става с текста при всеки от тях.
 *
 * Чисти функции, без нито един import, за да се проверяват самостоятелно.
 */

/** Етикетите, които се отварят и затварят. `link` и `img` са отделно. */
export type Tag =
  | 'strong'
  | 'em'
  | 'blockquote'
  | 'del'
  | 'ins'
  | 'ul'
  | 'ol'
  | 'li'
  | 'code';

/** Какво има в полето, преди да се натисне бутонът. */
export interface Pole {
  tekst: string;
  nachalo: number;
  kray: number;

  /** Отворените с бутон и още незатворени, в реда на отварянето. */
  otvoreni: readonly Tag[];
}

export interface Sled {
  tekst: string;
  kursor: number;
  otvoreni: readonly Tag[];
}

const SPISATSI: readonly Tag[] = ['ul', 'ol'];

/** Етикетите на списъка започват на нов ред, освен ако вече са на такъв. */
function novRed(predi: string): string {
  return predi === '' || predi.endsWith('\n') ? '' : '\n';
}

function otvaryasht(tag: Tag, predi: string): string {
  return `${SPISATSI.includes(tag) || tag === 'li' ? novRed(predi) : ''}<${tag}>`;
}

function zatvaryasht(tag: Tag, predi: string): string {
  return `${SPISATSI.includes(tag) ? novRed(predi) : ''}</${tag}>`;
}

/** Затваря подадените, последният първи, на мястото `kade`. */
function zatvori(pole: Pole, kade: number, tagove: readonly Tag[]): Sled {
  let predi = pole.tekst.slice(0, kade);

  for (const tag of [...tagove].reverse()) {
    predi += zatvaryasht(tag, predi);
  }

  return {
    tekst: predi + pole.tekst.slice(kade),
    kursor: predi.length,
    otvoreni: pole.otvoreni.slice(0, pole.otvoreni.length - tagove.length),
  };
}

/**
 * С избран текст етикетът го огражда. Без избран първото натискане отваря, а
 * второто затваря.
 */
export function natisniTag(pole: Pole, tag: Tag): Sled {
  const predi = pole.tekst.slice(0, pole.nachalo);
  const izbrano = pole.tekst.slice(pole.nachalo, pole.kray);

  if (izbrano !== '') {
    // Съдържанието на списъка също е на свой ред, а не залепено за етикета му.
    const nachalo = predi + otvaryasht(tag, predi) + (SPISATSI.includes(tag) ? '\n' : '');
    const ogradeno = nachalo + izbrano + zatvaryasht(tag, izbrano);

    return {
      tekst: ogradeno + pole.tekst.slice(pole.kray),
      kursor: ogradeno.length,
      otvoreni: pole.otvoreni,
    };
  }

  const mestoto = pole.otvoreni.indexOf(tag);

  // Отворените след него са вътре в него и се затварят преди него: иначе
  // етикетите се преплитат.
  if (mestoto >= 0) {
    return zatvori(pole, pole.nachalo, pole.otvoreni.slice(mestoto));
  }

  const sled = predi + otvaryasht(tag, predi);

  return {
    tekst: sled + pole.tekst.slice(pole.kray),
    kursor: sled.length,
    otvoreni: [...pole.otvoreni, tag],
  };
}

/** „затваряне на таговете“. Избраният текст остава, затварящите са след него. */
export function zatvoriVsichki(pole: Pole): Sled {
  return zatvori(pole, pole.kray, pole.otvoreni);
}

const VRAZKA = '<a href="https://';

/** Връзка около избраното, с курсор в адреса. */
export function slozhiVrazka(pole: Pole): Sled {
  const predi = pole.tekst.slice(0, pole.nachalo) + VRAZKA;
  const izbrano = pole.tekst.slice(pole.nachalo, pole.kray);

  return {
    tekst: `${predi}">${izbrano}</a>${pole.tekst.slice(pole.kray)}`,
    kursor: predi.length,
    otvoreni: pole.otvoreni,
  };
}

const SNIMKA = '<img src="';

/**
 * Снимка, с курсор в адреса. Няма съдържание и не може да огради избраното,
 * затова застава след него, вместо да го изтрие.
 */
export function slozhiSnimka(pole: Pole): Sled {
  const predi = pole.tekst.slice(0, pole.kray) + SNIMKA;

  return {
    tekst: `${predi}" alt="" />${pole.tekst.slice(pole.kray)}`,
    kursor: predi.length,
    otvoreni: pole.otvoreni,
  };
}
