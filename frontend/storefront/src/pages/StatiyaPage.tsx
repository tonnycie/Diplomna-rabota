import { useEffect, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import '@shared/styles/tekst-html.css';
import '@shared/styles/statiya.css';
import { IMENA_NA_SAYTOVE, razberiVideo } from '@shared/video';

import type { Adres } from '../adres';
import { ApiError } from '../api/client';
import {
  dalgaData,
  initsiali,
  kamEtiket,
  kamKategoriya,
  komentari,
  kratkaData,
  minuti,
  useStatiya,
} from '../api/blog';
import type { RedOtSadarzhanieto, Statiya } from '../api/blog';
import { KartaNaStatiya } from '../components/blog/KartaNaStatiya';
import { Komentari } from '../components/blog/Komentari';
import { LentaNaBloga } from '../components/blog/LentaNaBloga';
import './Blog.css';

/**
 * `/blog/{slug}` (задача „Блог“, 5.3). Текстът е готовият HTML от сървъра —
 * същият, който рисува и сървърната страница (1.4); тук се добавя само
 * видеото при цъкане.
 */
export function StatiyaPage({ adres }: { adres: Adres }) {
  const slug = slugOtPat(adres.path);
  const { data, error, isPending } = useStatiya(slug ?? '');

  if (error || slug === null) {
    const svalena = error instanceof ApiError && error.status === 410;
    const nyama = slug === null || (error instanceof ApiError && error.status === 404);

    return (
      <main className="wrap statiya statiya--otkaz" id="sadarzhanie">
        <h1>{svalena ? 'Тази статия вече я няма' : nyama ? 'Няма такава статия' : 'Статията не се зареди'}</h1>
        <p>
          {svalena
            ? 'Свалихме я от блога. Другите статии са на мястото си.'
            : nyama
              ? 'Може адресът да е сгрешен или статията да е преместена.'
              : 'Опитай пак след малко.'}
        </p>
        <p>
          <a href="/blog">Към блога</a>
        </p>
      </main>
    );
  }

  if (!data) {
    return (
      <main className="wrap statiya" id="sadarzhanie">
        <p className="blog-zarezhda">{isPending ? 'Зарежда…' : ''}</p>
      </main>
    );
  }

  return <Stranica statiya={data} slug={slug} />;
}

/** Краткото име от адреса; `null` при счупен `%` в него (такава статия няма). */
function slugOtPat(pat: string): string | null {
  try {
    return decodeURIComponent(pat.slice('/blog/'.length).replace(/\/+$/, ''));
  } catch {
    return null;
  }
}

function Stranica({ statiya, slug }: { statiya: Statiya; slug: string }) {
  const adres = `${window.location.origin}${statiya.url}`;
  const kategoriya = statiya.categories[0];

  // „Широк“ шаблон: една колона, без лентата — `LentaNaBloga` не се рисува и
  // заявка към `/api/blog/sidebar` не тръгва. Стандартният е както преди.
  const shiroka = statiya.template === 'Wide';

  return (
    <>
      <div className={shiroka ? 'wrap statiya-glava statiya-glava--shiroka' : 'wrap statiya-glava'}>
        <nav aria-label="Навигационна пътека">
          <ol className="trohi">
            <li>
              <a href="/">Начало</a>
            </li>
            <li>
              <a href="/blog">Блог</a>
            </li>
            {kategoriya && (
              <li>
                <a href={kamKategoriya(kategoriya.slug)}>{kategoriya.name}</a>
              </li>
            )}
            <li>
              <span aria-current="page">{statiya.title}</span>
            </li>
          </ol>
        </nav>

        {kategoriya && (
          <a className="statiya-glava__rubrika" href={kamKategoriya(kategoriya.slug)}>
            {kategoriya.name}
          </a>
        )}

        <h1 className="statiya-glava__zaglavie">{statiya.title}</h1>

        <div className="statiya-glava__avtor">
          <span className="statiya-krag" aria-hidden="true">
            {initsiali(statiya.authorName)}
          </span>
          <span>
            От <b>{statiya.authorName}</b>
          </span>
          {statiya.publishedAt && (
            <>
              <span className="statiya-glava__tochka" aria-hidden="true">
                ·
              </span>
              <time dateTime={statiya.publishedAt}>{dalgaData(statiya.publishedAt)}</time>
            </>
          )}
          <span className="statiya-glava__tochka" aria-hidden="true">
            ·
          </span>
          <span>{minuti(statiya.readingMinutes)}</span>
          {/* При затворена дискусия без коментари частта я няма — и връзката към нея. */}
          {((statiya.commentsEnabled && statiya.isPublished) || statiya.commentsCount > 0) && (
            <>
              <span className="statiya-glava__tochka" aria-hidden="true">
                ·
              </span>
              <a href="#komentari">{komentari(statiya.commentsCount)}</a>
            </>
          )}

          <SpodeliGore adres={adres} zaglavie={statiya.title} />
        </div>
      </div>

      <main
        className={shiroka ? 'wrap blog-izgled blog-izgled--statiya blog-izgled--shiroka' : 'wrap blog-izgled blog-izgled--statiya'}
        id="sadarzhanie"
      >
        <article className="blog-izgled__glavno statiya">
          {statiya.image && (
            <figure className="statiya__snimka">
              <img src={`/media/${statiya.image.id}/gallery`} alt={statiya.image.alt ?? ''} width={800} height={450} />
              {statiya.image.caption && <figcaption>{statiya.image.caption}</figcaption>}
            </figure>
          )}

          {statiya.contents.length >= 3 && <Sadarzhanie redove={statiya.contents} />}

          <Tekst html={statiya.contentHtml} />

          <footer className="statiya-meta">
            <p className="statiya-meta__red">
              {statiya.publishedAt && (
                <span>
                  Публикувана <b>{kratkaData(statiya.publishedAt)}</b>
                </span>
              )}
              {statiya.updatedAt && (
                <span>
                  Обновена <b>{kratkaData(statiya.updatedAt)}</b>
                </span>
              )}
              <span>
                От <b>{statiya.authorName}</b>
              </span>
            </p>

            {statiya.categories.length > 0 && (
              <Cheta nadpis={statiya.categories.length === 1 ? 'Категория:' : 'Категории:'}>
                {statiya.categories.map((red) => (
                  <a key={red.slug} className="statiya-chip" href={kamKategoriya(red.slug)}>
                    {red.name}
                  </a>
                ))}
              </Cheta>
            )}

            {statiya.tags.length > 0 && (
              <Cheta nadpis="Теми:">
                {statiya.tags.map((red) => (
                  <a key={red.slug} className="statiya-chip statiya-chip--tema" href={kamEtiket(red.slug)}>
                    {red.name}
                  </a>
                ))}
              </Cheta>
            )}
          </footer>

          <Spodeli adres={adres} zaglavie={statiya.title} />

          {/* Пише се само под публикувана (6.1): черновата се отваря за преглед, но там никой не коментира. */}
          <Komentari slug={slug} broy={statiya.commentsCount} razresheni={statiya.commentsEnabled && statiya.isPublished} />

          {statiya.related.length > 0 && (
            <section className="statiya-svarzani" aria-labelledby="statiya-svarzani">
              <h2 id="statiya-svarzani">Свързани статии</h2>
              <p className="statiya-svarzani__pod">От същите категории.</p>
              <div className="statiya-svarzani__karti">
                {statiya.related.map((karta) => (
                  <KartaNaStatiya key={karta.url} karta={karta} vid="svarzana" />
                ))}
              </div>
            </section>
          )}
        </article>

        {!shiroka && (
          <>
            <aside className="blog-izgled__gore" aria-label="Блогът">
              <LentaNaBloga chast="gore" />
            </aside>

            <aside className="blog-izgled__dolu" aria-label="Най-нови статии">
              <LentaNaBloga chast="dolu" />
            </aside>
          </>
        )}
      </main>
    </>
  );
}

function Cheta({ nadpis, children }: { nadpis: string; children: ReactNode }) {
  return (
    <div className="statiya-meta__red">
      <span>{nadpis}</span>
      <span className="statiya-chipove">{children}</span>
    </div>
  );
}

/** „Съдържание на статията“ (5.3): `<details open>`, заглавие 3 — под предишното 2. */
function Sadarzhanie({ redove }: { redove: RedOtSadarzhanieto[] }) {
  const klonove: { glaven: RedOtSadarzhanieto; pod: RedOtSadarzhanieto[] }[] = [];

  for (const red of redove) {
    const posleden = klonove[klonove.length - 1];

    if (red.level === 3 && posleden) {
      posleden.pod.push(red);
    } else {
      klonove.push({ glaven: red, pod: [] });
    }
  }

  return (
    <details className="statiya-sadarzhanie" open>
      <summary>Съдържание на статията</summary>
      <ol>
        {klonove.map(({ glaven, pod }) => (
          <li key={glaven.id}>
            <a href={`#${glaven.id}`}>{glaven.text}</a>
            {pod.length > 0 && (
              <ol>
                {pod.map((red) => (
                  <li key={red.id}>
                    <a href={`#${red.id}`}>{red.text}</a>
                  </li>
                ))}
              </ol>
            )}
          </li>
        ))}
      </ol>
    </details>
  );
}

/**
 * Текстът. Видеото (решение 8): цъкането сменя плочката с плейъра; дотогава
 * към YouTube и Vimeo не тръгва нито една заявка, и за картинка. Без
 * JavaScript връзката води направо в сайта на видеото.
 */
function Tekst({ html }: { html: string }) {
  const ref = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const kutiya = ref.current;

    if (!kutiya) {
      return;
    }

    function klik(event: MouseEvent) {
      const vrazka = (event.target as Element | null)?.closest<HTMLAnchorElement>('a.video__pusni');
      const figura = vrazka?.closest('figure.video');
      const igrach = igrachZa(figura?.getAttribute('data-video') ?? null);

      if (!vrazka || !figura || !igrach) {
        return;
      }

      event.preventDefault();

      const nadpis = figura.querySelector('figcaption')?.textContent?.trim();
      const ramka = document.createElement('iframe');

      ramka.src = igrach.adres;
      ramka.title = nadpis ? `${nadpis} — видео от ${igrach.sayt}` : `Видео от ${igrach.sayt}`;
      ramka.allow = 'autoplay; fullscreen; picture-in-picture';
      ramka.setAttribute('allowfullscreen', '');
      vrazka.replaceWith(ramka);
      ramka.focus();
    }

    kutiya.addEventListener('click', klik);

    return () => kutiya.removeEventListener('click', klik);
  }, [html]);

  return <div ref={ref} className="tekst-html statiya__tekst" dangerouslySetInnerHTML={{ __html: html }} />;
}

