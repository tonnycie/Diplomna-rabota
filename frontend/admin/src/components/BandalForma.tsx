import { useId, useRef } from 'react';

import type { BundleDetail, BundleInput } from '../api/bandali';
import type { ProductListItem } from '../api/produkti';
import { evro } from '@shared/pari';
import { Pole } from './Pole';
import { Pomosht } from './Pomosht';
import { TarsachkaZaIzbor } from './TarsachkaNaProdukti';

import './templates/FormPage.css';
import './BandalForma.css';

/** Таванът на състава (Р219) — същото число като `CatalogLimits.ProduktiVBandal`. */
export const PRODUKTI_V_BANDAL = 10;

/** Ред от състава, както формата го държи: намалението е текст до записа. */
export interface BandalRed {
  productId: string;
  name: string;
  thumbUrl: string | null;
  regularPrice: number | null;
  discountPercent: string;
}

/** Стойностите на формата БЕЗ състоянието: него го държи кутията „Публикуване“. */
export interface BandalStoynosti {
  title: string;
  primaryDiscountPercent: string;
  allowCustomize: boolean;
  defaultChecked: boolean;
  hideOutOfStock: boolean;
  items: BandalRed[];
}

/**
 * Подразбиранията на новия бъндъл — като на образеца: персонализиране да,
 * отметките чекнати, скриване не, намаленията празни (= 0).
 */
export const PRAZEN_BANDAL: BandalStoynosti = {
  title: '',
  primaryDiscountPercent: '',
  allowCustomize: true,
  defaultChecked: true,
  hideOutOfStock: false,
  items: [],
};

export function otBandal(zapis: BundleDetail): BandalStoynosti {
  return {
    title: zapis.title,
    primaryDiscountPercent: zapis.primaryDiscountPercent === 0
      ? ''
      : String(zapis.primaryDiscountPercent),
    allowCustomize: zapis.allowCustomize,
    defaultChecked: zapis.defaultChecked,
    hideOutOfStock: zapis.hideOutOfStock,
    items: zapis.items.map((red) => ({
      productId: red.productId,
      name: red.name,
      thumbUrl: red.thumbUrl,
      regularPrice: red.regularPrice,
      discountPercent: red.discountPercent === 0 ? '' : String(red.discountPercent),
    })),
  };
}

/**
 * „05“, „ 10 “ и празно са числа (5, 10, 0); „2,5“, „-1“, „101“ и „abc“ не са.
 * Полето ТЪРПИ всичко това — проверката е преди заявката, не при писане.
 */
export function normalizirayProcent(tekst: string): number | null {
  const izchisteno = tekst.trim();

  if (izchisteno === '') {
    return 0;
  }

  if (!/^\d+$/.test(izchisteno)) {
    return null;
  }

  const chislo = Number(izchisteno);

  return chislo >= 0 && chislo <= 100 ? chislo : null;
}

const PROCENT_GRESHKA = 'Намалението е цяло число, процент от 0 до 100.';

/**
 * Проверките преди заявка (част В): празно заглавие, процентите, таванът.
 * Ключовете са същите, с които сървърът връща своите — една карта за двете.
 */
export function proveriBandala(stoynosti: BandalStoynosti): Record<string, string> {
  const greshki: Record<string, string> = {};
  const zaglavie = stoynosti.title.trim();

  if (zaglavie.length === 0 || zaglavie.length > 200) {
    greshki.title = 'Напиши заглавие до 200 знака.';
  }

  if (normalizirayProcent(stoynosti.primaryDiscountPercent) === null) {
    greshki.primaryDiscountPercent = PROCENT_GRESHKA;
  }

  stoynosti.items.forEach((red, broy) => {
    if (normalizirayProcent(red.discountPercent) === null) {
      greshki[`items[${broy}].DiscountPercent`] = PROCENT_GRESHKA;
    }
  });

  if (stoynosti.items.length > PRODUKTI_V_BANDAL) {
    greshki.items = `До ${PRODUKTI_V_BANDAL} продукта в бъндъл.`;
  }

  return greshki;
}

