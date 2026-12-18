import { useEffect, useState } from 'react';

import {
  chetiAdresi,
  dobaviAdres,
  iztriyAdres,
  kamVhod,
  lipsiNaBalgarski,
  zadayPodrazbirane,
  zapishiAdres,
  type Adres as AdresZapis,
  type AdresVhod,
} from '../../api/profil';
import { AdresForma } from './AdresForma';
import { Greshka, tekstNaGreshka } from './Forma';

type Rezhim = { vid: 'spisak' } | { vid: 'nov' } | { vid: 'redakciya'; id: string };

/**
 * Адресната книга (Етап 9).
 *
 * Един екран с три състояния, не три екрана: добавянето и редакцията са същата
 * форма, а списъкът е под нея. Отделни адреси за формите биха значели още два
 * маршрута и още две презареждания за нещо, което е един списък.
 */
export function ProfilAdresi() {
  const [adresi, setAdresi] = useState<AdresZapis[] | null>(null);
  const [rezhim, setRezhim] = useState<Rezhim>({ vid: 'spisak' });
  const [greshka, setGreshka] = useState<string | null>(null);

  // Изтриването е в две стъпки, не с `confirm()`: системният диалог спира
  // цялата страница, не се оформя и на телефон изглежда като съобщение от
  // браузъра, не от магазина. Второто натискане е върху същия бутон, сменил
  // надписа си — човекът вижда точно кой адрес ще изчезне.
  const [zaIztrivane, setZaIztrivane] = useState<string | null>(null);

  useEffect(() => {
    let otkazano = false;

    async function cheti() {
      try {
        const spisak = await chetiAdresi();

        if (!otkazano) {
          setAdresi(spisak);
        }
      } catch (problem) {
        if (!otkazano) {
          setGreshka(tekstNaGreshka(problem));
        }
      }
    }

    void cheti();

    return () => {
      otkazano = true;
    };
  }, []);

  async function dobavi(vhodno: AdresVhod) {
    const nov = await dobaviAdres(vhodno);

    setAdresi((predi) => [...(predi ?? []), nov]);
    setRezhim({ vid: 'spisak' });
  }

  async function zapishi(id: string, vhodno: AdresVhod) {
    const promenen = await zapishiAdres(id, vhodno);

    setAdresi((predi) =>
      (predi ?? []).map((adres) => (adres.id === id ? promenen : adres)),
    );

    setRezhim({ vid: 'spisak' });
  }

  async function iztriy(id: string) {
    if (zaIztrivane !== id) {
      setZaIztrivane(id);
      return;
    }

    setGreshka(null);
    setZaIztrivane(null);

    try {
      await iztriyAdres(id);

      // Списъкът се чете наново, а не се филтрира в паметта: изтритият може да
      // е бил по подразбиране и сървърът вече е преместил отметката на друг.
      setAdresi(await chetiAdresi());
    } catch (problem) {
      setGreshka(tekstNaGreshka(problem));
    }
  }

  async function podrazbirane(id: string, dostavka: boolean, fakturirane: boolean) {
    setGreshka(null);

    try {
      setAdresi(await zadayPodrazbirane(id, dostavka, fakturirane));
    } catch (problem) {
      setGreshka(tekstNaGreshka(problem));
    }
  }

  if (adresi === null) {
    return greshka === null ? (
      <p className="pf-chaka" role="status">
        Зареждане…
      </p>
    ) : (
      <Greshka tekst={greshka} />
    );
  }

  if (rezhim.vid === 'nov') {
    return (
      <section className="pf-blok" aria-labelledby="pf-nov-h">
        <h2 id="pf-nov-h">Нов адрес</h2>

        <AdresForma
          nadpis="Запази адреса"
          zapishi={dobavi}
          otkazhi={() => setRezhim({ vid: 'spisak' })}
        />
      </section>
    );
  }

  const vRedakciya =
    rezhim.vid === 'redakciya'
      ? (adresi.find((adres) => adres.id === rezhim.id) ?? null)
      : null;

  // Изчезнал адрес (изтрит в друг таб) връща списъка, БЕЗ да вика setState по
  // време на рендер: това е грешка, която React наказва с безкраен цикъл, а
  // тук е излишна — редът просто вече го няма.
  if (vRedakciya !== null) {
    const tekusht = vRedakciya;

    return (
      <section className="pf-blok" aria-labelledby="pf-redakciya-h">
        <h2 id="pf-redakciya-h">Промени адреса</h2>

        <AdresForma
          nachalo={kamVhod(tekusht)}
          nadpis="Запази промените"
          zapishi={(vhodno) => zapishi(tekusht.id, vhodno)}
          otkazhi={() => setRezhim({ vid: 'spisak' })}
        />
      </section>
    );
  }

  return (
    <section className="pf-blok" aria-labelledby="pf-adresi-h">
      <h2 id="pf-adresi-h">Моите адреси</h2>

      <Greshka tekst={greshka} />

      {adresi.length === 0 ? (
        <div className="pf-prazna-zona">
          <p>Още нямаш записан адрес.</p>
          <p className="pf-pomosht">
            Запишеш ли го веднъж, следващата поръчка е с два клика.
          </p>
        </div>
      ) : (
        <ul className="pf-adresi">
          {adresi.map((adres) => (
            <li key={adres.id} className="pf-adres">
              <div className="pf-adres-glava">
                <h3>{adres.label}</h3>

                <div className="pf-znachki">
                  {adres.isDefaultShipping ? (
                    <span className="pf-znachka">за доставка</span>
                  ) : null}
                  {adres.isDefaultBilling ? (
                    <span className="pf-znachka">за фактура</span>
                  ) : null}
                </div>
              </div>

              <p className="pf-adres-tyalo">
                {adres.recipientName} · {adres.phone}
                <br />
                {adres.postalCode} {adres.city}, {adres.line1}
                {adres.line2 === null ? null : `, ${adres.line2}`}
                <br />
                {adres.country}
              </p>

              {adres.isCompany ? (
                <p className="pf-adres-firma">
                  Фактура: {adres.companyName}
                  {adres.companyRegistrationNumber === null
                    ? null
                    : `, ЕИК ${adres.companyRegistrationNumber}`}
                </p>
              ) : null}

              {adres.readyForBilling ? null : (
                <p className="pf-adres-lipsi">
                  За фактура липсва: {lipsiNaBalgarski(adres.missingForBilling)}.
                </p>
              )}

              <div className="pf-adres-butoni">
                <button
                  type="button"
                  className="pf-vtoren"
                  onClick={() => setRezhim({ vid: 'redakciya', id: adres.id })}
                >
                  Промени
                </button>

                {adres.isDefaultShipping ? null : (
                  <button
                    type="button"
                    className="pf-tekstov"
                    onClick={() => void podrazbirane(adres.id, true, false)}
                  >
                    За доставка
                  </button>
                )}

                {adres.isDefaultBilling ? null : (
                  <button
                    type="button"
                    className="pf-tekstov"
                    onClick={() => void podrazbirane(adres.id, false, true)}
                  >
                    За фактура
                  </button>
                )}

                <button
                  type="button"
                  className="pf-tekstov pf-opasen"
                  onClick={() => void iztriy(adres.id)}
                >
                  {zaIztrivane === adres.id ? 'Наистина изтрий' : 'Изтрий'}
                </button>

                {zaIztrivane === adres.id ? (
                  <button
                    type="button"
                    className="pf-tekstov"
                    onClick={() => setZaIztrivane(null)}
                  >
                    Остави го
                  </button>
                ) : null}
              </div>
            </li>
          ))}
        </ul>
      )}

      <button
        type="button"
        className="pf-glaven"
        onClick={() => setRezhim({ vid: 'nov' })}
      >
        Добави адрес
      </button>
    </section>
  );
}
