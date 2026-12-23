import { useEffect, useState } from 'react';

import { evro } from '@shared/pari';

import type { Adres } from '../../adres';
import type { OrderSummary } from '../../api/porachka';
import {
  adresNaFakturata,
  kazhiGreshka,
  otkazhiPorachka,
  vzemiMoitePorachki,
} from '../../api/porachka';
import { Vrazka } from '../../navigaciya';

import '../../pages/ProfilPorachki.css';

/**
 * Моите поръчки (Етап 9 даде екрана, Етап 12 — съдържанието).
 *
 * Р90 поиска екрана още преди поръчките да съществуват: връзка в менюто, която
 * води на `#`, е по-лошо от екран, който казва „още нямате поръчки“ и води към
 * каталога. Обещанието се удържа — адресът `/api/account/orders` е същият,
 * само че вече връща редове.
 *
 * Всеки ред води към страницата „Готово“ на тази поръчка — без токен, защото
 * влезлият клиент я вижда по номер (Р141).
 */
export function ProfilPorachki({ adres }: { adres: Adres }) {
  const [porachki, setPorachki] = useState<OrderSummary[] | null>(null);
  const [greshka, setGreshka] = useState(false);
  const [otkazvana, setOtkazvana] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);

  async function prochetiAsync() {
    const spisak = await vzemiMoitePorachki();

    setPorachki(spisak);
  }

  useEffect(() => {
    let otkazano = false;

    void (async () => {
      try {
        const spisak = await vzemiMoitePorachki();

        if (!otkazano) {
          setPorachki(spisak);
        }
      } catch {
        if (!otkazano) {
          setGreshka(true);
        }
      }
    })();

    return () => {
      otkazano = true;
    };
  }, []);

  /**
   * Отмяната пита ВЕДНЪЖ и после не се връща.
   *
   * Поръчка не се отменя „по погрешка“ без въпрос: бройките се връщат в
   * склада и клиентът получава писмо. Но въпросът е един — диалог с две
   * потвърждения учи хората да натискат, без да четат.
   */
  async function otkazhi(porachka: OrderSummary) {
    const vapros = `Да откажа ли поръчка ${porachka.number}? Това не може да се върне назад.`;

    if (!window.confirm(vapros)) {
      return;
    }

    setOtkazvana(porachka.number);
    setProblem(null);

    try {
      await otkazhiPorachka(porachka.number);
      await prochetiAsync();
    } catch (greshkata) {
      // Съобщението идва от СЪРВЪРА: той знае защо е отказал — поръчката вече
      // се обработва, или някой я е отменил преди секунда от панела.
      const kod = (greshkata as { code?: string } | null)?.code;

      setProblem(
        kazhiGreshka(kod, 'Поръчката не се отказа. Обади ни се на 02 123 4567.'),
      );
    } finally {
      setOtkazvana(null);
    }
  }

  return (
    <section className="pf-blok" aria-labelledby="pf-porachki-h">
      <h2 id="pf-porachki-h">Моите поръчки</h2>

      {greshka ? (
        <p className="pf-pomosht">
          Поръчките не се заредиха. Опресни страницата или опитай пак след малко.
        </p>
      ) : porachki === null ? (
        <p className="pf-pomosht">Зарежда се.</p>
      ) : porachki.length === 0 ? (
        <div className="pf-prazna-zona">
          <p>Още нямаш поръчки.</p>
          <p className="pf-pomosht">
            Щом направиш първата, тук ще виждаш номер и състояние, писмото с
            потвърждението ще е в пощата ти.
          </p>

          <Vrazka adres={adres} kam="/" className="pf-glaven">
            Разгледай каталога
          </Vrazka>
        </div>
      ) : (
        <ul className="pf-porachki">
          {porachki.map((porachka) => (
            <li className="pf-porachka" key={porachka.id}>
              <span className="pf-porachka__glava">
                <Vrazka
                  adres={adres}
                  kam={`/porachka/${encodeURIComponent(porachka.number)}`}
                  className="pf-porachka__nomer"
                >
                  {porachka.number}
                </Vrazka>

                <span className="pf-porachka__sastoyanie">{dumata(porachka.status)}</span>
              </span>

              <span className="pf-porachka__red">
                {datata(porachka.createdAt)} · {porachka.shippingName} ·{' '}
                {porachka.itemCount === 1 ? '1 артикул' : `${porachka.itemCount} артикула`}
              </span>

              <span className="pf-porachka__suma">{evro(porachka.total)}</span>

              <span className="pf-porachka__deystviya">
                {/* Фактурата се полага чак на приета поръчка (Р149): връзка,
                    която връща отказ, е по-лоша от липсваща връзка. */}
                {imaFaktura(porachka.status) && (
                  <a
                    className="pf-porachka__deystvie"
                    href={adresNaFakturata(porachka.number)}
                    target="_blank"
                    rel="noreferrer"
                  >
                    Фактура
                  </a>
                )}

                {/* Бутонът се показва точно докато обещанието на „Готово“
                    важи — после си отива, вместо да връща отказ. */}
                {porachka.status === 'New' && (
                  <button
                    type="button"
                    className="pf-porachka__deystvie pf-porachka__deystvie--opasno"
                    disabled={otkazvana !== null}
                    onClick={() => void otkazhi(porachka)}
                  >
                    {otkazvana === porachka.number ? 'Отказва се…' : 'Откажи'}
                  </button>
                )}
              </span>
            </li>
          ))}
        </ul>
      )}

      {problem !== null && (
        <p className="pf-pomosht" role="alert">
          {problem}
        </p>
      )}
    </section>
  );
}

/** На отказана и върната поръчка не се издава фактура (Р149). */
function imaFaktura(sastoyanie: string): boolean {
  return sastoyanie === 'Accepted' || sastoyanie === 'Shipped' || sastoyanie === 'Delivered';
}

/**
 * Състоянието на български.
 *
 * Преводът е ТУК, а не в базата: състоянието е код, по който се филтрира и
 * отчита, а изписването му е въпрос на екран. Състояние, записано на кирилица,
 * не може да се смени, без да се пипне всяка стара поръчка.
 */
function dumata(sastoyanie: string): string {
  const karta: Record<string, string> = {
    New: 'Приета',
    Accepted: 'Подготвя се',
    Shipped: 'Изпратена',
    Delivered: 'Доставена',
    Cancelled: 'Отказана',
    Returned: 'Върната',
  };

  return karta[sastoyanie] ?? sastoyanie;
}

function datata(iso: string): string {
  const koga = new Date(iso);

  return Number.isNaN(koga.getTime())
    ? ''
    : koga.toLocaleDateString('bg-BG', { day: 'numeric', month: 'long', year: 'numeric' });
}
