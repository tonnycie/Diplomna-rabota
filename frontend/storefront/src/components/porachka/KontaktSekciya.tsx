import type { Adres } from '../../adres';
import { Vrazka } from '../../navigaciya';
import { Pole, Sekciya } from './Pole';
import type { Formata, Greshki, Pole as ImeNaPole } from './pravila';

/**
 * Секция 1 — контакт: имейл и телефон.
 *
 * Две полета, и двете с обяснение защо ги искаме (решение 5 на макета).
 * Повече тук няма: всичко останало за връзка с клиента е или излишно, или
 * се попълва само.
 */
export function KontaktSekciya({
  formata,
  greshki,
  promeni,
  napusna,
  vlyazal,
  adres,
}: {
  formata: Formata;
  greshki: Greshki;
  promeni: (pole: ImeNaPole, stoynost: string) => void;
  napusna: (pole: ImeNaPole) => void;
  vlyazal: boolean;
  adres: Adres;
}) {
  return (
    <Sekciya nomer={1} zaglavie="Контакт" belezhka="една колона · 8 видими полета">
      {!vlyazal && (
        // Входът е ВРЪЗКА, не стъпка (решение 3 на макета). Около един на
        // четири изоставя заради искане за профил; затова поръчката като гост
        // е подразбирането, а профилът се предлага чак на „Готово“ — когато
        // данните са въведени и остава само парола.
        <p className="por-vhod">
          Имаш профил?{' '}
          <Vrazka adres={adres} kam={`/vhod?sled=${encodeURIComponent('/poracha')}`}>
            Влез
          </Vrazka>{' '}
          — адресите ти ще се попълнят сами. Или просто поръчай като гост.
        </p>
      )}

      <p className="por-zadalzh">
        Полетата с{' '}
        <i className="por-f__zvezda" aria-hidden="true">
          *
        </i>{' '}
        са задължителни. Другото е по избор.
      </p>

      <Pole
        id="por-email"
        etiket="Имейл"
        zadalzhitelno
        greshka={greshki.email}
        obyasnenie="Там отиват потвърждението и номерът за проследяване."
      >
        {(opisva) => (
          <input
            className="por-inp"
            id="por-email"
            type="email"
            inputMode="email"
            autoComplete="email"
            placeholder="ime@primer.bg"
            value={formata.email}
            aria-describedby={opisva}
            aria-invalid={greshki.email ? true : undefined}
            onChange={(sabitie) => promeni('email', sabitie.target.value)}
            onBlur={() => napusna('email')}
          />
        )}
      </Pole>

      <Pole
        id="por-tel"
        etiket="Телефон"
        zadalzhitelno
        greshka={greshki.phone}
        obyasnenie="Куриерът се обажда преди доставка. Не го ползваме за реклама."
      >
        {(opisva) => (
          <input
            className="por-inp"
            id="por-tel"
            type="tel"
            inputMode="tel"
            autoComplete="tel"
            placeholder="08XX XXX XXX"
            value={formata.phone}
            aria-describedby={opisva}
            aria-invalid={greshki.phone ? true : undefined}
            onChange={(sabitie) => promeni('phone', sabitie.target.value)}
            onBlur={() => napusna('phone')}
          />
        )}
      </Pole>
    </Sekciya>
  );
}
