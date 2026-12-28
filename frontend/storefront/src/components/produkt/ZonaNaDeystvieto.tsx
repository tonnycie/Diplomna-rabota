import { useEffect, useRef, useState } from 'react';

import { evro } from '@shared/pari';

import type { Adres } from '../../adres';
import type { Gravirane, ProduktovaStranica, Variant } from '../../api/produkt';
import { useKolichkata } from '../../kolichka/Kolichkata';
import { Vrazka } from '../../navigaciya';
import { LentaDostavka } from '../kolichka/LentaDostavka';

import '../../pages/Kolichka.css';

interface Props {
  stranica: ProduktovaStranica;
  variant: Variant;
  gravirane: Gravirane | null;
  adres: Adres;
}

/**
 * Зоната на действието (секция 7) и залепената лента (секция 22) — Етап 10.
 *
 * Етап 8 нарочно ги остави навън: „бутонът и залепената лента нямат какво да
 * завършат, а лента без действие е по-лоша от липсваща“. Сега имат.
 *
 * Трите части са от макета, с причините му:
 * — КОЛИЧЕСТВО, защото консумативите се купуват по няколко;
 * — БУТОН;
 * — УСТОЙЧИВО ПОТВЪРЖДЕНИЕ С ТРИ ИЗХОДА (преглед, плащане, продължаване).
 *   Коментарът в макета казва защо: „Без него хората добавят по няколко пъти
 *   или мислят, че продуктът е в количката.“
 */
export function ZonaNaDeystvieto({ stranica, variant, gravirane, adres }: Props) {
  const { dobavi, rabota, kolichka, greshka } = useKolichkata();

  const [broy, setBroy] = useState(1);
  const [tekst, setTekst] = useState('');
  const [dobaveno, setDobaveno] = useState(false);
  const butonat = useRef<HTMLButtonElement>(null);

  // Смяната на варианта изчиства потвърждението: то казва „добавено“ за
  // ДРУГ вариант, а човекът вече гледа този. Количеството също се връща на
  // едно — три патрончета не значат три писалки.
  useEffect(() => {
    setDobaveno(false);
    setBroy(1);
  }, [variant.id]);

  // Таванът идва от сървъра (Р207), не се смята от `stock`: без следене той е 0, а
  // продуктът се продава. Поне едно, за да има полето законна стойност и при
  // изчерпан.
  const tavan = Math.max(1, variant.maxQuantity);
  const mozhe = variant.inStock && !rabota;

  async function dobaviSega() {
    const uspeh = await dobavi({
      productVariantId: variant.id,
      quantity: Math.min(broy, tavan),
      engravingText: tekst.trim() === '' ? null : tekst.trim(),
    });

    if (uspeh) {
      setDobaveno(true);
    }
  }

  return (
    <>
      {gravirane !== null && (
        <GraviraneVhod
          gravirane={gravirane}
          tekst={tekst}
          onSmyana={setTekst}
          zaklyuchen={rabota}
        />
      )}

      <div className="deystvie">
        {/*
          Количеството е истинско числово поле с етикет. Макетът го иска
          „задължително при консумативи, където се купува по няколко“; две
          стрелки без поле не стигат за екранен четец.
        */}
        <div className="deystvie__broyach">
          <label className="sr" htmlFor="broy-produkt">
            Количество
          </label>

          <button
            type="button"
            aria-label="Намали количеството"
            disabled={broy <= 1 || rabota}
            onClick={() => setBroy((predi) => Math.max(1, predi - 1))}
          >
            −
          </button>

          <input
            id="broy-produkt"
            type="number"
            min={1}
            max={tavan}
            value={broy}
            disabled={!variant.inStock || rabota}
            onChange={(sabitie) => {
              const chislo = Number(sabitie.target.value);

              if (Number.isInteger(chislo) && chislo >= 1 && chislo <= tavan) {
                setBroy(chislo);
              }
            }}
          />

          <button
            type="button"
            aria-label="Увеличи количеството"
            disabled={broy >= tavan || rabota}
            onClick={() => setBroy((predi) => Math.min(tavan, predi + 1))}
          >
            +
          </button>
        </div>

        <button
          ref={butonat}
          type="button"
          className="deystvie__cta"
          disabled={!mozhe}
          onClick={() => void dobaviSega()}
        >
          {rabota ? 'Добавяме…' : variant.inStock ? 'Добави в количката' : 'Изчерпан'}
        </button>
      </div>

      {greshka !== null && (
        <p className="deystvie__greshka" role="alert">
          {greshka}
        </p>
      )}

      {/*
        Потвърждението е УСТОЙЧИВО — не изчезва само след няколко секунди.
        Изчезващо съобщение не върши работа на човек, който е погледнал
        настрани точно тогава, а точно той е и онзи, който ще натисне пак.

        `role="status"` вместо фокус: четецът го съобщава, без да отнема
        мястото на посетителя в страницата.
      */}
      {dobaveno && (
        <div className="dobaveno" role="status">
          <p className="dobaveno__glava">
            Добавено в количката
            {kolichka.itemCount > 0 && (
              <span className="dobaveno__broy">
                {kolichka.itemCount === 1 ? '1 продукт' : `${kolichka.itemCount} продукта`} ·{' '}
                {evro(kolichka.subtotal)}
              </span>
            )}
          </p>

          <LentaDostavka lenta={kolichka.freeShipping} klas="dostavka--dobaveno" />

          <div className="dobaveno__izhodi">
            <Vrazka adres={adres} kam="/kolichka" className="dobaveno__but">
              Виж количката
            </Vrazka>

            <Vrazka
              adres={adres}
              kam="/poracha"
              className="dobaveno__but dobaveno__but--glaven"
            >
              Към плащане
            </Vrazka>

            <button
              type="button"
              className="dobaveno__prodalzhi"
              onClick={() => {
                setDobaveno(false);
                butonat.current?.focus();
              }}
            >
              Продължи с разглеждането
            </button>
          </div>
        </div>
      )}

      <ZalepenaLenta stranica={stranica} variant={variant} zaklyuchen={rabota} onDobavi={dobaviSega} />
    </>
  );
}