/** Тялото на заявката. Вика се чак след `proveriBandala`. */
export function kamZayavka(stoynosti: BandalStoynosti, status: string): BundleInput {
  return {
    title: stoynosti.title.trim(),
    status,
    primaryDiscountPercent: normalizirayProcent(stoynosti.primaryDiscountPercent) ?? 0,
    allowCustomize: stoynosti.allowCustomize,
    defaultChecked: stoynosti.defaultChecked,
    hideOutOfStock: stoynosti.hideOutOfStock,
    items: stoynosti.items.map((red) => ({
      productId: red.productId,
      discountPercent: normalizirayProcent(red.discountPercent) ?? 0,
    })),
  };
}

interface BandalFormaProps {
  stoynosti: BandalStoynosti;
  onPromyana: (promyana: Partial<BandalStoynosti>) => void;

  /** Грешките по полета — и местните, и тези от сървъра. */
  poPoleta: Record<string, string>;

  /**
   * Заети отвъд добавените: продуктът, от чиято страница е отворен попъпът
   * „Редактирай“ — огледалото на `bundle.contains_product` (Р219).
   */
  oshteZaeti?: readonly string[];

  /** Отказът на последния запис — търсачката го показва в попъпа си. */
  problem?: string | null;
}

/**
 * Полетата на бъндъла (И3, И4) БЕЗ кутията „Публикуване“: формата е обща за
 * страницата на мениджъра и за попъпа „Редактирай“ в таба (И7), а кутията
 * има само страницата — попъпът не пипа състоянието.
 */