/** Адресът на плейъра по `data-video` (1.3) — правилото е общото от `@shared/video`. */
export function igrachZa(video: string | null): { adres: string; sayt: string } | null {
  const razbrano = razberiVideo(video);

  if (!razbrano) {
    return null;
  }

  return {
    adres: razbrano.sayt === 'youtube'
      ? `https://www.youtube-nocookie.com/embed/${razbrano.id}?autoplay=1`
      : `https://player.vimeo.com/video/${razbrano.id}?autoplay=1&dnt=1`,
    sayt: IMENA_NA_SAYTOVE[razbrano.sayt],
  };
}

function vrazkiZaSpodelyane(adres: string, zaglavie: string) {
  const a = encodeURIComponent(adres);
  const z = encodeURIComponent(zaglavie);

  return {
    facebook: `https://www.facebook.com/sharer/sharer.php?u=${a}`,
    linkedin: `https://www.linkedin.com/sharing/share-offsite/?url=${a}`,
    viber: `viber://forward?text=${z}%20${a}`,
    imeyl: `mailto:?subject=${z}&body=${a}`,
  };
}

function useKopirane(adres: string) {
  const [saobshtenie, setSaobshtenie] = useState('');

  async function kopiray() {
    try {
      await navigator.clipboard.writeText(adres);
      setSaobshtenie('Връзката е копирана.');
    } catch {
      setSaobshtenie('Не стана: копирай адреса от лентата на браузъра.');
    }
  }

  return { saobshtenie, kopiray };
}

