import type { Adres } from '../adres';
import { ApiError } from '../api/client';
import { adresNaBloga, BROY_NA_STRANICA, filtriOtAdresa, statii, useStatii } from '../api/blog';
import { KartaNaStatiya } from '../components/blog/KartaNaStatiya';
import { LentaNaBloga } from '../components/blog/LentaNaBloga';
import { SpisakNaStranici } from '../components/katalog/SpisakNaStranici';
import './Blog.css';

/** Уводът под „Блог“ (5.3) — същият като `BlogText.Intro` на сървъра. */
const UVOD =
  'Ръководства за избор, грижа за перото и сравнения между моделите. Кратки статии, които помагат да избереш веднъж и правилно.';

/**
 * `/blog` (задача „Блог“, 5.3): трохи, H1 с увода, „Показани 1–6 от 96 статии“,
 * решетка по 3, номерирани страници и „Покажи на страница: 6 · 12 · 24“; вдясно
 * лентата. Страниците, филтрите и търсенето са истински връзки и форма с GET —
 * работят заедно и без JavaScript (сървърът рисува същото).
 */
export function BlogPage({ adres }: { adres: Adres }) {
  const filtri = filtriOtAdresa(adres.search);
  const { data, error, isPending } = useStatii(filtri);
  const filtriran = Boolean(filtri.search || filtri.kategoriya || filtri.etiket);

  const ot = data && data.items.length > 0 ? (data.page - 1) * data.pageSize + 1 : 0;
  const do_ = data ? Math.min(data.page * data.pageSize, data.total) : 0;

  return (
    <>
      <div className="wrap blog-glava">
        <nav aria-label="Навигационна пътека">
          <ol className="trohi">
            <li>
              <a href="/">Начало</a>
            </li>
            <li>
              <span aria-current="page">Блог</span>
            </li>
          </ol>
        </nav>

        <div className="blog-glava__tekst">
          <h1>Блог</h1>
          <p>{UVOD}</p>
        </div>
      </div>

      <main className="wrap blog-izgled blog-izgled--spisak" id="sadarzhanie">
        <div className="blog-izgled__gore">
          <LentaNaBloga chast="gore" filtri={filtri} />
        </div>

        <div className="blog-izgled__glavno">
          {error ? (
            <div className="blog-prazno" role="alert">
              <p>
                {error instanceof ApiError && error.status === 400
                  ? 'Статиите на страница са 6, 12 или 24.'
                  : 'Статиите не се заредиха. Опитай пак след малко.'}
              </p>
              <a href="/blog">Всички статии</a>
            </div>
          ) : !data ? (
            <p className="blog-zarezhda">{isPending ? 'Зарежда…' : ''}</p>
          ) : data.total === 0 ? (
            <div className="blog-prazno" role="status">
              <p>{filtriran ? 'Няма такива статии.' : 'Още няма статии.'}</p>
              {filtriran && <a href="/blog">Всички статии</a>}
            </div>
          ) : (
            <>
              <div className="blog-lenta-broy">
                <p role="status">
                  Показани{' '}
                  <strong>
                    {ot}–{do_}
                  </strong>{' '}
                  от{' '}
                  <strong>
                    {data.total} {statii(data.total)}
                  </strong>
                </p>
                {filtriran && (
                  <a className="blog-lenta-broy__vsichki" href="/blog">
                    Всички статии
                  </a>
                )}
              </div>

              <h2 className="sr">Статии</h2>
              <div className="blog-karti">
                {data.items.map((karta) => (
                  <KartaNaStatiya key={karta.url} karta={karta} />
                ))}
              </div>

              {data.pages > 1 && (
                <nav className="blog-stranici" aria-label="Страници със статии">
                  <SpisakNaStranici
                    className="blog-stranici__spisak"
                    stranica={data.page}
                    stranici={data.pages}
                    adresNaStranica={(nomer) => adresNaBloga({ ...filtri, page: nomer })}
                    prozorec={2}
                    vinagiStrelki
                  />
                </nav>
              )}

              <nav className="blog-na-stranica" aria-label="Статии на страница">
                <span>Покажи на страница:</span>
                {BROY_NA_STRANICA.map((broy) => (
                  <a
                    key={broy}
                    href={adresNaBloga({ ...filtri, page: 1, pageSize: broy })}
                    aria-current={broy === data.pageSize ? 'true' : undefined}
                  >
                    {broy}
                  </a>
                ))}
              </nav>
            </>
          )}
        </div>

        <div className="blog-izgled__dolu">
          <LentaNaBloga chast="dolu" />
        </div>
      </main>
    </>
  );
}
