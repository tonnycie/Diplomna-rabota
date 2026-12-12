import { useState, type CSSProperties } from 'react';

import { cenaNaKarta, leva } from '@shared/pari';

import type { Karta } from '../../api/katalog';

/**
 * Продуктовата карта от макета (секция 11 на проучването).
 *
 * Всяка карта носи едни и същи неща в един и същ ред — 64% от прегледаните
 * сайтове грешат точно тук, а непоследователните атрибути карат посетителя да
 * отхвърли подходящ продукт.
 *
 * Какво НЕ носи и защо: оценка (няма отзиви до Етап 16; О18 забранява
 * показване на стойност, която магазинът не притежава), „Добави в количката“
 * (Етап 10), любими и бърз преглед (Фаза E), етикети „Нов“ и „Промо“
 * (Етап 19). Мястото им в макета остава празно, а не запълнено с измислица.
 *
 * Един продукт се явява ВЕДНЪЖ (О26): вариантите са мостри в картата, не
 * отделни редове в решетката. У конкурента 15 от 18 карти бяха цветови
 * варианти на три продукта — цял екран показваше една и съща писалка.
 */
export function ProduktovaKarta({ karta }: { karta: Karta }) {
  const [posocheno, setPosocheno] = useState(false);

  // Втората снимка при посочване. Сменя се само ако я има — инак картата
  // „мига“ към празно и изглежда счупена.
  const snimka =
    posocheno && karta.hoverImageMediaAssetId !== null
      ? karta.hoverImageMediaAssetId
      : karta.imageMediaAssetId;

  return (
    <article
      className="prod"
      onMouseEnter={() => setPosocheno(true)}
      onMouseLeave={() => setPosocheno(false)}
    >
      {/* О29: обединена зона за клик — снимката и заглавието водят заедно
          към продукта. 76% от сайтовете грешат тук. */}
      <a className="prod__main" href={karta.url}>
        <span className="prod__kadar">
          {snimka !== null ? (
            <img
              src={`/media/${snimka}/card`}
              alt={karta.imageAlt ?? karta.name}
              loading="lazy"
              width={400}
              height={400}
            />
          ) : (
            <span className="prod__bez" aria-hidden="true" />
          )}

          {!karta.inStock && <span className="prod__etiket">Изчерпан</span>}
        </span>

        <span className="prod__ttl">{karta.name}</span>
      </a>

      <p className="prod__marka">
        {karta.brandName}
        {karta.seriesName !== null && ` · ${karta.seriesName}`}
      </p>

      {/* Двойното обозначаване (Р48, Р69): левовете идват от сървъра, не се
          смятат тук — две сметки с един курс се разминават при закръглянето. */}
      <p className="prod__cena">
        {cenaNaKarta(karta.minPrice, karta.isPriceRange)}
        {karta.minPriceBgn !== null && (
          <small>
            {karta.isPriceRange ? `от ${leva(karta.minPriceBgn)}` : leva(karta.minPriceBgn)}
          </small>
        )}
      </p>

      {karta.specs.length > 0 && (
        <dl className="prod__svoystva">
          {karta.specs.map((svoystvo) => (
            <div key={svoystvo.label}>
              <dt>{svoystvo.label}</dt>
              <dd>{svoystvo.value}</dd>
            </div>
          ))}
        </dl>
      )}

      {karta.swatches.length > 0 && (
        <ul className="prod__mostri" aria-label="Цветове">
          {karta.swatches.map((mostra) => (
            <li key={mostra.attributeValueId}>
              <span
                className={mostra.inStock ? 'sw' : 'sw sw--izcherpan'}
                role="img"
                aria-label={`Цвят: ${mostra.name}${mostra.inStock ? '' : ' (изчерпан)'}`}
                title={mostra.name}
                style={mostraStil(mostra.swatchHex, mostra.swatchHex2)}
              />
            </li>
          ))}

          {karta.moreSwatches > 0 && (
            <li className="prod__oshte">+{karta.moreSwatches} цвята</li>
          )}
        </ul>
      )}
    </article>
  );
}

/**
 * Двуцветната мостра е градиент под 135° — лакът и обковът са два цвята
 * (Р30). Един цвят остава плътен; без цвят мострата е само рамка, за да не
 * изчезва редът.
 */
function mostraStil(parvi: string | null, vtori: string | null): CSSProperties {
  if (parvi === null) {
    return {};
  }

  return vtori === null
    ? { background: parvi }
    : { background: `linear-gradient(135deg, ${parvi} 50%, ${vtori} 50%)` };
}
