import { useEffect, useState } from 'react';

import { evro, leva } from '@shared/pari';

import type { Adres } from '../adres';
import { ApiError } from '../api/client';
import { kogaPristiga } from '../api/dostavka';
import type { OrderView } from '../api/porachka';
import { vzemiPorachka } from '../api/porachka';
import { useSiteSettings } from '../api/settings';
import { useVhodat } from '../auth/Vhodat';
import { Vrazka } from '../navigaciya';
import { IconCheck, IconPhone, IconReturn } from '../components/icons';
import { LogoNaKurier } from '../components/porachka/LogoNaKurier';
import { PredlozhiProfil } from '../components/porachka/PredlozhiProfil';
import { Taymlayn } from '../components/porachka/Taymlayn';

import './Porachka.css';
import './Gotovo.css';

/**
 * Страницата „Готово“ — `/porachka/{nomer}` (Етап 12, Р141).
 *
 * **Потвърждението не е разписка, а начало.** Подредбата следва въпросите
 * след покупка, не структурата на базата: мина ли → кога идва → какво
 * поръчах. Стандартният шаблон започва с таблицата на поръчката и никъде не
 * казва кога ще пристигне.
 *
 * Адресът носи токен, защото номерът е предсказуем (Р123): без него всеки би
 * чел чужда поръчка, като брои. Влезлият клиент я вижда и без токен — затова
 * страницата пробва и двата начина.
 */
