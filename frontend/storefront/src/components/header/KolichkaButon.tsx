import { useEffect, useRef, useState } from 'react';

import { evro } from '@shared/pari';

import type { Adres } from '../../adres';
import { mozheDaProdalzhi } from '../../api/kolichka';
import { useKolichkata } from '../../kolichka/Kolichkata';
import { Vrazka } from '../../navigaciya';
import { IconCart } from '../icons';
import { LentaDostavka } from '../kolichka/LentaDostavka';

// Стиловете на мини количката живеят при страницата на количката: двете
// делят лентата за доставка и езика на бутоните. Vite дедуплицира импорта,
// значи файлът влиза веднъж, независимо кой го е поискал пръв.
import '../../pages/Kolichka.css';

/**
 * Иконата на количката с брояча и падащият панел (Етап 10, Р102).
 *
 * Панелът НЕ прави своя заявка: чете същия обект, който и страницата. Отделна
 * лека крайна точка за брояча би значела второ пресмятане на същите числа и
 * два повода те да се разминат — а разминат ли се, човекът вижда „3“ в хедъра
 * и два реда в количката.
 */
export function KolichkaButon({ adres }: { adres: Adres }) {
  const { kolichka, zarezhda } = useKolichkata();
  const [otvoren, setOtvoren] = useState(false);
  const obvivka = useRef<HTMLDivElement>(null);

  // Клик извън панела и Esc го затварят. Без тях панелът остава отворен над
  // съдържанието и го покрива, докато човекът се опитва да чете.
  useEffect(() => {
    if (!otvoren) {
      return;
    }

    function predi(sabitie: MouseEvent) {
      if (obvivka.current && !obvivka.current.contains(sabitie.target as Node)) {
        setOtvoren(false);
      }
    }

    function klavish(sabitie: KeyboardEvent) {
      if (sabitie.key === 'Escape') {
        setOtvoren(false);
      }
    }

    document.addEventListener('mousedown', predi);
    document.addEventListener('keydown', klavish);

    return () => {
      document.removeEventListener('mousedown', predi);
      document.removeEventListener('keydown', klavish);
    };
  }, [otvoren]);

  const broy = kolichka.itemCount;
  const etiket = zarezhda
    ? 'Количка'
    : broy === 1
      ? 'Количка, 1 продукт'
      : `Количка, ${broy} продукта`;

  return (
    <div className="minikol" ref={obvivka}>
      {/*
        Бутон, не връзка: той отваря панела. Връзката към `/kolichka` е вътре
        в панела и е отделна — така и мишката, и клавиатурата стигат до
        двете действия, вместо едното да краде другото.
      */}
      <button
        type="button"
        className="cartbtn tap"
        aria-label={etiket}
        aria-expanded={otvoren}
        onClick={() => setOtvoren((predi) => !predi)}
      >
        <span className="iconwrap">
          <IconCart />
          {!zarezhda && broy > 0 && <span className="badge">{broy}</span>}
        </span>
        <span>Количка{!zarezhda && broy > 0 ? ` · ${broy}` : ''}</span>
      </button>

      {otvoren && (
        <div className="minikol__panel" role="dialog" aria-label="Количка">
          {kolichka.items.length === 0 ? (
            <p className="minikol__prazna">Количката е празна.</p>
          ) : (
            <>
              <ul className="minikol__spisak">
                {kolichka.items.map((red) => (
                  <li
                    key={red.id}
                    className={red.available ? 'minikol__red' : 'minikol__red minikol__red--siv'}
                  >
                    <span className="minikol__ime">
                      {red.productName}
                      {red.variantLabel !== null && (
                        <span className="minikol__variant">{red.variantLabel}</span>
                      )}
                      {red.engravingText !== null && (
                        <span className="minikol__grav">„{red.engravingText}“</span>
                      )}
                    </span>
                    <span className="minikol__broy">
                      {red.quantity} × {evro(red.unitPrice)}
                    </span>
                  </li>
                ))}
              </ul>

              <p className="minikol__suma">
                <span>Междинна сума</span>
                <strong>{evro(kolichka.subtotal)}</strong>
              </p>

              <LentaDostavka lenta={kolichka.freeShipping} />

              <div className="minikol__deystviya">
                <Vrazka adres={adres} kam="/kolichka" className="minikol__but">
                  Виж количката
                </Vrazka>

                {mozheDaProdalzhi(kolichka) && (
                  <Vrazka
                    adres={adres}
                    kam="/poracha"
                    className="minikol__but minikol__but--glaven"
                  >
                    Към плащане
                  </Vrazka>
                )}
              </div>
            </>
          )}
        </div>
      )}
    </div>
  );
}
