import type { ProduktovaStranica } from '../../api/produkt';

/**
 * Редицата „Вариации“ (Р221, Р223): кръгчета от главните снимки на членовете
 * на групата — всяка разцветка е ОТДЕЛЕН продукт със своя страница и свое
 * SEO. Кликът е истинска връзка към другата страница, не смяна на снимка на
 * място; текущият продукт е в редицата и е отбелязан.
 *
 * Различна от старата секция „Вариации“ (вътрешния избор на вариант, Р211):
 * тя не се връща, а тази редица застава на нейното място в зоната.
 */
export function VariaciiProdukti({ stranica }: { stranica: ProduktovaStranica }) {
  return (
    <nav className="vrp" aria-label="Вариации на продукта">
      {/* Надписът на редицата, в стила на оста (legend-редът на `var__ime`). */}
      <span className="var__ime vrp__ime">Вариации</span>

      <ul className="vrp__redica">
        {stranica.variations.map((vrazka) => (
          <li key={vrazka.productId}>
            {vrazka.selected ? (
              <span
                className="vrp__krag vrp__krag--tekusht"
                aria-current="page"
                title={vrazka.name}
                aria-label={vrazka.name}
              >
                <Krag vrazka={vrazka} />
              </span>
            ) : (
              <a
                className="vrp__krag"
                href={vrazka.url}
                title={vrazka.name}
                aria-label={vrazka.name}
              >
                <Krag vrazka={vrazka} />
              </a>
            )}
          </li>
        ))}
      </ul>
    </nav>
  );
}

/**
 * Съдържанието на кръгчето: главната снимка на члена, или празно кръгче,
 * когато той няма снимка — името пак се чува от `aria-label` на връзката.
 */
function Krag({ vrazka }: { vrazka: { thumbMediaAssetId: string | null; name: string } }) {
  return vrazka.thumbMediaAssetId !== null ? (
    <img
      className="vrp__snimka"
      src={`/media/${vrazka.thumbMediaAssetId}/thumb`}
      alt=""
      width={48}
      height={48}
      loading="lazy"
    />
  ) : (
    <span className="vrp__snimka vrp__snimka--prazna" aria-hidden="true" />
  );
}
