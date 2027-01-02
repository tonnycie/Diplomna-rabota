import { useId, useState } from 'react';
import type { FormEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';

import { initsiali, kratkaData, NAY_MNOGO_ZNAKA, napishiKomentar, useKomentari } from '../../api/blog';
import type { OtgovorNaKomentar } from '../../api/blog';
import { ApiError } from '../../api/client';
import { useSiteSettings } from '../../api/settings';
import { useVhodat } from '../../auth/Vhodat';

interface KomentariProps {
  slug: string;
  broy: number;
  razresheni: boolean;
}

/**
 * Коментарите под статията (задача „Блог“, 6.2). Пише само влязъл човек и всеки
 * коментар чака преглед (решение 12); текстът се показва като текст — React го
 * екранира, а новите редове остават.
 */
export function Komentari({ slug, broy, razresheni }: KomentariProps) {
  const spisak = useKomentari(slug);
  const stranici = spisak.data?.pages ?? [];
  const redove = stranici.flatMap((stranica) => stranica.items);
  const obshto = stranici[0]?.total ?? 0;
  const [otgovorNa, setOtgovorNa] = useState<string | null>(null);

  // Изключена дискусия без стари коментари: частта я няма (6.2).
  if (!razresheni && spisak.isSuccess && obshto === 0) {
    return null;
  }

  return (
    <section className="statiya-komentari" id="komentari" aria-labelledby="statiya-komentari">
      <div className="statiya-komentari__glava">
        <h2 id="statiya-komentari">Коментари ({broy})</h2>
      </div>

      <p className="komentari-belezhka">Коментарите се показват, след като ги прегледаме.</p>

      {razresheni ? (
        <details className="komentari-forma">
          <summary>
            <span aria-hidden="true">+</span> <b>Напиши коментар или въпрос</b>
          </summary>
          <div className="komentari-forma__tyalo">
            <Forma slug={slug} roditel={null} />
          </div>
        </details>
      ) : (
        <p className="komentari-zatvoreni">Коментарите към тази статия са затворени.</p>
      )}

      {razresheni && spisak.isSuccess && obshto === 0 && (
        <p className="komentari-prazno">Още няма коментари. Задай първия въпрос.</p>
      )}

      {spisak.isError && <p className="komentari-prazno">Коментарите не се заредиха. Опитай пак след малко.</p>}

      {redove.length > 0 && (
        <ol className="komentari-spisak">
          {redove.map((komentar) => (
            <li key={komentar.id} className="komentar">
              <Red red={komentar} />

              {razresheni && (
                <div className="komentar__deystviya">
                  <button
                    type="button"
                    aria-expanded={otgovorNa === komentar.id}
                    onClick={() => setOtgovorNa((sega) => (sega === komentar.id ? null : komentar.id))}
                  >
                    Отговори
                  </button>
                </div>
              )}

              {(komentar.replies.length > 0 || otgovorNa === komentar.id) && (
                <ol className="komentar__otgovori">
                  {komentar.replies.map((otgovor) => (
                    <li key={otgovor.id} className="komentar komentar--otgovor">
                      <Red red={otgovor} />
                    </li>
                  ))}
                  {otgovorNa === komentar.id && (
                    <li className="komentar komentar--forma">
                      <Forma slug={slug} roditel={komentar.id} onOtkaz={() => setOtgovorNa(null)} />
                    </li>
                  )}
                </ol>
              )}
            </li>
          ))}
        </ol>
      )}

      {spisak.hasNextPage && (
        <button
          type="button"
          className="komentari-oshte"
          disabled={spisak.isFetchingNextPage}
          onClick={() => void spisak.fetchNextPage()}
        >
          {spisak.isFetchingNextPage ? 'Зарежда…' : 'Покажи още'}
        </button>
      )}
    </section>
  );
}

function Red({ red }: { red: OtgovorNaKomentar }) {
  const sayt = useSiteSettings();
  const magazin = sayt.data?.name ?? 'Перо';

  return (
    <div className="komentar__red">
      <span className={`komentar__krag${red.isShop ? ' komentar__krag--magazin' : ''}`} aria-hidden="true">
        {initsiali(red.isShop ? magazin : red.authorName)}
      </span>
      <div className="komentar__sadarzhanie">
        <p className="komentar__koy">
          <b>{red.authorName}</b>
          {/* Знакът е отделен елемент, по `isShop`: клиент с име „Перо“ не минава за магазина. */}
          {red.isShop && <span className="komentar__znak">{magazin}</span>}
          <time dateTime={red.createdAt}>{kratkaData(red.createdAt)}</time>
        </p>
        <p className="komentar__tekst">{red.body}</p>
      </div>
    </div>
  );
}

interface FormaProps {
  slug: string;
  roditel: string | null;
  onOtkaz?: () => void;
}

/** Формата: коментар или отговор. При отказ написаното остава (6.2). */
function Forma({ slug, roditel, onOtkaz }: FormaProps) {
  const { sastoyanie, potrebitel } = useVhodat();
  const kesh = useQueryClient();
  const id = useId();
  const [tekst, setTekst] = useState('');
  const [ime, setIme] = useState('');
  const [prashta, setPrashta] = useState(false);
  const [blagodarim, setBlagodarim] = useState(false);
  const [greshki, setGreshki] = useState<{ body?: string; name?: string; obshto?: string }>({});

  // Докато входът се изяснява, не пише нито едното, нито другото (6.2).
  if (sastoyanie === 'zarezhda') {
    return null;
  }

  if (sastoyanie === 'izlyazal' || !potrebitel) {
    return (
      <p className="komentari-vhod">
        <a href={`/vhod?nakade=${encodeURIComponent(`/blog/${slug}`)}`}>Влез в профила си</a>, за да коментираш.
      </p>
    );
  }

  const bezIme = !potrebitel.firstName?.trim();

  async function izprati(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (prashta) {
      return;
    }

    setPrashta(true);
    setBlagodarim(false);
    setGreshki({});

    try {
      await napishiKomentar(slug, { body: tekst, parentId: roditel, name: bezIme ? ime : null });
      setTekst('');
      setBlagodarim(true);
      await kesh.invalidateQueries({ queryKey: ['blog', 'komentari', slug] });
    } catch (greshka) {
      const poPole = greshka instanceof ApiError ? greshka.errors : undefined;
      const saobshtenie =
        greshka instanceof ApiError && greshka.status === 429
          ? 'Много коментари за кратко време. Опитай пак след няколко минути.'
          : greshka instanceof Error
            ? greshka.message
            : 'Нещо се обърка. Опитай пак.';

      setGreshki({
        body: poPole?.['body']?.[0],
        name: poPole?.['name']?.[0],
        obshto: poPole?.['body'] || poPole?.['name'] ? undefined : saobshtenie,
      });
    } finally {
      setPrashta(false);
    }
  }

  return (
    <form className="komentari-pole" onSubmit={(event) => void izprati(event)} noValidate>
      {bezIme && (
        <div className="komentari-pole__red">
          <label htmlFor={`${id}-ime`}>Име, което ще се вижда</label>
          <input
            id={`${id}-ime`}
            value={ime}
            maxLength={60}
            autoComplete="name"
            aria-invalid={greshki.name ? true : undefined}
            aria-describedby={greshki.name ? `${id}-ime-greshka` : undefined}
            onChange={(event) => setIme(event.target.value)}
          />
          {greshki.name && (
            <p className="komentari-pole__greshka" id={`${id}-ime-greshka`}>
              {greshki.name}
            </p>
          )}
        </div>
      )}

      <div className="komentari-pole__red">
        <label htmlFor={`${id}-tekst`}>{roditel ? 'Отговор' : 'Коментар'}</label>
        <textarea
          id={`${id}-tekst`}
          value={tekst}
          maxLength={NAY_MNOGO_ZNAKA}
          rows={5}
          aria-invalid={greshki.body ? true : undefined}
          aria-describedby={`${id}-broyach${greshki.body ? ` ${id}-tekst-greshka` : ''}`}
          onChange={(event) => {
            setTekst(event.target.value);
            setBlagodarim(false);
          }}
        />
        <p className="komentari-pole__broyach" id={`${id}-broyach`}>
          {tekst.length} / {NAY_MNOGO_ZNAKA}
        </p>
        {greshki.body && (
          <p className="komentari-pole__greshka" id={`${id}-tekst-greshka`}>
            {greshki.body}
          </p>
        )}
      </div>

      <div className="komentari-pole__butoni">
        <button type="submit" className="komentari-pole__izprati" disabled={prashta}>
          {prashta ? 'Изпраща…' : 'Изпрати'}
        </button>
        {onOtkaz && (
          <button type="button" className="komentari-pole__otkaz" onClick={onOtkaz}>
            Отказ
          </button>
        )}
      </div>

      <p className="komentari-pole__saobshtenie" role="status">
        {blagodarim ? 'Благодарим! Коментарът ще се появи, след като го прегледаме.' : ''}
      </p>
      {greshki.obshto && (
        <p className="komentari-pole__greshka" role="alert">
          {greshki.obshto}
        </p>
      )}
    </form>
  );
}
