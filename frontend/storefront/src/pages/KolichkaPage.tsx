import { evro, leva } from '@shared/pari';

import type { Adres } from '../adres';
import { redZaSroka, useOpciiZaPorachka } from '../api/dostavka';
import { mozheDaProdalzhi, tekstNaPreduprezhdenie, type RedVKolichkata } from '../api/kolichka';
import { DopalniPorachkata } from '../components/kolichka/DopalniPorachkata';
import { Stapki } from '../components/kolichka/Stapki';
import { LentaDostavka } from '../components/kolichka/LentaDostavka';
import { useKolichkata } from '../kolichka/Kolichkata';
import { Vrazka } from '../navigaciya';

import './Kolichka.css';

/**
 * Количката (Етап 10).
 *
 * Стъпковият индикатор, прагът и липсата на срок на доставка идват от
 * checkout макета, който описва количката, без да я рисува: „Същите три
 * стъпки като в количката“, „Прагът от количката продължава тук“, „Това е
 * мястото, където количката съзнателно премълча срока“.
 *
 * Последното е решение, не пропуск: срокът иска избран метод на доставка, а
 * метод тук няма. Количката казва, че доставката се смята на следващата
 * стъпка, вместо да обещае число, което после ще се смени — разходите, които
 * се появяват късно, са водещата причина за изоставяне.
 */
export function KolichkaPage({ adres }: { adres: Adres }) {
  const { kolichka, zarezhda, rabota, greshka } = useKolichkata();
  // Ключът е сумата: тя решава кои методи са безплатни, а и се мени при всяка
  // промяна на количката — включително смяна на количество, която броят
  // артикули не хваща.
  const opcii = useOpciiZaPorachka(kolichka.subtotal);
  const srok = redZaSroka(opcii);

  if (zarezhda) {
    return (
      <main className="wrap kol" id="sadarzhanie">
        <h1 className="kol__h1">Количка</h1>
        <p className="kol__sastoyanie">Зареждане…</p>
      </main>
    );
  }

  if (kolichka.items.length === 0) {
    return (
      <main className="wrap kol" id="sadarzhanie">
        <h1 className="kol__h1">Количка</h1>

        <div className="kol__prazna">
          <p>Количката е празна.</p>
          <p className="kol__prazna-red">
            Разгледай каталога и добави нещо — ще го намериш тук.
          </p>
          <Vrazka adres={adres} kam="/" className="kol__but kol__but--glaven">
            Към магазина
          </Vrazka>
        </div>
      </main>
    );
  }

  const gotova = mozheDaProdalzhi(kolichka);

  return (
    <main className="wrap kol" id="sadarzhanie">
      <Stapki stapka="kolichka" adres={adres} />

      <h1 className="kol__h1">
        Количка
        <span className="kol__broy">
          {kolichka.itemCount === 1 ? '1 продукт' : `${kolichka.itemCount} продукта`}
        </span>
      </h1>

      {greshka !== null && (
        <p className="kol__greshka" role="alert">
          {greshka}
        </p>
      )}

      <div className="kol__oformlenie">
        <section className="kol__redove" aria-label="Продукти в количката">
          {kolichka.items.map((red) => (
            <Red key={red.id} red={red} adres={adres} zaklyuchen={rabota} />
          ))}
        </section>

        <aside className="kol__obobshtenie" aria-label="Обобщение">
          <h2 className="kol__obobshtenie-glava">Обобщение</h2>

          <p className="kol__red-suma">
            <span>Междинна сума</span>
            <b>{evro(kolichka.subtotal)}</b>
          </p>

          {/*
            Р114: „Безплатна“ се изписва САМО когато всички методи са
            безплатни за тази сума. Да се покаже най-ниската цена значи число,
            което после расте — а късно появилият се разход е водещата причина
            за изоставяне (около 40% според Baymard).

            Докато опциите се зареждат, стои прагът от количката: той е верен
            за обичайната доставка и не обещава нищо ново.
          */}
          <p className="kol__red-suma kol__red-suma--dop">
            <span>Доставка</span>
            <span className="kol__sled">
              {opcii === null
                ? kolichka.freeShipping.reached
                  ? 'Безплатна'
                  : 'На следващата стъпка'
                : opcii.allFree
                  ? 'Безплатна'
                  : 'На следващата стъпка'}
            </span>
          </p>

          {srok !== null && <p className="kol__belezhka">{srok}.</p>}

          <p className="kol__obshto">
            <span>Общо</span>
            <span className="kol__obshto-stoynost">
              {evro(kolichka.subtotal)}
              <span className="kol__leva">{leva(kolichka.subtotalLeva)}</span>
            </span>
          </p>

          {/* Без регистрация по ДДС (ставка 0, Р321) „с включено ДДС“ не е вярно. */}
          {opcii !== null && opcii.vat.rate > 0 && <p className="kol__dds">с включено ДДС</p>}

          <LentaDostavka lenta={kolichka.freeShipping} klas="dostavka--obobshtenie" />

          {kolichka.maxEngravingExtraDays > 0 && (
            <p className="kol__belezhka">
              Гравирането добавя {kolichka.maxEngravingExtraDays} дни към срока на
              доставка.
            </p>
          )}

          {/*
            Бутонът е ВИДИМ и неактивен, когато количката не е готова — същото
            правило като при невъзможния вариант (Р76). Скритият бутон кара
            човека да търси къде е изчезнал, вместо да поправи реда, който го
            спира.
          */}
          {gotova ? (
            <Vrazka adres={adres} kam="/poracha" className="kol__but kol__but--glaven">
              Към доставка и плащане
            </Vrazka>
          ) : (
            <button type="button" className="kol__but kol__but--glaven" disabled>
              Към доставка и плащане
            </button>
          )}

          {!gotova && (
            <p className="kol__spira" role="status">
              {kolichka.hasUnavailable
                ? 'Премахни продуктите, които вече не се предлагат.'
                : 'Намали количествата, които надхвърлят наличността.'}
            </p>
          )}

          <ul className="kol__doverie">
            <li>Плащането минава по защитена връзка</li>
            <li>14 дни право на връщане</li>
            <li>2 години гаранция</li>
          </ul>
        </aside>

        {/* След обобщението в кода, а на широк екран е в лявата колона, под редовете: на
            телефон осем карти иначе избутват бутона за поръчка далеч надолу. */}
        <DopalniPorachkata produkti={kolichka.items.map((red) => red.productId)} />
      </div>
    </main>
  );
}

