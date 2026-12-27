import { useLayoutEffect, useRef } from 'react';

import { natisniTag, slozhiSnimka, slozhiVrazka, zatvoriVsichki } from '../tagoveVTekst';
import type { Pole, Sled, Tag } from '../tagoveVTekst';
import './PoleSTagove.css';

interface Butone {
  nadpis: string;
  podskazka: string;

  /** Без етикет бутонът слага всичко наведнъж и няма какво да затваря. */
  tag?: Tag;
  vid?: 'strong' | 'em' | 'link' | 'del';
  deystvie: (pole: Pole) => Sled;
}

function sTag(tag: Tag, nadpis: string, podskazka: string, vid?: Butone['vid']): Butone {
  return { nadpis, podskazka, tag, vid, deystvie: (pole) => natisniTag(pole, tag) };
}

/**
 * Надписите и редът са на образеца. Етикетите са тези, които сървърът пази в
 * описанието на файл (Р190): бутон за друг би слагал нещо, което записът маха.
 */
const BUTONI: Butone[] = [
  sTag('strong', 'b', 'Удебелен текст', 'strong'),
  sTag('em', 'i', 'Наклонен текст', 'em'),
  { nadpis: 'link', podskazka: 'Връзка', vid: 'link', deystvie: slozhiVrazka },
  sTag('blockquote', 'b-quote', 'Цитат'),
  sTag('del', 'del', 'Зачеркнат текст', 'del'),
  sTag('ins', 'ins', 'Добавен текст'),
  { nadpis: 'img', podskazka: 'Снимка', deystvie: slozhiSnimka },
  sTag('ul', 'ul', 'Списък с точки'),
  sTag('ol', 'ol', 'Номериран списък'),
  sTag('li', 'li', 'Ред от списък'),
  sTag('code', 'code', 'Код'),
  {
    nadpis: 'затваряне на таговете',
    podskazka: 'Затваря всички отворени тагове',
    deystvie: zatvoriVsichki,
  },
];

interface PoleSTagoveProps {
  id: string;
  value: string;
  onChange: (stoynost: string) => void;

  /** При екрана, а не тук: след запис сървърът ги е затворил и се нулират. */
  otvoreni: readonly Tag[];
  onOtvoreni: (otvoreni: readonly Tag[]) => void;

  maxLength: number;
  'aria-invalid'?: true | undefined;
  'aria-describedby'?: string | undefined;
}

/** Поле за HTML с бутони, които слагат етикет в самия текст. */
export function PoleSTagove({
  id,
  value,
  onChange,
  otvoreni,
  onOtvoreni,
  maxLength,
  'aria-invalid': nevalidno,
  'aria-describedby': opisanOt,
}: PoleSTagoveProps) {
  const poleRef = useRef<HTMLTextAreaElement>(null);
  const kursor = useRef<number | null>(null);

  // Курсорът се слага чак когато новият текст е в полето: зададен по-рано, той
  // отива в края му.
  useLayoutEffect(() => {
    if (kursor.current === null) {
      return;
    }

    poleRef.current?.focus();
    poleRef.current?.setSelectionRange(kursor.current, kursor.current);
    kursor.current = null;
  });

  function natisni(deystvie: Butone['deystvie']) {
    const pole = poleRef.current;

    if (!pole) {
      return;
    }

    const sled = deystvie({
      tekst: value,
      nachalo: pole.selectionStart,
      kray: pole.selectionEnd,
      otvoreni,
    });

    // „затваряне на таговете“ без отворени: нищо не се сменя, значи и не е
    // промяна по формата. Фокусът пак се връща в полето.
    if (sled.tekst === value) {
      pole.focus();
      return;
    }

    kursor.current = sled.kursor;
    onOtvoreni(sled.otvoreni);
    onChange(sled.tekst);
  }

  return (
    <div className="pole-tagove">
      <div className="pole-tagove__lenta" role="group" aria-label="Тагове за описанието">
        {BUTONI.map(({ nadpis, podskazka, tag, vid, deystvie }) => {
          const otvoren = tag !== undefined && otvoreni.includes(tag);

          return (
            <button
              key={nadpis}
              type="button"
              className={
                'pole-tagove__but'
                + (vid ? ` pole-tagove__but--${vid}` : '')
                + (otvoren ? ' pole-tagove__but--otvoren' : '')
              }
              title={otvoren ? `${podskazka}: затваряне` : podskazka}
              onClick={() => natisni(deystvie)}
            >
              {otvoren ? `/${nadpis}` : nadpis}
            </button>
          );
        })}
      </div>

      <textarea
        ref={poleRef}
        id={id}
        className="pole-tagove__tekst"
        rows={5}
        value={value}
        maxLength={maxLength}
        aria-invalid={nevalidno}
        aria-describedby={opisanOt}
        onChange={(event) => onChange(event.target.value)}
      />
    </div>
  );
}
