import { useState } from 'react';

import { evro, leva } from '@shared/pari';

import type { Adres } from '../../adres';
import type { ShippingOption } from '../../api/dostavka';
import type { Kolichka } from '../../api/kolichka';
import type { CouponPreview } from '../../api/porachka';
import { Vrazka } from '../../navigaciya';
import { IconCheck, IconLock, IconReturn, IconTruck } from '../icons';

/**
 * Дясната колона: какво се купува, колко струва и бутонът.
 *
 * Пет решения на макета живеят тук:
 *
 * **Снимките остават** (решение 16). Редовете са за ПРОВЕРКА — човек гледа
 * дали е поръчал черното, а не синьото. „Промени“ води към количката и не
 * изтрива въведеното, защото формата е в състояние на страницата.
 *
 * **Промокодът е СГЪНАТ** (решение 13). Отворено празно поле праща човека да
 * търси кодове извън сайта и част от тях не се връщат.
 *
 * **Доверието е ТОЧНО до бутона** (решение 14): сигурно плащане, 14 дни
 * връщане, 2 години гаранция. 19% изоставят заради липса на доверие, още 13%
 * заради политиката за връщане — а при конкурента до бутона няма нито един
 * такъв сигнал.
 *
 * **Един призив, със сумата в него** (решение 15). Не два бутона.
 *
 * **Двойното обозначаване ОСТАВА** (Р139, нарочно разминаване с макета).
 * Макетът го маха, защото е писан за период след 08.08.2026; Р48 го иска
 * навсякъде, където се показва цена. Магазин с лева в количката и само евро
 * на плащането изглежда сякаш крие нещо точно там, където се въвежда карта.
 */