export function BandalForma({
  stoynosti,
  onPromyana,
  poPoleta,
  oshteZaeti = [],
  problem = null,
}: BandalFormaProps) {
  const spisakId = useId();
  const tarsachkaRef = useRef<HTMLButtonElement>(null);

  function dobavi(produkt: ProductListItem) {
    onPromyana({
      items: [
        ...stoynosti.items,
        {
          productId: produkt.id,
          name: produkt.name,
          thumbUrl: produkt.mainImageMediaAssetId
            ? `/media/${produkt.mainImageMediaAssetId}/thumb`
            : null,
          regularPrice: produkt.minPrice,
          discountPercent: '',
        },
      ],
    });
  }

  function mahni(broy: number) {
    onPromyana({ items: stoynosti.items.filter((_, i) => i !== broy) });
  }

  function smeniNamalenie(broy: number, discountPercent: string) {
    onPromyana({
      items: stoynosti.items.map((red, i) => (i === broy ? { ...red, discountPercent } : red)),
    });
  }

  // Търсачката брои за заети добавените и домакина на попъпа: зает ред пише
  // „Добавено“ и не се избира — дубълът изобщо не може да се поиска (И9).
  const zaeti = [...stoynosti.items.map((red) => red.productId), ...oshteZaeti];

  return (
    <div className="bandal-forma">
      <Pole id="bandal-zaglavie" label="Заглавие" required error={poPoleta.title}>
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod bandal-forma__zaglavie"
            type="text"
            value={stoynosti.title}
            placeholder="Добавяне на заглавие"
            maxLength={200}
            onChange={(sabitie) => onPromyana({ title: sabitie.target.value })}
          />
        )}
      </Pole>

      <section className="bandal-forma__kutiya" aria-label="Настройки">
        <h2 className="bandal-forma__kutiya-zaglavie">Настройки</h2>

        <div className="bandal-forma__telo">
          <div className="forma__pole">
            <span className="forma__etiket" id="bandal-osnovno-etiket">
              Намаление на основния продукт
              <Pomosht
                label="Намаление на основния продукт"
                text="Отстъпка за продукта, към който е закачен бъндълът, когато клиентът купи целия бъндъл. Процент върху редовната цена; 0 значи без намаление."
              />
            </span>

            <span className="bandal-forma__procent">
              <input
                className="forma__vhod"
                type="text"
                inputMode="numeric"
                aria-labelledby="bandal-osnovno-etiket"
                aria-invalid={poPoleta.primaryDiscountPercent ? true : undefined}
                value={stoynosti.primaryDiscountPercent}
                onChange={(sabitie) =>
                  onPromyana({ primaryDiscountPercent: sabitie.target.value })}
              />
              <span aria-hidden="true">%</span>
            </span>

            {poPoleta.primaryDiscountPercent && (
              <p className="forma__greshka">{poPoleta.primaryDiscountPercent}</p>
            )}
          </div>

          <div className="forma__pole">
            <span className="forma__etiket" id={spisakId}>
              Продукти в бъндъла
            </span>

            {stoynosti.items.length > 0 && (
              <ul className="bandal-forma__spisak" aria-labelledby={spisakId}>
                {stoynosti.items.map((red, broy) => (
                  <li key={red.productId} className="bandal-forma__red">
                    {red.thumbUrl ? (
                      <img
                        className="prod-plochka"
                        src={red.thumbUrl}
                        alt=""
                        width={40}
                        height={40}
                      />
                    ) : (
                      <span className="prod-plochka prod-plochka--prazna" aria-hidden="true" />
                    )}

                    <span className="bandal-forma__ime">
                      {red.name}
                      <span className="bandal-forma__cena">
                        {red.regularPrice === null ? '—' : evro(red.regularPrice)}
                      </span>
                    </span>

                    <span className="bandal-forma__procent bandal-forma__procent--red">
                      <input
                        className="forma__vhod"
                        type="text"
                        inputMode="numeric"
                        aria-label={`Намаление за „${red.name}“`}
                        aria-invalid={
                          poPoleta[`items[${broy}].DiscountPercent`] ? true : undefined
                        }
                        value={red.discountPercent}
                        onChange={(sabitie) => smeniNamalenie(broy, sabitie.target.value)}
                      />
                      <span aria-hidden="true">%</span>
                    </span>

                    <button
                      type="button"
                      className="bandal-forma__mahni"
                      aria-label={`Махни „${red.name}“`}
                      onClick={() => mahni(broy)}
                    >
                      ×
                    </button>

                    {poPoleta[`items[${broy}].DiscountPercent`] && (
                      <p className="forma__greshka bandal-forma__red-greshka">
                        {poPoleta[`items[${broy}].DiscountPercent`]}
                      </p>
                    )}
                  </li>
                ))}
              </ul>
            )}

            {/* „Добави нов продукт“ е търсачката-избор (Р215): кликът добавя
                и попъпът остава отворен за следващия. */}
            <span className="forma__etiket bandal-forma__dobavi" id="bandal-dobavi-etiket">
              Добави нов продукт
            </span>
            <TarsachkaZaIzbor
              listName="Продукти в бъндъла"
              labelledBy="bandal-dobavi-etiket"
              taken={zaeti}
              problem={problem}
              onPick={dobavi}
              ref={tarsachkaRef}
            />

            {poPoleta.items && <p className="forma__greshka">{poPoleta.items}</p>}
          </div>

          <div className="forma__pole">
            <label className="bandal-forma__kutiyka">
              <input
                type="checkbox"
                checked={stoynosti.allowCustomize}
                onChange={(sabitie) => onPromyana({ allowCustomize: sabitie.target.checked })}
              />
              Позволи персонализиране
              <Pomosht
                label="Позволи персонализиране"
                text="Клиентът ще може да маха отметки от продуктите в бъндъла, а цената ще се преизчислява. Показването в магазина идва със следваща задача."
              />
            </label>
          </div>

          {/* Вижда се винаги, без зависимост от „Позволи персонализиране“. */}
          <Pole id="bandal-otmetki" label="Отметки по подразбиране">
            {(rekviziti) => (
              <select
                {...rekviziti}
                className="forma__vhod bandal-forma__izbor"
                value={stoynosti.defaultChecked ? 'cheknati' : 'necheknati'}
                onChange={(sabitie) =>
                  onPromyana({ defaultChecked: sabitie.target.value === 'cheknati' })}
              >
                <option value="cheknati">Чекнати</option>
                <option value="necheknati">Нечекнати</option>
              </select>
            )}
          </Pole>

          <div className="forma__pole">
            <label className="bandal-forma__kutiyka">
              <input
                type="checkbox"
                checked={stoynosti.hideOutOfStock}
                onChange={(sabitie) => onPromyana({ hideOutOfStock: sabitie.target.checked })}
              />
              Скрий изчерпаните продукти
              <Pomosht
                label="Скрий изчерпаните продукти"
                text="Изчерпан продукт няма да се показва в бъндъла и няма да влиза в цената му."
              />
            </label>
          </div>
        </div>
      </section>
    </div>
  );
}