function Red({
  red,
  adres,
  zaklyuchen,
}: {
  red: RedVKolichkata;
  adres: Adres;
  zaklyuchen: boolean;
}) {
  const { smeni, premahni } = useKolichkata();
  const preduprezhdenie = tekstNaPreduprezhdenie(red);

  return (
    <article className={red.available ? 'kolred' : 'kolred kolred--siv'}>
      <Vrazka
        adres={adres}
        kam={`/produkt/${red.productSlug}`}
        className="kolred__snimka"
        aria-hidden={red.imageMediaAssetId === null}
      >
        {red.imageMediaAssetId !== null ? (
          <img
            src={`/media/${red.imageMediaAssetId}/thumb`}
            alt={red.imageAlt ?? ''}
            width={80}
            height={80}
            loading="lazy"
          />
        ) : (
          <span className="kolred__bezsnimka" aria-hidden="true" />
        )}
      </Vrazka>

      <div className="kolred__tyalo">
        <h2 className="kolred__ime">
          <Vrazka adres={adres} kam={`/produkt/${red.productSlug}`}>
            {red.productName}
          </Vrazka>
        </h2>

        {red.variantLabel !== null && <p className="kolred__variant">{red.variantLabel}</p>}

        {red.variantSku !== null && <p className="kolred__sku">Артикул {red.variantSku}</p>}

        {red.engravingText !== null && (
          <p className="kolred__grav">
            Гравиране: „{red.engravingText}“
            {red.engravingPrice !== null && <span> · {evro(red.engravingPrice)} на брой</span>}
          </p>
        )}

        {preduprezhdenie !== null && (
          <p
            className={
              red.warning === 'PromenenaCena'
                ? 'kolred__beleg'
                : 'kolred__beleg kolred__beleg--spira'
            }
            role="status"
          >
            {preduprezhdenie}
          </p>
        )}
      </div>

      <div className="kolred__kolichestvo">
        {/*
          Истинско числово поле с етикет, не само две стрелки: стрелките са
          удобство, полето е достъпността. Екранен четец трябва да може да
          прочете „количество“ и да въведе число.
        */}
        <label className="kolred__etiket" htmlFor={`broy-${red.id}`}>
          Количество
        </label>

        <div className="kolred__broyach">
          <button
            type="button"
            aria-label="Намали количеството"
            disabled={zaklyuchen || red.quantity <= 1}
            onClick={() => void smeni(red.id, red.quantity - 1)}
          >
            −
          </button>

          <input
            id={`broy-${red.id}`}
            type="number"
            min={1}
            max={99}
            value={red.quantity}
            disabled={zaklyuchen}
            onChange={(sabitie) => {
              const chislo = Number(sabitie.target.value);

              // Празно поле или нула не са количество: нищо не се праща,
              // докато човекът трие старата стойност.
              if (Number.isInteger(chislo) && chislo >= 1 && chislo <= 99) {
                void smeni(red.id, chislo);
              }
            }}
          />

          <button
            type="button"
            aria-label="Увеличи количеството"
            disabled={zaklyuchen || red.quantity >= 99}
            onClick={() => void smeni(red.id, red.quantity + 1)}
          >
            +
          </button>
        </div>

        <button
          type="button"
          className="kolred__mahni"
          disabled={zaklyuchen}
          onClick={() => void premahni(red.id)}
        >
          Премахни
        </button>
      </div>

      <p className="kolred__cena">
        <strong>{red.available ? evro(red.lineTotal) : '—'}</strong>
        {red.available && <span className="kolred__leva">{leva(red.lineTotalLeva)}</span>}
        {red.quantity > 1 && red.available && (
          <span className="kolred__edinichna">{evro(red.unitPrice)} на брой</span>
        )}
      </p>
    </article>
  );
}