export function Rezyume({
  kolichka,
  metod,
  kupon,
  kod,
  proveryava,
  priet,
  prashta,
  greshkaNaSaglasieto,
  adres,
  smeniKoda,
  proveriKoda,
  mahniKupona,
  smeniSaglasieto,
  stavkaDds,
}: {
  kolichka: Kolichka;
  metod: ShippingOption | null;
  kupon: CouponPreview | null;
  kod: string;
  proveryava: boolean;
  priet: boolean;
  prashta: boolean;
  greshkaNaSaglasieto: string | undefined;
  adres: Adres;
  smeniKoda: (stoynost: string) => void;
  proveriKoda: () => void;
  mahniKupona: () => void;
  smeniSaglasieto: (priet: boolean) => void;
  /** Действащата ставка от `/api/checkout/options` — нула без регистрация по ДДС (Р321). */
  stavkaDds: number;
}) {
  const [otvoren, setOtvoren] = useState(false);

  const vazhi = kupon?.applies === true;

  // Числата идват от сървъра: с купон — от проверката му, без купон — от
  // метода, който носи готовата обща сума и левовете ѝ (Р246). В браузъра не
  // остава събиране: сборът от закръглените левове на двете части се
  // разминаваше със стотинка с поръчката (Н11).
  const dostavka = vazhi ? kupon!.shippingCost : metod?.price ?? 0;
  const obshto = vazhi ? kupon!.total : metod?.total ?? kolichka.subtotal;
  const obshtoLeva = vazhi ? kupon!.totalLeva : metod?.totalLeva ?? kolichka.subtotalLeva;

  return (
    <aside className="por-rez" aria-label="Резюме на поръчката">
      <div className="por-rez__glava">
        <h2 className="por-rez__h">Поръчката ти</h2>

        <Vrazka adres={adres} kam="/kolichka" className="por-rez__promeni">
          Промени
        </Vrazka>
      </div>

      <ul className="por-rez__redove">
        {kolichka.items.map((red) => (
          <li className="por-rez__red" key={red.id}>
            <span className="por-rez__snimka" aria-hidden={red.imageMediaAssetId === null}>
              {red.imageMediaAssetId !== null ? (
                <img src={`/media/${red.imageMediaAssetId}/thumb`} alt={red.imageAlt ?? ''} />
              ) : (
                <span className="por-rez__bezsnimka" aria-hidden="true" />
              )}

              <span className="por-rez__broy" aria-hidden="true">
                {red.quantity}
              </span>
            </span>

            <span className="por-rez__ime">
              <span>{red.productName}</span>

              {red.variantLabel !== null && (
                <span className="por-rez__variant">{red.variantLabel}</span>
              )}

              {red.engravingText !== null && red.engravingText !== '' && (
                <span className="por-rez__gravirane">гравиране: „{red.engravingText}“</span>
              )}
            </span>

            <span className="por-rez__cena">{evro(red.lineTotal)}</span>
          </li>
        ))}
      </ul>

      {/* Промокодът: сгънат, докато не го потърсят. */}
      <div className="por-rez__kupon">
        {vazhi ? (
          <p className="por-rez__kupon-priet">
            <IconCheck />
            Кодът <strong>{kupon!.code}</strong> е приложен.{' '}
            <button type="button" className="por-rez__kupon-mahni" onClick={mahniKupona}>
              Махни
            </button>
          </p>
        ) : otvoren ? (
          <div className="por-rez__kupon-forma">
            <label className="por-legenda" htmlFor="por-kupon">
              Промокод
            </label>

            <div className="por-rez__kupon-red">
              <input
                className="por-inp"
                id="por-kupon"
                type="text"
                autoComplete="off"
                autoCapitalize="characters"
                placeholder="Например ESEN15"
                value={kod}
                aria-invalid={kupon !== null && !kupon.applies ? true : undefined}
                onChange={(sabitie) => smeniKoda(sabitie.target.value)}
                onKeyDown={(sabitie) => {
                  // Enter в полето за код НЕ изпраща поръчката: човек, който
                  // пробва код, не е натиснал „Поръчай“.
                  if (sabitie.key === 'Enter') {
                    sabitie.preventDefault();
                    proveriKoda();
                  }
                }}
              />

              <button
                type="button"
                className="por__but"
                disabled={proveryava || kod.trim() === ''}
                onClick={proveriKoda}
              >
                {proveryava ? 'Проверява се…' : 'Приложи'}
              </button>
            </div>

            {kupon !== null && !kupon.applies && (
              <p className="por-f__greshka" role="alert">
                {kupon.message}
              </p>
            )}
          </div>
        ) : (
          <button
            type="button"
            className="por-rez__kupon-otvori"
            onClick={() => setOtvoren(true)}
          >
            Имаш промокод?
          </button>
        )}
      </div>

      <dl className="por-rez__sumi">
        <div>
          <dt>Междинна сума</dt>
          <dd>{evro(kolichka.subtotal)}</dd>
        </div>

        {vazhi && kupon!.discount > 0 && (
          <div className="por-rez__otstapka">
            <dt>Отстъпка</dt>
            <dd>−{evro(kupon!.discount)}</dd>
          </div>
        )}

        <div>
          <dt>Доставка</dt>
          <dd>{dostavka <= 0 ? 'Безплатна' : evro(dostavka)}</dd>
        </div>
      </dl>

      {/* Критерий 11: купон, който събаря прага, го КАЗВА — преди натискането,
          не след него. Отстъпката важи; просто доставката вече не е безплатна. */}
      {vazhi && kupon!.thresholdLost && (
        <p className="por-rez__prag" role="status">
          С този код поръчката пада под прага за безплатна доставка, затова
          доставката се заплаща.
        </p>
      )}

      <p className="por-rez__obshto">
        <span>За плащане</span>
        <strong>{evro(obshto)}</strong>
        <span className="por-rez__leva">{leva(obshtoLeva)}</span>
      </p>

      {/* Данъкът е число от сървъра (с купона — от проверката му); без
          регистрация по ДДС редът го няма (Р321). */}
      {stavkaDds > 0 && (vazhi ? kupon : metod) !== null && (
        <p className="por-rez__dds">
          в т.ч. ДДС {procentNaDds(stavkaDds)}: {evro(vazhi ? kupon!.vatAmount : metod!.vatAmount)}
        </p>
      )}

      {/* Съгласието НЕ е маркирано предварително (решение 17), а до него стои
          за какво се ползват данните. Бюлетинът не се предлага тук — той е на
          стъпка „Готово“, след покупката. */}
      <label className="por-otmetka por-rez__saglasie" htmlFor="por-usloviya">
        <input
          type="checkbox"
          id="por-usloviya"
          checked={priet}
          aria-invalid={greshkaNaSaglasieto ? true : undefined}
          onChange={(sabitie) => smeniSaglasieto(sabitie.target.checked)}
        />
        <span>
          Прочетох и приемам{' '}
          <a href="/stranica/obshti-usloviya" target="_blank" rel="noreferrer">
            общите условия
          </a>{' '}
          и{' '}
          <a href="/stranica/politika-za-poveritelnost" target="_blank" rel="noreferrer">
            политиката за поверителност
          </a>
          . Данните се ползват само за изпълнение на поръчката.
        </span>
      </label>

      {greshkaNaSaglasieto && (
        <p className="por-f__greshka" role="alert">
          {greshkaNaSaglasieto}
        </p>
      )}

      <button className="por__but por__but--glaven por__priziv" type="submit" disabled={prashta}>
        {prashta ? 'Обработва се…' : `Завърши поръчката · ${evro(obshto)}`}
      </button>

      <ul className="por-rez__doverie">
        <li>
          <IconLock />
          Сигурно плащане
        </li>
        <li>
          <IconReturn />
          14 дни за връщане
        </li>
        <li>
          <IconTruck />2 години гаранция
        </li>
      </ul>
    </aside>
  );
}

/** „20%“, „9,5%“ — ставката е десетична дроб. */
function procentNaDds(stavka: number): string {
  return `${(Math.round(stavka * 10_000) / 100).toString().replace('.', ',')}%`;
}
