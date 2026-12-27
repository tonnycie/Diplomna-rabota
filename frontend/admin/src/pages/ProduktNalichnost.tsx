import { Link } from 'react-router';

import { kamDvizheniyata, kamSklada } from '../adresNaSklada';
import type { ProductDetail, ProductStockSummary } from '../api/produkti';
import { denZaHora } from '../denZaHora';
import { ProduktSekciya } from './ProduktSekciya';
import './ProduktNalichnost.css';

interface ProduktNalichnostProps {
  product: ProductDetail;
  /** „Склад“ е под друго право: редакторът получава 403 от него. */
  seesStock: boolean;
}

/**
 * Кутията „Наличност“ (И5): видима от всеки таб, чете само записаното. Написаното в
 * „Инвентар“ се вижда тук чак след „Обновяване“.
 */
export function ProduktNalichnost({ product, seesStock }: ProduktNalichnostProps) {
  const { stockSummary, inventory } = product;
  const { tracked, forSale, reserved, onShelf, soldLast30Days, expectedOn, variantCount } =
    stockSummary;

  return (
    <ProduktSekciya title="Наличност" active>
      <div className="prod-strana__telo prod-nal">
        <dl className="prod-nal__chisla">
          {tracked && (
            <>
              <Red label="За продажба" value={forSale} />
              <Red label="Запазени в поръчки" value={reserved} />
              <Red label="На рафта" value={onShelf} />
            </>
          )}
          <Red label="Продадени за 30 дни" value={soldLast30Days} />
        </dl>

        <Sastoyanie {...stockSummary} />

        {expectedOn && (
          <p className="prod-nal__data">Очаква се на {denZaHora(expectedOn)}</p>
        )}

        {variantCount > 1 && (
          <p className="prod-nal__data">Общо от {variantCount} варианта.</p>
        )}

        {seesStock &&
          (inventory ? (
            <Link
              className="prod-strana__link"
              to={kamDvizheniyata(inventory.sku ?? product.name, inventory.variantId)}
            >
              Виж движенията
            </Link>
          ) : (
            <Link className="prod-strana__link" to={kamSklada(product.name)}>
              Към „Склад“
            </Link>
          ))}
      </div>
    </ProduktSekciya>
  );
}

function Red({ label, value }: { label: string; value: number | null }) {
  return (
    <div className="prod-nal__red">
      <dt>{label}</dt>
      <dd>{value}</dd>
    </div>
  );
}

const SASTOYANIYA = {
  InStock: { tekst: 'В наличност', klas: '' },
  Low: { tekst: 'На привършване', klas: ' prod-nal__sastoyanie--malko' },
  OutOfStock: { tekst: 'Изчерпан', klas: ' prod-nal__sastoyanie--nyama' },
};

function Sastoyanie({ state, tracked }: ProductStockSummary) {
  const { tekst, klas } = SASTOYANIYA[state];

  return (
    <p className={`prod-nal__sastoyanie${klas}`}>
      {tracked ? tekst : `${tekst}, без следене`}
    </p>
  );
}