/** Малките кръгчета до автора, както в макета. Обикновени връзки, без чужд скрипт. */
function SpodeliGore({ adres, zaglavie }: { adres: string; zaglavie: string }) {
  const vrazki = vrazkiZaSpodelyane(adres, zaglavie);
  const { saobshtenie, kopiray } = useKopirane(adres);

  return (
    <span className="statiya-spodeli-gore">
      <span>Сподели:</span>
      <a className="statiya-krag-but" href={vrazki.facebook} target="_blank" rel="nofollow noopener" aria-label="Сподели във Facebook">
        f
      </a>
      <a className="statiya-krag-but" href={vrazki.linkedin} target="_blank" rel="nofollow noopener" aria-label="Сподели в LinkedIn">
        in
      </a>
      <button type="button" className="statiya-krag-but" aria-label="Копирай връзката" onClick={() => void kopiray()}>
        <IkonaVrazka />
      </button>
      <span className="sr" role="status">
        {saobshtenie}
      </span>
    </span>
  );
}

/** „Сподели статията“ (5.3): Facebook, LinkedIn, Viber, имейл и „Копирай връзката“. */
function Spodeli({ adres, zaglavie }: { adres: string; zaglavie: string }) {
  const vrazki = vrazkiZaSpodelyane(adres, zaglavie);
  const { saobshtenie, kopiray } = useKopirane(adres);

  return (
    <section className="statiya-spodeli" aria-labelledby="statiya-spodeli">
      <h2 id="statiya-spodeli" className="statiya-spodeli__zaglavie">
        Сподели статията
      </h2>
      <div className="statiya-spodeli__vrazki">
        <a href={vrazki.facebook} target="_blank" rel="nofollow noopener">
          Facebook
        </a>
        <a href={vrazki.linkedin} target="_blank" rel="nofollow noopener">
          LinkedIn
        </a>
        <a href={vrazki.viber} rel="nofollow">
          Viber
        </a>
        <a href={vrazki.imeyl}>Имейл</a>
        <button type="button" onClick={() => void kopiray()}>
          <IkonaVrazka />
          Копирай връзката
        </button>
      </div>
      <p className="statiya-spodeli__saobshtenie" role="status">
        {saobshtenie}
      </p>
    </section>
  );
}

function IkonaVrazka() {
  return (
    <svg aria-hidden="true" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <path d="M10 13a5 5 0 0 0 7.5.5l3-3a5 5 0 0 0-7-7l-1.7 1.7" />
      <path d="M14 11a5 5 0 0 0-7.5-.5l-3 3a5 5 0 0 0 7 7l1.7-1.7" />
    </svg>
  );
}