export function GotovoPage({ adres }: { adres: Adres }) {
  const { potrebitel } = useVhodat();
  const { data: nastroyki } = useSiteSettings();

  const [porachka, setPorachka] = useState<OrderView | null>(null);
  const [greshka, setGreshka] = useState<string | null>(null);

  const nomer = decodeURIComponent(adres.path.replace('/porachka/', ''));
  const token = new URLSearchParams(adres.search).get('token');

  useEffect(() => {
    let otkazano = false;

    void (async () => {
      try {
        const namerena = await vzemiPorachka(nomer, token);

        if (!otkazano) {
          setPorachka(namerena);
        }
      } catch (problem) {
        if (!otkazano) {
          setGreshka(
            problem instanceof ApiError && problem.status === 404
              ? 'Такава поръчка не намерихме. Провери номера и връзката от писмото.'
              : 'Поръчката не се зареди. Опитай пак след малко.',
          );
        }
      }
    })();

    return () => {
      otkazano = true;
    };
  }, [nomer, token]);

  if (greshka !== null) {
    return (
      <main className="wrap por" id="sadarzhanie">
        <h1 className="por__h1">Поръчка {nomer}</h1>

        <div className="por__prazna">
          <p>{greshka}</p>

          <Vrazka adres={adres} kam="/" className="por__but por__but--glaven">
            Към каталога
          </Vrazka>
        </div>
      </main>
    );
  }

  if (porachka === null) {
    return (
      <main className="wrap por" id="sadarzhanie">
        <p className="por__sastoyanie">Зарежда се.</p>
      </main>
    );
  }

  const nalozhen = porachka.paymentCode === 'cod';
  const prevod = porachka.paymentCode === 'bank';
  const broy = porachka.items.reduce((sbor, red) => sbor + red.quantity, 0);

  return (
    <main className="wrap por got" id="sadarzhanie">
      {/* 1. Мина ли. Потвърждението е първото нещо и е еднозначно. */}
      <header className="got__glava">
        <span className="got__otmetka" aria-hidden="true">
          <IconCheck size={22} />
        </span>

        <h1 className="got__h1">Благодарим! Поръчката е приета.</h1>

        <p className="got__nomer">
          Номер <strong>{porachka.number}</strong>
        </p>

        {/* Решение 5: казва се на КОЙ адрес е отишло писмото, кога да се
            очаква и какво да се направи, ако го няма. */}
        <p className="got__pismo">
          Потвърждение тръгна към <strong>{porachka.email}</strong>. Ако не е
          пристигнало до десетина минути, провери папката със спам или ни се обади.
        </p>
      </header>

      {/* 2. Кога идва. „Какво следва“ стои ПРЕДИ резюмето (решение 7). */}
      <section className="got__blok" aria-labelledby="got-sledva">
        <h2 id="got-sledva">Какво следва</h2>

        <p className="got__data">
          Очаквай доставката{' '}
          <strong>{kogaPristiga(porachka.deliveryFrom, porachka.deliveryTo)}</strong>
        </p>

        <p className="got__kade">
          {/* До офиса — логото на куриера му (5.3). */}
          {porachka.officeLabel !== null && porachka.officeLabel !== '' && porachka.carrier !== null && (
            <LogoNaKurier kurier={porachka.carrier} />
          )}
          {porachka.officeLabel !== null && porachka.officeLabel !== ''
            ? porachka.officeLabel
            : [porachka.city, porachka.street, porachka.postalCode]
                .filter((chast) => chast !== null && chast !== '')
                .join(', ')}
        </p>

        <Taymlayn sastoyanie={porachka.status} />

        {/* Решение 10: прозорецът за промяна е НАЗОВАН. Сбъркан адрес и
            размислена покупка са най-честите обаждания веднага след поръчка;
            казано веднъж тук, обаждането е по-кратко или не се случва. */}
        <p className="got__prozorec">
          Нещо за промяна? Можем, докато поръчката не е предадена на куриера —
          обикновено до 4 часа. Обади се на{' '}
          <a href={`tel:${(nastroyki?.phone ?? '').replace(/\s/g, '')}`}>
            {nastroyki?.phone ?? 'телефона на магазина'}
          </a>{' '}
          и кажи номера.
        </p>
      </section>

      {/* Решение 19: при наложен платеж сумата е ЗАДАЧА, не разписка. */}
      {nalozhen && (
        <section className="got__zadacha" aria-labelledby="got-prigotvi">
          <h2 id="got-prigotvi">Приготви за куриера</h2>
          <p className="got__zadacha-suma">{evro(porachka.total)}</p>
          <p className="got__zadacha-red">
            {leva(porachka.totalLeva)} · без допълнителна такса, както беше обещано
          </p>
        </section>
      )}

      {prevod && (
        <section className="got__zadacha" aria-labelledby="got-prevod">
          <h2 id="got-prevod">Остава преводът</h2>
          <p className="got__zadacha-suma">{evro(porachka.total)}</p>
          <p className="got__zadacha-red">
            Данните за превод са в писмото. Основание: <strong>{porachka.number}</strong>.
            Поръчката тръгва след постъпване на сумата.
          </p>
        </section>
      )}

      {/* 3. Какво поръчах. Четирите факта за проверка (решение 6) стоят над
          редовете: ако някое не съвпада, купувачът го вижда преди да затвори. */}
      <section className="got__blok" aria-labelledby="got-rezyume">
        <h2 id="got-rezyume">Поръчката</h2>

        <dl className="got__fakti">
          <div>
            <dt>Дата</dt>
            <dd>{datata(porachka.createdAt)}</dd>
          </div>
          <div>
            <dt>Плащане</dt>
            <dd>{porachka.paymentName}</dd>
          </div>
          <div>
            <dt>Сума</dt>
            <dd>{evro(porachka.total)}</dd>
          </div>
          <div>
            <dt>Артикули</dt>
            <dd>{broy}</dd>
          </div>
        </dl>

        <ul className="got__redove">
          {porachka.items.map((red) => (
            <li className="por-rez__red" key={red.id}>
              <span className="por-rez__snimka" aria-hidden={red.imageMediaAssetId === null}>
                {red.imageMediaAssetId !== null ? (
                  <img src={`/media/${red.imageMediaAssetId}/thumb`} alt="" />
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

              <span className="got__red-ceni">
                <span className="por-rez__cena">{evro(red.lineTotal)}</span>

                {/* Решение 11: единичната цена стои под сумата, защото
                    „15,80 €“ без „2 × 7,90 €“ изглежда като грешка. */}
                {red.quantity > 1 && (
                  <span className="por-rez__variant">
                    {red.quantity} × {evro(red.unitPrice)}
                  </span>
                )}
              </span>
            </li>
          ))}
        </ul>

        <dl className="por-rez__sumi">
          <div>
            <dt>Междинна сума</dt>
            <dd>{evro(porachka.subtotal)}</dd>
          </div>

          {porachka.discount > 0 && (
            <div className="por-rez__otstapka">
              <dt>Отстъпка{porachka.couponCode !== null ? ` (${porachka.couponCode})` : ''}</dt>
              <dd>−{evro(porachka.discount)}</dd>
            </div>
          )}

          <div>
            <dt>Доставка · {porachka.shippingName}</dt>
            <dd>{porachka.shippingCost <= 0 ? 'Безплатна' : evro(porachka.shippingCost)}</dd>
          </div>
        </dl>

        <p className="por-rez__obshto">
          <span>Общо</span>
          <strong>{evro(porachka.total)}</strong>
          <span className="por-rez__leva">{leva(porachka.totalLeva)}</span>
        </p>

        {/* Ставката на поръчката, не днешната: старата поръчка пази своята (Р322). */}
        {porachka.vatRate > 0 && (
          <p className="por-rez__dds">
            в т.ч. ДДС {`${(Math.round(porachka.vatRate * 10_000) / 100).toString().replace('.', ',')}%`}:{' '}
            {evro(porachka.taxAmount)}
          </p>
        )}
      </section>

      {/* Решение 12 и 21: профилът се предлага СЛЕД поръчката, когато данните
          са въведени и остава само парола — а влезлият вижда друго. */}
      {potrebitel === null ? (
        <PredlozhiProfil imeyl={porachka.email} />
      ) : (
        <section className="got__blok" aria-labelledby="got-istoriya">
          <h2 id="got-istoriya">Поръчката е в профила ти</h2>

          <p>
            Виж я по всяко време в{' '}
            <Vrazka adres={adres} kam="/profil/porachki">
              Моите поръчки
            </Vrazka>
            .
          </p>
        </section>
      )}

      {/* Решение 13: помощта е ЕДИН РЕД, не секция — не бива да се конкурира
          с проследяването. */}
      <ul className="got__pomosht">
        <li>
          <IconReturn />
          14 дни за връщане
        </li>
        <li>
          <IconCheck />2 години гаранция
        </li>
        <li>
          <IconPhone />
          <a href={`tel:${(nastroyki?.phone ?? '').replace(/\s/g, '')}`}>
            {nastroyki?.phone ?? ''}
          </a>
        </li>
      </ul>

      {/* Решение 16: потвърждението ВОДИ нанякъде. */}
      <div className="got__izhodi">
        <Vrazka adres={adres} kam="/" className="por__but por__but--glaven">
          Продължи пазаруването
        </Vrazka>
      </div>
    </main>
  );
}

/** „22 декември 2026“ — датата на поръчката, за сверяване с очакваното. */
function datata(iso: string): string {
  const koga = new Date(iso);

  return Number.isNaN(koga.getTime())
    ? ''
    : koga.toLocaleDateString('bg-BG', { day: 'numeric', month: 'long', year: 'numeric' });
}
