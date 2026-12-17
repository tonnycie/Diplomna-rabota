import { useEffect, useState } from 'react';

import type { Snimka } from '../../api/produkt';

interface GaleriyaProps {
  snimki: Snimka[];
  aktivna: string | null;
  ime: string;
}

/**
 * Галерията (секция 1 от проучването).
 *
 * Две числа решават формата ѝ: **42% от участниците преценяват размера от
 * снимките** — затова мащабната референция носи етикета си — и **при точки
 * вместо миниатюри 50% не намират допълнителните изображения**. Тоест
 * миниатюрите не са украса, а единствен път до половината съдържание.
 *
 * Миниатюрите са БУТОНИ, не точки и не връзки: смяната на кадър не сменя
 * страницата, значи и адресът не бива да се сменя. Клавиатурата ги обхожда
 * като всяко друго управление.
 */
export function Galeriya({ snimki, aktivna, ime }: GaleriyaProps) {
  const [izbrana, setIzbrana] = useState(aktivna);

  // Снимката на варианта бие избора на посетителя при СМЯНА на вариант
  // (Р77), но не и при всяко рендиране: оттам нататък решава посетителят.
  useEffect(() => {
    setIzbrana(aktivna);
  }, [aktivna]);

  if (snimki.length === 0) {
    return <div className="gal gal--prazna" aria-hidden="true" />;
  }

  const golyama = snimki.find((snimka) => snimka.id === izbrana) ?? snimki[0];

  if (golyama === undefined) {
    return <div className="gal gal--prazna" aria-hidden="true" />;
  }

  return (
    <div className="gal">
      <figure className="gal__kadar">
        <img
          src={`/media/${golyama.mediaAssetId}/zoom`}
          alt={golyama.alt === '' ? ime : golyama.alt}
          width={1000}
          height={1000}
          loading="eager"
        />
        {golyama.roleLabel !== null && (
          <figcaption className="gal__etiket">{golyama.roleLabel}</figcaption>
        )}
      </figure>

      {snimki.length > 1 && (
        <ul className="gal__mini" aria-label="Снимки на продукта">
          {snimki.map((snimka) => (
            <li key={snimka.id}>
              <button
                type="button"
                className={snimka.id === golyama.id ? 'gal__but gal__but--izbran' : 'gal__but'}
                aria-current={snimka.id === golyama.id ? 'true' : undefined}
                onClick={() => setIzbrana(snimka.id)}
              >
                <img
                  src={`/media/${snimka.mediaAssetId}/thumb`}
                  alt={snimka.roleLabel ?? snimka.alt}
                  width={80}
                  height={80}
                  loading="lazy"
                />
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