/**
 * Полето за гравиране (секция 5 вече обясняваше условията; тук е входът).
 *
 * Броячът на знаците е видим, защото лимитът е физически: върху клипс на
 * писалка не се побира повече. Отказ след натискане на бутона би бил
 * изненада — а човекът вече е написал текста.
 */
function GraviraneVhod({
  gravirane,
  tekst,
  onSmyana,
  zaklyuchen,
}: {
  gravirane: Gravirane;
  tekst: string;
  onSmyana: (stoynost: string) => void;
  zaklyuchen: boolean;
}) {
  const tavan = gravirane.maxChars ?? 60;
  const ostavat = tavan - tekst.length;

  return (
    <div className="grav__vhod">
      <label className="grav__etiket" htmlFor="gravirane">
        Текст за гравиране <span className="grav__neobhodimo">по избор</span>
      </label>

      <input
        id="gravirane"
        type="text"
        maxLength={tavan}
        value={tekst}
        disabled={zaklyuchen}
        placeholder="Например: За Мария"
        aria-describedby="gravirane-broyach"
        onChange={(sabitie) => onSmyana(sabitie.target.value)}
      />

      <p className="grav__broyach" id="gravirane-broyach">
        {tekst.length === 0 ? (
          <>До {tavan} знака</>
        ) : (
          <>
            Остават {ostavat} {ostavat === 1 ? 'знак' : 'знака'}
            {gravirane.price !== null && <> · {evro(gravirane.price)} на брой</>}
            {gravirane.extraDays !== null && <> · +{gravirane.extraDays} дни</>}
          </>
        )}
      </p>
    </div>
  );
}

/**
 * Залепената лента (секция 22).
 *
 * Появява се, щом главният бутон излезе от екрана — не по-рано: лента, която
 * стои от самото начало, покрива съдържание, което посетителят още чете.
 * Наблюдава се самият бутон през `IntersectionObserver`, а не позицията на
 * скрола, защото височината на страницата зависи от това колко секции са
 * отпаднали за този продукт (матрицата 11.3).
 */
function ZalepenaLenta({
  stranica,
  variant,
  zaklyuchen,
  onDobavi,
}: {
  stranica: ProduktovaStranica;
  variant: Variant;
  zaklyuchen: boolean;
  onDobavi: () => Promise<void>;
}) {
  const [vidima, setVidima] = useState(false);

  useEffect(() => {
    const cel = document.querySelector('.deystvie__cta');

    if (cel === null || typeof IntersectionObserver === 'undefined') {
      return;
    }

    const nablyudatel = new IntersectionObserver(
      (zapisi) => {
        const posleden = zapisi.at(-1);

        if (posleden !== undefined) {
          setVidima(!posleden.isIntersecting);
        }
      },
      { threshold: 0 },
    );

    nablyudatel.observe(cel);

    return () => nablyudatel.disconnect();
  }, []);

  if (!vidima) {
    return null;
  }

  return (
    <div className="zalepena" role="region" aria-label="Бърза покупка">
      <div className="zalepena__tyalo">
        <span className="zalepena__ime">{stranica.name}</span>

        <span className="zalepena__cena">{evro(variant.price)}</span>

        <button
          type="button"
          className="zalepena__cta"
          disabled={!variant.inStock || zaklyuchen}
          onClick={() => void onDobavi()}
        >
          {variant.inStock ? 'Добави' : 'Изчерпан'}
        </button>
      </div>
    </div>
  );
}
