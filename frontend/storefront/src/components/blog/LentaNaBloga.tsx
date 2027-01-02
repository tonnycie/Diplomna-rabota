import { useState } from 'react';

import { adresNaBloga, BROY_PO_PODRAZBIRANE, kamKategoriya, kratkaData, useLentaNaBloga } from '../../api/blog';
import type { FiltriNaBloga, KategoriyaVLentata } from '../../api/blog';
import { IconChevron, IconSearch } from '../icons';

interface LentaNaBlogaProps {
  /** Горната част — търсене и категории; долната — „Най-нови“ (5.3). */
  chast: 'gore' | 'dolu';

  /**
   * Филтрите на списъка (5.3: „работят заедно“): търсенето пази категорията,
   * етикета и броя на страница, а категорията — търсенето и останалите. В
   * статията ги няма и връзките са обикновените.
   */
  filtri?: FiltriNaBloga;
}

/**
 * Лентата на блога — един компонент за списъка и за статията (5.3). Двете
 * части са отделни кутии, за да може страницата да сложи горната над статиите
 * на тесен екран, а „Най-нови“ — под тях, както в макета.
 */
export function LentaNaBloga({ chast, filtri }: LentaNaBlogaProps) {
  const lenta = useLentaNaBloga();

  if (chast === 'dolu') {
    const nay = lenta.data?.latest ?? [];

    return nay.length === 0 ? null : (
      <section className="blog-kutiya blog-lenta--dolu" aria-labelledby="blog-nay-novi">
        <h2 id="blog-nay-novi" className="blog-kutiya__zaglavie">
          Най-нови
        </h2>
        <ol className="blog-nay-novi">
          {nay.map((statiya) => (
            <li key={statiya.url}>
              <a href={statiya.url}>
                <span className="blog-nay-novi__ime">{statiya.title}</span>
                <time className="blog-nay-novi__data" dateTime={statiya.publishedAt}>
                  {kratkaData(statiya.publishedAt)}
                </time>
              </a>
            </li>
          ))}
        </ol>
      </section>
    );
  }

  return (
    <>
      <section className="blog-kutiya blog-lenta--tarsene" aria-labelledby="blog-tarsene">
        <h2 id="blog-tarsene" className="blog-kutiya__zaglavie">
          Търсене в блога
        </h2>
        {/* Форма с GET: адресът е `/blog?search=…` и работи и без JavaScript. */}
        <form className="blog-tarsene" method="get" action="/blog" role="search">
          <label className="sr" htmlFor="blog-tarsene-pole">
            Търси статия
          </label>
          <input id="blog-tarsene-pole" type="search" name="search" defaultValue={filtri?.search ?? ''} placeholder="Търси статия…" />
          {filtri?.kategoriya && <input type="hidden" name="kategoriya" value={filtri.kategoriya} />}
          {filtri?.etiket && <input type="hidden" name="etiket" value={filtri.etiket} />}
          {filtri && filtri.pageSize !== BROY_PO_PODRAZBIRANE && <input type="hidden" name="pageSize" value={filtri.pageSize} />}
          <button type="submit" aria-label="Търси">
            <IconSearch size={16} />
          </button>
        </form>
      </section>

      {(lenta.data?.categories.length ?? 0) > 0 && (
        <nav className="blog-kutiya blog-lenta--kategorii" aria-labelledby="blog-kategorii">
          <h2 id="blog-kategorii" className="blog-kutiya__zaglavie">
            Категории
          </h2>
          <Kategorii redove={lenta.data!.categories} filtri={filtri} />
        </nav>
      )}
    </>
  );
}

interface Klon {
  koren: KategoriyaVLentata;
  pod: KategoriyaVLentata[];
}

/** Редовете идват в реда на дървото: всеки корен е следван от наследниците си. */
function klonove(redove: KategoriyaVLentata[]): Klon[] {
  const izhod: Klon[] = [];

  for (const red of redove) {
    if (red.depth === 0 || izhod.length === 0) {
      izhod.push({ koren: red, pod: [] });
    } else {
      izhod[izhod.length - 1]!.pod.push(red);
    }
  }

  return izhod;
}

function Kategorii({ redove, filtri }: { redove: KategoriyaVLentata[]; filtri?: FiltriNaBloga }) {
  // Връзката пази другите филтри и почва от първа страница.
  const adres = (slug: string) => (filtri ? adresNaBloga({ ...filtri, kategoriya: slug, page: 1 }) : kamKategoriya(slug));

  return (
    <ul className="blog-kategorii">
      {klonove(redove).map((klon) => (
        <KlonNaKategoriya key={klon.koren.slug} klon={klon} aktivna={filtri?.kategoriya ?? ''} adres={adres} />
      ))}
    </ul>
  );
}

function KlonNaKategoriya({ klon, aktivna, adres }: { klon: Klon; aktivna: string; adres: (slug: string) => string }) {
  // Отворен е клонът с избраната категория: иначе тя би била скрита.
  const [otvoren, setOtvoren] = useState(
    () => klon.koren.slug === aktivna || klon.pod.some((red) => red.slug === aktivna),
  );
  const idNaPod = `blog-pod-${klon.koren.slug}`;

  return (
    <li>
      <div className="blog-kategorii__red">
        <a href={adres(klon.koren.slug)} aria-current={klon.koren.slug === aktivna ? 'page' : undefined}>
          <span>{klon.koren.name}</span>
          <span className="blog-kategorii__broy">{klon.koren.postsCount}</span>
        </a>
        {klon.pod.length > 0 && (
          <button
            type="button"
            aria-expanded={otvoren}
            aria-controls={idNaPod}
            aria-label={`${otvoren ? 'Скрий' : 'Покажи'} подкатегориите на „${klon.koren.name}“`}
            onClick={() => setOtvoren((sega) => !sega)}
          >
            <IconChevron size={14} />
          </button>
        )}
      </div>

      {klon.pod.length > 0 && (
        <ul id={idNaPod} className="blog-kategorii__pod" hidden={!otvoren}>
          {klon.pod.map((red) => (
            <li key={red.slug} style={{ paddingLeft: (red.depth - 1) * 14 }}>
              <a href={adres(red.slug)} aria-current={red.slug === aktivna ? 'page' : undefined}>
                <span>{red.name}</span>
                <span className="blog-kategorii__broy">{red.postsCount}</span>
              </a>
            </li>
          ))}
        </ul>
      )}
    </li>
  );
}
