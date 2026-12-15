import { useNachalna } from '../api/katalog';
import { useSiteSettings } from '../api/settings';
import { LentaUsloviya } from '../components/katalog/LentaUsloviya';
import { ProduktovaKarta } from '../components/katalog/ProduktovaKarta';
import './Katalog.css';
import './Nachalna.css';

/**
 * Началната страница — САМО блоковете с готови данни (решение Р59).
 *
 * Влизат: нови продукти, категорийни плочки, марки, лентата с условия.
 * Промоционалните блокове искат етикети (Етап 19), а „най-продавани“ иска
 * поръчки (Етап 13). Половин начална страница с измислени данни би трябвало
 * да се пренапише два пъти — а междувременно би показвала на посетителя
 * промоции, които магазинът не предлага.
 */
export function NachalnaPage() {
  const { data: nastroyki } = useSiteSettings();
  const { data, isPending } = useNachalna();

  return (
    <main className="wrap nachalna" id="sadarzhanie">
      <section className="nachalna__uvod">
        <h1>{nastroyki?.name ?? 'Перо'}</h1>
        <p>{nastroyki?.tagline ?? 'Магазин за хора, които още пишат на ръка.'}</p>
      </section>

      {isPending && <p className="katalog__zarezhda">Зарежда…</p>}

      {data !== undefined && data.categories.length > 0 && (
        <section className="nachalna__blok" aria-labelledby="nachalna-kategorii">
          <h2 id="nachalna-kategorii">Разгледай по категория</h2>

          <div className="plochki">
            {data.categories.map((plochka) => (
              <a key={plochka.slug} className="plochka" href={plochka.url}>
                <span className="plochka__kadar" aria-hidden="true">
                  {plochka.imageMediaAssetId !== null && (
                    <img
                      src={`/media/${plochka.imageMediaAssetId}/card`}
                      alt=""
                      loading="lazy"
                      width={400}
                      height={300}
                    />
                  )}
                </span>
                <span className="plochka__ime">{plochka.name}</span>
                <span className="plochka__broy">{plochka.productCount} продукта</span>
              </a>
            ))}
          </div>
        </section>
      )}

      {data !== undefined && data.newProducts.length > 0 && (
        <section className="nachalna__blok" aria-labelledby="nachalna-novi">
          <div className="nachalna__glava">
            <h2 id="nachalna-novi">Нови при нас</h2>
          </div>

          <div className="grid">
            {data.newProducts.map((karta) => (
              <ProduktovaKarta key={karta.id} karta={karta} />
            ))}
          </div>
        </section>
      )}

      {data !== undefined && data.brands.length > 0 && (
        <section className="nachalna__blok" aria-labelledby="nachalna-marki">
          <h2 id="nachalna-marki">Марки</h2>

          <ul className="marki">
            {data.brands.map((marka) => (
              <li key={marka.slug}>
                {/* Логото, щом го има; инак името. Марка без лого не бива да
                    е празно място в лентата. */}
                <a href={marka.url}>
                  {marka.imageMediaAssetId !== null ? (
                    <img
                      src={`/media/${marka.imageMediaAssetId}/thumb`}
                      alt={marka.name}
                      loading="lazy"
                      width={120}
                      height={60}
                    />
                  ) : (
                    marka.name
                  )}
                </a>
              </li>
            ))}
          </ul>
        </section>
      )}

      <LentaUsloviya />
    </main>
  );
}
